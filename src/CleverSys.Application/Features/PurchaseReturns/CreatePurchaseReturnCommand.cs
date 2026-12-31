using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Shifts;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.PurchaseReturns;

public sealed record PurchaseReturnLineRequest(
    Guid PurchaseInvoiceItemId,
    decimal Quantity);

public sealed record CreatePurchaseReturnCommand(
    Guid PurchaseInvoiceId,
    Guid? WarehouseId,
    string? Notes,
    List<PurchaseReturnLineRequest> Items)
    : IRequest<Result<PurchaseReturnDto>>;

public sealed record PurchaseReturnItemDto(
    Guid Id,
    Guid ItemId,
    string? ItemName,
    string? UnitName,
    decimal Quantity,
    decimal UnitCost,
    decimal LineTotal);

public sealed record PurchaseReturnDto(
    Guid Id,
    string Number,
    DateTime ReturnDate,
    Guid PurchaseInvoiceId,
    string? InvoiceNumber,
    Guid? SupplierId,
    string? SupplierName,
    decimal Total,
    string? Notes,
    decimal AlreadyReturned,
    List<PurchaseReturnItemDto> Items);

public sealed class CreatePurchaseReturnCommandValidator : AbstractValidator<CreatePurchaseReturnCommand>
{
    public CreatePurchaseReturnCommandValidator()
    {
        RuleFor(x => x.PurchaseInvoiceId).NotEmpty();
        RuleFor(x => x.Items).NotEmpty().WithMessage("يجب تحديد صنف واحد على الأقل للمردود.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("الكمية يجب أن تكون أكبر من صفر.");
        });
    }
}

