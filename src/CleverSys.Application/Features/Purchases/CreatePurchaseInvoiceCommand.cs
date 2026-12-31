using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Shifts;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Purchases;

public sealed record PurchaseLineRequest(
    Guid ItemId,
    Guid ItemUnitId,
    decimal Quantity,
    decimal UnitCost,
    decimal DiscountAmount,
    string? LotNumber = null,
    DateOnly? ProductionDate = null,
    DateOnly? ExpiryDate = null);

public sealed record CreatePurchaseInvoiceCommand(
    DateTime InvoiceDate,
    Guid SupplierId,
    Guid? WarehouseId,
    PaymentType PaymentType,
    Guid? CreatedByUserId,
    decimal PaidAmount,
    string? Notes,
    List<PurchaseLineRequest> Items,
    bool AllowInactiveItems = false)
    : IRequest<Result<PurchaseInvoiceDto>>;

public sealed class CreatePurchaseInvoiceCommandValidator : AbstractValidator<CreatePurchaseInvoiceCommand>
{
    public CreatePurchaseInvoiceCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty().WithMessage("يجب تحديد المورد.");
        RuleFor(x => x.WarehouseId).NotNull().WithMessage("يجب تحديد المخزن.");
        RuleFor(x => x.Items).NotEmpty().WithMessage("يجب إضافة بند واحد على الأقل.");
        RuleFor(x => x.PaidAmount).GreaterThanOrEqualTo(0);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("الكمية يجب أن تكون أكبر من صفر.");
            item.RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0);
            item.RuleFor(x => x.DiscountAmount)
                .GreaterThanOrEqualTo(0)
                .WithMessage("خصم السطر لا يمكن أن يكون سالبًا.");
            item.RuleFor(x => x.DiscountAmount)
                .LessThanOrEqualTo(x => x.Quantity * x.UnitCost)
                .WithMessage("خصم السطر أكبر من قيمة السطر.");
        });
    }
}

