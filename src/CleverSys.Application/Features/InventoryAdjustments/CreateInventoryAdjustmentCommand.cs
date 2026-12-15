using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Application.Features.StockMovements;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.InventoryAdjustments;

public sealed record InventoryAdjustmentLineRequest(
    Guid ItemId,
    decimal Quantity,
    decimal UnitCost = 0);

public sealed record CreateInventoryAdjustmentCommand(
    Guid WarehouseId,
    DateTime AdjustmentDate,
    StockMovementType AdjustmentType,
    string? Notes,
    List<InventoryAdjustmentLineRequest> Items)
    : IRequest<Result<InventoryAdjustmentDto>>;

public sealed record InventoryAdjustmentItemDto(
    Guid Id,
    Guid ItemId,
    string? ItemName,
    decimal Quantity,
    decimal UnitCost,
    decimal Value);

public sealed record InventoryAdjustmentDto(
    Guid Id,
    string Number,
    DateTime AdjustmentDate,
    Guid WarehouseId,
    string? WarehouseName,
    StockMovementType AdjustmentType,
    string? TypeName,
    decimal TotalValue,
    string? Notes,
    List<InventoryAdjustmentItemDto> Items);

public sealed class CreateInventoryAdjustmentCommandValidator : AbstractValidator<CreateInventoryAdjustmentCommand>
{
    public CreateInventoryAdjustmentCommandValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.AdjustmentType)
            .Must(t => t is StockMovementType.PositiveAdjustment or StockMovementType.NegativeAdjustment or StockMovementType.Wastage)
            .WithMessage("نوع التسوية غير صالح — اختر زيادة أو نقصاً أو تالفاً.");
        RuleFor(x => x.Items).NotEmpty().WithMessage("يجب تحديد صنف واحد على الأقل للتسوية.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("الكمية يجب أن تكون أكبر من صفر.");
        });
    }
}