public sealed class CreatePurchaseReturnCommandHandler(
    IRepository<PurchaseInvoice> invoices,
    IRepository<Item> items,
    IRepository<PurchaseReturn> returns,
    IRepository<PurchaseReturnItem> returnItems,
    IRepository<CashierShift> shifts,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    IPostingService postingService,
    IFifoCostService fifoCost,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<CreatePurchaseReturnCommand, Result<PurchaseReturnDto>>
{
    public async Task<Result<PurchaseReturnDto>> Handle(CreatePurchaseReturnCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<PurchaseReturnDto>.Failure("يجب تسجيل الدخول أولاً قبل تسجيل مردود شراء.");
        }

        var invoice = await invoices.Query()
            .Include(i => i.Supplier)
            .Include(i => i.Warehouse)
            .Include(i => i.Items).ThenInclude(it => it.Item)
            .Include(i => i.Items).ThenInclude(it => it.ItemUnit).ThenInclude(u => u.UnitOfMeasure)
            .Where(i => i.Id == request.PurchaseInvoiceId)
            .FirstOrDefaultAsync(ct);

        if (invoice is null)
        {
            return Result<PurchaseReturnDto>.Failure("الفاتورة غير موجودة.");
        }

        if (invoice.Status != InvoiceStatus.Posted)
        {
            return Result<PurchaseReturnDto>.Failure("لا يمكن عمل مردود إلا على فاتورة شراء مرحّلة.");
        }

        var warehouseId = request.WarehouseId ?? invoice.WarehouseId;
        if (warehouseId is null)
        {
            return Result<PurchaseReturnDto>.Failure("لا يوجد مخزن مرتبط بالفاتورة لتسجيل المرتجع فيه.");
        }

        var previouslyReturned = await (
                from ri in returnItems.Query()
                join r in returns.Query() on ri.PurchaseReturnId equals r.Id
                where r.PurchaseInvoiceId == invoice.Id
                group ri by ri.PurchaseInvoiceItemId into g
                select new { PurchaseInvoiceItemId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToListAsync(ct);

        var lineLookup = invoice.Items.ToDictionary(i => i.Id);
        var requested = request.Items.Where(i => i.Quantity > 0).ToList();

        if (requested.Count == 0)
        {
            return Result<PurchaseReturnDto>.Failure("يجب تحديد كمية مرتجعة أكبر من صفر.");
        }

        var resolved = new List<(PurchaseInvoiceItem Line, decimal Quantity)>();
        foreach (var line in requested)
        {
            if (!lineLookup.TryGetValue(line.PurchaseInvoiceItemId, out var invoiceLine))
            {
                return Result<PurchaseReturnDto>.Failure("أحد البنود المحددة غير موجود في الفاتورة.");
            }

            var already = previouslyReturned.FirstOrDefault(p => p.PurchaseInvoiceItemId == line.PurchaseInvoiceItemId)?.Quantity ?? 0m;
            var returnable = invoiceLine.Quantity - already;
            if (line.Quantity > returnable)
            {
                return Result<PurchaseReturnDto>.Failure(
                    $"الكمية المرجعة للصنف «{invoiceLine.Item.Name}» تتجاوز الكمية المتاحة للرد ({returnable:N0}).");
            }

            resolved.Add((invoiceLine, line.Quantity));
        }

        var itemIds = resolved.Select(r => r.Line.ItemId).Distinct().ToList();
        var loadedItems = await items.Query()
            .Include(i => i.Units)
            .Include(i => i.Stocks)
            .Where(i => itemIds.Contains(i.Id))
            .ToListAsync(ct);
        var itemLookup = loadedItems.ToDictionary(i => i.Id);

        PurchaseReturn purchaseReturn;
        string number;

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

        try
        {
            number = await numberGenerator.NextAsync(NumberSeries.PurchaseReturn, ct);

            purchaseReturn = PurchaseReturn.Create(
                number,
                invoice.Id,
                warehouseId.Value,
                invoice.SupplierId,
                invoice.PaymentType,
                request.Notes,
                DateTime.Now);

            foreach (var (line, quantity) in resolved)
            {
                var unit = invoice.Items.First(i => i.Id == line.Id).ItemUnit;
                var effectiveUnitCost = line.Quantity > 0 ? line.LineTotal / line.Quantity : line.UnitCost;
                purchaseReturn.AddItem(line.Id, line.ItemId, line.ItemUnitId, quantity, effectiveUnitCost);

                var item = itemLookup[line.ItemId];
                var stock = item.Stocks.FirstOrDefault(s => s.WarehouseId == warehouseId.Value);
                if (stock is null)
                {
                    return Result<PurchaseReturnDto>.Failure($"الصنف {line.Item.Name} غير متواجد في المخزن المحدد.");
                }

                var baseQuantity = quantity * unit.ConversionFactor;

                // مرتجع الشراء لازم يخرج من طبقات الفاتورة نفسها، وإلا الكمية بترجع للمورد
                // والطبقة القديمة بتفضل بكاملها، فالبيع بعدها بياخد تكلفة قديمة وربح غلط.
                var consumed = await fifoCost.ConsumeFromPurchaseAsync(
                    item.Id,
                    warehouseId.Value,
                    invoice.Id,
                    baseQuantity,
                    unit.PurchaseCost,
                    "PurchaseReturn",
                    purchaseReturn.ReturnDate,
                    purchaseReturn.Id,
                    line.Id,
                    ct);

                if (!consumed.IsSuccess)
                {
                    return Result<PurchaseReturnDto>.Failure(consumed.Error!);
                }

                // متوسط التكلفة بيتعكس بسعر الفاتورة نفسه (اللي المورد بيداين عليه)،
                // مش بتكلفة الطبقة: القيمة المحاسبية والكميات الفيزيائية بعدّين منفصلين.
                item.ReversePurchaseCost(stock.Quantity, baseQuantity, unit.PurchaseCost);

                item.AdjustStock(
                    warehouseId.Value,
                    -baseQuantity,
                    StockMovementType.PurchaseReturn,
                    reference: number);
            }

            var defaultsResult = await accountDefaults.GetAsync(ct);
            if (!defaultsResult.IsSuccess)
            {
                return Result<PurchaseReturnDto>.Failure(defaultsResult.Error!);
            }

            var defaults = defaultsResult.Value!;

            var returnTotal = purchaseReturn.Total;
            var paidNotReturned = Math.Max(0m, invoice.PaidAmount - invoice.ReturnedAmount);
            var cashRefund = Math.Min(returnTotal, Math.Round(paidNotReturned, 2, MidpointRounding.AwayFromZero));
            var payableReduction = returnTotal - cashRefund;

            var postingLines = new List<PostingLine>();

            if (cashRefund > 0m)
            {
                postingLines.Add(new PostingLine(defaults.CashId, cashRefund, 0m, $"استلام رد نقدي من المورد (مردود شراء {number})"));
            }

            if (payableReduction > 0m)
            {
                postingLines.Add(new PostingLine(defaults.PayableId, payableReduction, 0m, "تخفيض ذمم الموردين", SupplierId: invoice.SupplierId));
            }

            postingLines.Add(new PostingLine(defaults.InventoryId, 0m, returnTotal, $"إخراج البضاعة المرتجعة من المخزن (مردود شراء {number})"));

            var posting = await postingService.PostAsync(
                new PostJournalEntryRequest(
                    JournalType.PurchaseReturn,
                    DateTime.Now,
                    $"مردود شراء رقم {number}",
                    currentUser.UserId,
                    postingLines,
                    PostingSourceType.PurchaseReturn,
                    purchaseReturn.Id,
                    number),
                ct);

            if (!posting.IsSuccess)
            {
                return Result<PurchaseReturnDto>.Failure(posting.Error!);
            }

            purchaseReturn.SetJournalEntry(posting.Value);
            returns.Add(purchaseReturn);
            invoice.RegisterReturn(purchaseReturn.Total);

            purchaseReturn.AttachToShift(await ShiftLink.OpenShiftIdAsync(shifts, currentUser, ct));
                        await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<PurchaseReturnDto>.Failure(ex.Message);
        }

        var unitNames = invoice.Items.ToDictionary(i => i.Id, i => i.ItemUnit.UnitOfMeasure.Name);

        var dto = new PurchaseReturnDto(
            purchaseReturn.Id,
            purchaseReturn.Number,
            purchaseReturn.ReturnDate,
            purchaseReturn.PurchaseInvoiceId,
            invoice.Number,
            purchaseReturn.SupplierId,
            purchaseReturn.SupplierId.HasValue && invoice.Supplier != null ? invoice.Supplier.Name : null,
            purchaseReturn.Total,
            purchaseReturn.Notes,
            invoice.ReturnedAmount,
            purchaseReturn.Items.Select(x => new PurchaseReturnItemDto(
                x.Id,
                x.ItemId,
                itemLookup[x.ItemId].Name,
                unitNames.GetValueOrDefault(x.PurchaseInvoiceItemId, string.Empty),
                x.Quantity,
                x.UnitCost,
                x.LineTotal)).ToList());

        return Result<PurchaseReturnDto>.Success(dto);
    }
}
