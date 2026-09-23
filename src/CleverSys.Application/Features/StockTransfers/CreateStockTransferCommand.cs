using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.StockTransfers;

public sealed record CreateStockTransferCommand(
    Guid FromWarehouseId,
    Guid ToWarehouseId,
    string? Notes,
    List<StockTransferLineRequest> Items)
    : IRequest<Result<StockTransferDto>>;

public sealed class CreateStockTransferCommandValidator : AbstractValidator<CreateStockTransferCommand>
{
    public CreateStockTransferCommandValidator()
    {
        RuleFor(x => x.FromWarehouseId).NotEmpty().WithMessage("مخزن المصدر مطلوب.");
        RuleFor(x => x.ToWarehouseId).NotEmpty().WithMessage("مخزن الوجهة مطلوب.");
        RuleFor(x => x.FromWarehouseId)
            .NotEqual(x => x.ToWarehouseId)
            .WithMessage("مخزن المصدر والوجهة يجب أن يكونا مختلفين.");
        RuleFor(x => x.Items).NotEmpty().WithMessage("يجب تحديد صنف واحد على الأقل للتحويل.");
        RuleFor(x => x.Notes).MaximumLength(1000).WithMessage("الملاحظات أطول من الحد المسموح.");
        RuleFor(x => x.Items)
            .Must(items => items.Select(i => i.ItemId).Distinct().Count() == items.Count)
            .WithMessage("لا يمكن تكرار الصنف داخل التحويل نفسه.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.ItemId).NotEmpty();
            item.RuleFor(x => x.Quantity)
                .Cascade(CascadeMode.Stop)
                .GreaterThan(0).WithMessage("الكمية يجب أن تكون أكبر من صفر.")
                .Must(q => decimal.Round(q, 4) == q).WithMessage("الكمية لا تقبل أكثر من أربعة منازل عشرية.");
        });
    }
}

public sealed class CreateStockTransferCommandHandler(
    IRepository<Warehouse> warehouses,
    IRepository<Item> items,
    IRepository<StockTransfer> transfers,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser)
    : IRequestHandler<CreateStockTransferCommand, Result<StockTransferDto>>
{
    public async Task<Result<StockTransferDto>> Handle(CreateStockTransferCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated
            || !currentUser.UserId.HasValue
            || !currentUser.HasPermission(SystemPermission.StockTransfers))
        {
            return Result<StockTransferDto>.Failure("لا تملك صلاحية إنشاء تحويل مخزون.");
        }

        var fromWarehouse = await warehouses.Query()
            .Where(w => w.Id == request.FromWarehouseId && w.IsActive && !w.IsDeleted)
            .FirstOrDefaultAsync(ct);
        if (fromWarehouse is null)
        {
            return Result<StockTransferDto>.Failure("مخزن المصدر غير موجود.");
        }

        var toWarehouse = await warehouses.Query()
            .Where(w => w.Id == request.ToWarehouseId && w.IsActive && !w.IsDeleted)
            .FirstOrDefaultAsync(ct);
        if (toWarehouse is null)
        {
            return Result<StockTransferDto>.Failure("مخزن الوجهة غير موجود.");
        }

        var requested = request.Items.Where(i => i.Quantity > 0).ToList();
        if (requested.Count == 0)
        {
            return Result<StockTransferDto>.Failure("يجب تحديد كمية أكبر من صفر لصنف واحد على الأقل.");
        }

        if (requested.GroupBy(i => i.ItemId).Any(g => g.Count() > 1))
        {
            return Result<StockTransferDto>.Failure("لا يمكن تكرار الصنف داخل التحويل نفسه.");
        }

        if (requested.Any(i => decimal.Round(i.Quantity, 4) != i.Quantity))
        {
            return Result<StockTransferDto>.Failure("الكمية لا تقبل أكثر من أربعة منازل عشرية.");
        }

        var itemIds = requested.Select(i => i.ItemId).ToList();
        var loadedItems = await items.Query()
            .Include(i => i.Stocks)
            .Where(i => i.IsActive && !i.IsDeleted && itemIds.Contains(i.Id))
            .ToListAsync(ct);
        var itemLookup = loadedItems.ToDictionary(i => i.Id);

        foreach (var line in requested)
        {
            if (!itemLookup.TryGetValue(line.ItemId, out var item))
            {
                return Result<StockTransferDto>.Failure("أحد الأصناف المحددة غير موجود.");
            }

            var stock = item.Stocks.FirstOrDefault(s => s.WarehouseId == request.FromWarehouseId);
            if (stock is null)
            {
                return Result<StockTransferDto>.Failure(
                    $"الصنف «{item.Name}» غير مسجّل في مخزن المصدر.");
            }

            if (line.Quantity > stock.AvailableQuantity)
            {
                return Result<StockTransferDto>.Failure(
                    $"الكمية المطلوب تحويلها للصنف «{item.Name}» تتجاوز المتاح في مخزن المصدر ({stock.AvailableQuantity:N0}).");
            }
        }

        string number;
        StockTransfer transfer;

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            number = await numberGenerator.NextAsync(NumberSeries.StockTransfer, ct);
            transfer = StockTransfer.Create(
                number,
                request.FromWarehouseId,
                request.ToWarehouseId,
                string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim());

            foreach (var line in requested)
            {
                transfer.AddItem(line.ItemId, line.Quantity);
            }

            transfers.Add(transfer);
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            unitOfWork.ClearChanges();
            return Result<StockTransferDto>.Failure("تغيّرت بيانات التحويل أثناء الحفظ. أعد المحاولة.");
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(ct);
            unitOfWork.ClearChanges();
            return Result<StockTransferDto>.Failure("تعذر حفظ التحويل. تأكد من عدم تكرار رقم التحويل ثم أعد المحاولة.");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            await transaction.RollbackAsync(ct);
            unitOfWork.ClearChanges();
            return Result<StockTransferDto>.Failure(ex.Message);
        }

        var names = loadedItems.ToDictionary(i => i.Id, i => i.Name);
        return Result<StockTransferDto>.Success(
            StockTransferMapper.ToDto(transfer, names, fromWarehouse.Name, toWarehouse.Name));
    }
}