public sealed class CreatePurchaseInvoiceCommandHandler(
    IRepository<PurchaseInvoice> invoices,
    IRepository<Item> items,
    IRepository<CashierShift> shifts,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    IPostingService postingService,
    IAccountDefaultsService accountDefaults,
    IFifoCostService fifoCost)
    : IRequestHandler<CreatePurchaseInvoiceCommand, Result<PurchaseInvoiceDto>>
{
    public async Task<Result<PurchaseInvoiceDto>> Handle(CreatePurchaseInvoiceCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<PurchaseInvoiceDto>.Failure("يجب تسجيل الدخول أولاً قبل تسجيل فاتورة شراء.");
        }

        if (request.CreatedByUserId is null)
        {
            request = request with { CreatedByUserId = currentUser.UserId.Value };
        }

        var warehouseId = request.WarehouseId!.Value;

        var lineItemIds = request.Items.Select(i => i.ItemId).Distinct().ToList();
        var loadedItems = await items.Query()
            .Include(i => i.Units)
            .Include(i => i.Stocks)
            .Where(i => lineItemIds.Contains(i.Id))
            .ToListAsync(ct);

        var itemLookup = loadedItems.ToDictionary(i => i.Id);

        string number;
        PurchaseInvoice invoice;

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

        try
        {
            number = await numberGenerator.NextAsync(NumberSeries.PurchaseInvoice, ct);

            invoice = PurchaseInvoice.Create(
                number,
                request.InvoiceDate,
                request.SupplierId,
                warehouseId,
                request.PaymentType,
                request.CreatedByUserId,
                request.Notes);

            var resolvedLines = new List<(Item Item, ItemUnit Unit, ItemWarehouseStock Stock, decimal BaseQuantity)>();

            // تجميع تكلفة الشراء لكل صنف قبل أي تعديل على الرصيد،
            // عشان الصنف اللي جاي في أكتر من سطر يتحسب مرة واحدة بالرصيد الأصلي.
            var costUpdates = new Dictionary<Guid, (Item Item, decimal QuantityOnHandBefore, decimal TotalQuantity, decimal TotalCost)>();

            foreach (var line in request.Items)
            {
                if (!itemLookup.TryGetValue(line.ItemId, out var item))
                {
                    return Result<PurchaseInvoiceDto>.Failure($"الصنف {line.ItemId} غير موجود.");
                }

                // الشراء من صنف موقوف ممنوع افتراضيًا، إلا لو الشاشة فعّلت
                // «اسمح بشراء أصناف موقوفة» لحالة الإيقاف المؤقت.
                if (!item.IsActive && !request.AllowInactiveItems)
                {
                    return Result<PurchaseInvoiceDto>.Failure($"الصنف «{item.Name}» موقوف — الشراء منه ممنوع افتراضيًا. فعّل «اسمح بشراء أصناف موقوفة» لو محتاج تسجّل الفاتورة.");
                }

                var unit = item.Units.FirstOrDefault(u => u.Id == line.ItemUnitId);
                if (unit is null)
                {
                    return Result<PurchaseInvoiceDto>.Failure($"الوحدة المحددة غير مسجلة للصنف {item.Name}.");
                }

                var stock = item.Stocks.FirstOrDefault(s => s.WarehouseId == warehouseId);
                if (stock is null)
                {
                    return Result<PurchaseInvoiceDto>.Failure($"الصنف {item.Name} غير مسجّل في المخزن المحدد — أضِفه للمخزن أولاً.");
                }

                var baseQuantity = line.Quantity * unit.ConversionFactor;

                // خصم السطر بيقلل تكلفة الشراء الفعلية، فطبقة التكلفة ومتوسط التكلفة
                // بيتحسبوا من صافي السطر — نفس المبلغ اللي بيتسجل في المخزون بالقيد.
                var netLineTotal = (line.Quantity * line.UnitCost) - line.DiscountAmount;
                if (netLineTotal < 0m)
                {
                    return Result<PurchaseInvoiceDto>.Failure($"خصم السطر أكبر من قيمة السطر في الصنف «{item.Name}».");
                }

                var baseUnitCost = netLineTotal / baseQuantity;

                if (costUpdates.TryGetValue(item.Id, out var accumulated))
                {
                    costUpdates[item.Id] = (
                        item,
                        accumulated.QuantityOnHandBefore,
                        accumulated.TotalQuantity + baseQuantity,
                        accumulated.TotalCost + (baseQuantity * baseUnitCost));
                }
                else
                {
                    costUpdates[item.Id] = (item, stock.Quantity, baseQuantity, baseQuantity * baseUnitCost);
                }

                invoice.AddItem(
                    line.ItemId,
                    line.ItemUnitId,
                    line.Quantity,
                    line.UnitCost,
                    line.DiscountAmount,
                    line.LotNumber,
                    line.ProductionDate,
                    line.ExpiryDate);

                // كل بند استلام بيفتح طبقة بسعره وبلوطه وصلاحيته،
                // ولو البند مش محدد صلاحية بناخد صلاحية الصنف الافتراضية.
                fifoCost.AddLayer(
                    item.Id,
                    warehouseId,
                    baseQuantity,
                    baseUnitCost,
                    request.InvoiceDate,
                    "PurchaseReceipt",
                    invoice.Id,
                    number,
                    line.LotNumber,
                    line.ProductionDate,
                    line.ExpiryDate ?? item.ExpiryDate);

                resolvedLines.Add((item, unit, stock, baseQuantity));
            }

            // متوسط التكلفة المرجّح لكل صنف مرة واحدة بعد تجميع كل سطوره.
            foreach (var update in costUpdates.Values)
            {
                update.Item.ApplyPurchaseCost(
                    update.QuantityOnHandBefore,
                    update.TotalQuantity,
                    update.TotalCost / update.TotalQuantity,
                    request.InvoiceDate);

            }

            invoice.SetPayment(request.PaidAmount);

            foreach (var (item, _, _, baseQuantity) in resolvedLines)
            {
                item.AdjustStock(
                    warehouseId,
                    +baseQuantity,
                    StockMovementType.PurchaseReceipt,
                    reference: number);
            }
            invoice.MarkPosted();

            var defaultsResult = await accountDefaults.GetAsync(ct);
            if (!defaultsResult.IsSuccess)
            {
                return Result<PurchaseInvoiceDto>.Failure(defaultsResult.Error!);
            }

            var defaults = defaultsResult.Value!;

            var postingLines = new List<PostingLine>
            {
                new(defaults.InventoryId, invoice.Total, 0m, $"من حـ/ المخزون (فاتورة شراء {number})"),
            };

            if (invoice.PaidAmount > 0m)
            {
                postingLines.Add(new PostingLine(defaults.CashId, 0m, invoice.PaidAmount, "إلى حـ/ الخزينة"));
            }

            var payableAmount = invoice.Total - invoice.PaidAmount;
            if (payableAmount > 0m)
            {
                postingLines.Add(new PostingLine(defaults.PayableId, 0m, payableAmount, "إلى حـ/ ذمم الموردين", SupplierId: invoice.SupplierId));
            }

            var posting = await postingService.PostAsync(
                new PostJournalEntryRequest(
                    JournalType.Purchases,
                    request.InvoiceDate,
                    $"فاتورة شراء رقم {number}",
                    request.CreatedByUserId,
                    postingLines,
                    PostingSourceType.PurchaseInvoice,
                    invoice.Id,
                    number),
                ct);

            if (!posting.IsSuccess)
            {
                return Result<PurchaseInvoiceDto>.Failure(posting.Error!);
            }

            invoice.SetJournalEntry(posting.Value);
            invoices.Add(invoice);
            invoice.AttachToShift(await ShiftLink.OpenShiftIdAsync(shifts, currentUser, ct));
                        await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<PurchaseInvoiceDto>.Failure(ex.Message);
        }

        var dto = await ProjectToDto(invoice.Id, ct);

        return Result<PurchaseInvoiceDto>.Success(dto);
    }

    private async Task<PurchaseInvoiceDto> ProjectToDto(Guid invoiceId, CancellationToken ct)
    {
        var dto = await invoices.Query()
            .AsNoTracking()
            .Include(i => i.Supplier)
            .Include(i => i.Warehouse)
            .Include(i => i.Items).ThenInclude(it => it.ItemUnit).ThenInclude(u => u.UnitOfMeasure)
            .Where(i => i.Id == invoiceId)
            .Select(i => new PurchaseInvoiceDto(
                i.Id,
                i.Number,
                i.InvoiceDate,
                i.SupplierId,
                i.Supplier != null ? i.Supplier.Name : null,
                i.WarehouseId,
                i.Warehouse != null ? i.Warehouse.Name : null,
                i.PaymentType,
                i.Status,
                i.SubTotal,
                i.DiscountAmount,
                i.Total,
                i.PaidAmount,
                i.RemainingAmount,
                i.Items.Select(x => new PurchaseInvoiceItemDto(
                    x.Id,
                    x.ItemId,
                    x.Item.Name,
                    x.ItemUnit.UnitOfMeasure.Name,
                    x.Quantity,
                    x.UnitCost,
                    x.DiscountAmount,
                    x.LineTotal)).ToList()))
            .FirstAsync(ct);

        return dto;
    }
}