public sealed class CreateInventoryAdjustmentCommandHandler(
    IRepository<Warehouse> warehouses,
    IRepository<Item> items,
    IRepository<InventoryAdjustment> adjustments,
    IRepository<ItemWarehouseStock> warehouseStocks,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    IPostingService postingService,
    IFifoCostService fifoCost,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<CreateInventoryAdjustmentCommand, Result<InventoryAdjustmentDto>>
{
    public async Task<Result<InventoryAdjustmentDto>> Handle(CreateInventoryAdjustmentCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<InventoryAdjustmentDto>.Failure("يجب تسجيل الدخول أولاً قبل تسوية المخزون.");
        }

        var warehouse = await warehouses.Query()
            .Where(w => w.Id == request.WarehouseId && !w.IsDeleted)
            .FirstOrDefaultAsync(ct);

        if (warehouse is null)
        {
            return Result<InventoryAdjustmentDto>.Failure("المخزن غير موجود.");
        }

        var requested = request.Items.Where(i => i.Quantity > 0).ToList();
        if (requested.Count == 0)
        {
            return Result<InventoryAdjustmentDto>.Failure("يجب تحديد كمية أكبر من صفر.");
        }

        var itemIds = requested.Select(i => i.ItemId).Distinct().ToList();
        var loadedItems = await items.Query()
            .Include(i => i.Units)
            .Include(i => i.Stocks)
            .Where(i => itemIds.Contains(i.Id))
            .ToListAsync(ct);
        var itemLookup = loadedItems.ToDictionary(i => i.Id);

        var isNegative = request.AdjustmentType is StockMovementType.NegativeAdjustment or StockMovementType.Wastage;

        var resolved = new List<(Item Item, decimal Quantity, decimal UnitCost)>();
        foreach (var line in requested)
        {
            if (!itemLookup.TryGetValue(line.ItemId, out var item))
            {
                return Result<InventoryAdjustmentDto>.Failure("أحد الأصناف المحددة غير موجود.");
            }

            var baseUnit = item.Units.FirstOrDefault(u => u.ConversionFactor == 1m) ?? item.Units.FirstOrDefault();
            if (baseUnit is null)
            {
                return Result<InventoryAdjustmentDto>.Failure($"الصنف «{item.Name}» بلا وحدات مسجلة.");
            }

            var stock = item.Stocks.FirstOrDefault(s => s.WarehouseId == request.WarehouseId);
            if (stock is null)
            {
                // الصنف ممكن يكون جديد ولسه مش متسجل في المخزن: بنفتح له رصيد صفر
                // قبل التسوية، عشان الرصيد الافتتاحي يتحسب صح من أول مرة.
                stock = item.AddStock(request.WarehouseId);
                warehouseStocks.Add(stock);
            }

            if (isNegative && line.Quantity > stock.AvailableQuantity)
            {
                return Result<InventoryAdjustmentDto>.Failure(
                    $"الكمية المطلوب إنقاصها للصنف «{item.Name}» تتجاوز المتاح في المخزن ({stock.AvailableQuantity:N0}).");
            }

            // تكلفة السطر اللي بيكتبها المستخدم هي الأساس؛ لو سابها صفر نرجع لتكلفة الوحدة.
            resolved.Add((item, line.Quantity, line.UnitCost > 0m ? line.UnitCost : baseUnit.PurchaseCost));
        }

        var defaultsResult = await accountDefaults.GetAsync(ct);
        if (!defaultsResult.IsSuccess)
        {
            return Result<InventoryAdjustmentDto>.Failure(defaultsResult.Error!);
        }

        var defaults = defaultsResult.Value!;
        InventoryAdjustment adjustment;
        string number;

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

        try
        {
            number = await numberGenerator.NextAsync(NumberSeries.InventoryAdjustment, ct);

            adjustment = InventoryAdjustment.Create(
                number,
                request.WarehouseId,
                request.AdjustmentType,
                request.Notes,
                request.AdjustmentDate);

            foreach (var (item, quantity, unitCost) in resolved)
            {
                adjustment.AddItem(item.Id, quantity, unitCost);

                var delta = isNegative ? -quantity : quantity;
                var stockBefore = item.Stocks.FirstOrDefault(s => s.WarehouseId == request.WarehouseId);
                var quantityOnHandBefore = stockBefore?.Quantity ?? 0m;

                item.AdjustStock(request.WarehouseId, delta, request.AdjustmentType, reference: number);

                // أي كمية داخلة (رصيد افتتاحي أو زيادة جرد) جزء من المخزون، فلازم تدخل
                // متوسط التكلفة بالوزن الصح: الرصيد قبل الحركة + الكمية الجديدة بسعرها.
                if (delta > 0m)
                {
                    item.ApplyStockAdditionCost(quantityOnHandBefore, quantity, unitCost);

                    // الكمية الداخلة بتفتح طبقة تكلفة بسعرها هي.
                    fifoCost.AddLayer(
                        item.Id,
                        request.WarehouseId,
                        quantity,
                        unitCost,
                        request.AdjustmentDate,
                        request.AdjustmentType.ToString(),
                        adjustment.Id,
                        number);
                }
                else
                {
                    // الكمية الخارجة بتتخصم من أقدم الطبقات، والقيمة المحاسبية
                    // بتفضل زي ما هي على سطر التسوية.
                    var consumed = await fifoCost.ConsumeAsync(
                        item.Id,
                        request.WarehouseId,
                        quantity,
                        unitCost,
                        request.AdjustmentType.ToString(),
                        request.AdjustmentDate,
                        adjustment.Id,
                        null,
                        ct);

                    if (!consumed.IsSuccess)
                    {
                        return Result<InventoryAdjustmentDto>.Failure(consumed.Error!);
                    }
                }
            }

            if (adjustment.TotalValue <= 0)
            {
                return Result<InventoryAdjustmentDto>.Failure("قيمة التسوية يجب أن تكون أكبر من صفر.");
            }

            if (request.AdjustmentType == StockMovementType.Opening && defaults.OpeningBalanceId is null)
            {
                return Result<InventoryAdjustmentDto>.Failure(
                    "حساب الأرصدة الافتتاحية غير مضبوط في إعدادات المالية — اضبطه أولاً ثم أعد المحاولة.");
            }

            var (debitId, creditId, typeLabel) = request.AdjustmentType switch
            {
                StockMovementType.Opening => (defaults.InventoryId, defaults.OpeningBalanceId!.Value, "رصيد افتتاحي"),
                StockMovementType.PositiveAdjustment => (defaults.InventoryId, defaults.CogsId, "زيادة المخزون"),
                StockMovementType.NegativeAdjustment => (defaults.CogsId, defaults.InventoryId, "نقص المخزون"),
                StockMovementType.Wastage => (defaults.WriteOffId, defaults.InventoryId, "بضاعة تالفة"),
                _ => (defaults.CogsId, defaults.InventoryId, "تسوية جرد"),
            };

            var posting = await postingService.PostAsync(
                new PostJournalEntryRequest(
                    JournalType.Inventory,
                    DateTime.Now,
                    $"تسوية جرد رقم {number} — {typeLabel}",
                    currentUser.UserId,
                    new List<PostingLine>
                    {
                        new(debitId, adjustment.TotalValue, 0m, $"{typeLabel} (تسوية جرد {number})"),
                        new(creditId, 0m, adjustment.TotalValue, $"{typeLabel} (تسوية جرد {number})"),
                    },
                    PostingSourceType.StockAdjustment,
                    adjustment.Id,
                    number),
                ct);

            if (!posting.IsSuccess)
            {
                return Result<InventoryAdjustmentDto>.Failure(posting.Error!);
            }

            adjustment.SetJournalEntry(posting.Value);
            adjustments.Add(adjustment);

            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<InventoryAdjustmentDto>.Failure(ex.Message);
        }

        var dto = new InventoryAdjustmentDto(
            adjustment.Id,
            adjustment.Number,
            adjustment.AdjustmentDate,
            adjustment.WarehouseId,
            warehouse.Name,
            adjustment.Type,
            StockMovementTypeNames.Name(adjustment.Type),
            adjustment.TotalValue,
            adjustment.Notes,
            adjustment.Items.Select(x => new InventoryAdjustmentItemDto(
                x.Id,
                x.ItemId,
                itemLookup[x.ItemId].Name,
                x.Quantity,
                x.UnitCost,
                x.Value)).ToList());

        return Result<InventoryAdjustmentDto>.Success(dto);
    }
}


