using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Shifts;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Sales;

/// <summary>طريقة رد قيمة المرتجع: تلقائي زي الأول، كاش، أو رصيد على حساب العميل.</summary>
public enum SalesReturnRefundMode
{
    Auto = 1,
    Cash = 2,
    CustomerCredit = 3,
}

public sealed record CreateSalesReturnCommand(
    Guid SalesInvoiceId,
    Guid? WarehouseId,
    string? Notes,
    List<SalesReturnLineRequest> Items,
    string? Reason = null,
    SalesReturnRefundMode RefundMode = SalesReturnRefundMode.Auto)
    : IRequest<Result<SalesReturnDto>>;

public sealed class CreateSalesReturnCommandValidator : AbstractValidator<CreateSalesReturnCommand>
{
    public CreateSalesReturnCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().WithMessage("يجب تحديد صنف واحد على الأقل للمردود.");
        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithMessage("سبب المرتجع إلزامي — اكتب سبب واضح.")
            .MinimumLength(3)
            .When(x => !string.IsNullOrWhiteSpace(x.Reason))
            .WithMessage("سبب المرتجع قصير جداً — اكتب سبب واضح.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("الكمية يجب أن تكون أكبر من صفر.");
        });
    }
}

public sealed class CreateSalesReturnCommandHandler(
    IRepository<SalesInvoice> invoices,
    IRepository<Item> items,
    IRepository<SalesReturn> returns,
    IRepository<SalesReturnItem> returnItems,
    IRepository<CashierShift> shifts,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    IPostingService postingService,
    IFifoCostService fifoCost,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<CreateSalesReturnCommand, Result<SalesReturnDto>>
{
    public async Task<Result<SalesReturnDto>> Handle(CreateSalesReturnCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<SalesReturnDto>.Failure("يجب تسجيل الدخول أولاً قبل تسجيل مردود.");
        }

        var invoice = await invoices.Query()
            .Include(i => i.Customer)
            .Include(i => i.Warehouse)
            .Include(i => i.Items).ThenInclude(it => it.Item)
            .Include(i => i.Items).ThenInclude(it => it.ItemUnit).ThenInclude(u => u.UnitOfMeasure)
            .Where(i => i.Id == request.SalesInvoiceId && !i.IsDeleted)
            .FirstOrDefaultAsync(ct);

        if (invoice is null)
        {
            return Result<SalesReturnDto>.Failure("الفاتورة غير موجودة.");
        }

        if (invoice.Status != InvoiceStatus.Posted)
        {
            return Result<SalesReturnDto>.Failure("لا يمكن عمل مردود إلا على فاتورة بيع مرحّلة.");
        }

        // المرتجع القديم (بعد أسبوع من تاريخ الفاتورة) بموافقة المالك بس.
        if (invoice.InvoiceDate.Date < DateTime.Today.AddDays(-7)
            && currentUser.Role != UserRole.Admin)
        {
            return Result<SalesReturnDto>.Failure(
                "المرتجع على فاتورة قديمة (أكثر من أسبوع) محتاج موافقة صاحب المحل.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return Result<SalesReturnDto>.Failure("سبب المرتجع إلزامي — اكتب سبب واضح.");
        }

        var warehouseId = request.WarehouseId ?? invoice.WarehouseId;
        if (warehouseId is null)
        {
            return Result<SalesReturnDto>.Failure("لا يوجد مخزن مرتبط بالفاتورة لتسجيل المرتجع فيه.");
        }

        var previouslyReturned = await (
                from ri in returnItems.Query()
                join r in returns.Query() on ri.SalesReturnId equals r.Id
                where r.SalesInvoiceId == invoice.Id
                group ri by ri.SalesInvoiceItemId into g
                select new { SalesInvoiceItemId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToListAsync(ct);

        var lineLookup = invoice.Items.ToDictionary(i => i.Id);
        var requested = request.Items
            .Where(i => i.Quantity > 0)
            .ToList();

        if (requested.Count == 0)
        {
            return Result<SalesReturnDto>.Failure("يجب تحديد كمية مرتجعة أكبر من صفر.");
        }

        var resolved = new List<(SalesInvoiceItem Line, decimal Quantity)>();
        foreach (var line in requested)
        {
            if (!lineLookup.TryGetValue(line.SalesInvoiceItemId, out var invoiceLine) || invoiceLine.ItemId == Guid.Empty)
            {
                return Result<SalesReturnDto>.Failure("أحد البنود المحددة غير موجود في الفاتورة.");
            }

            var already = previouslyReturned.FirstOrDefault(p => p.SalesInvoiceItemId == line.SalesInvoiceItemId)?.Quantity ?? 0m;
            var returnable = invoiceLine.Quantity - already;
            if (line.Quantity > returnable)
            {
                return Result<SalesReturnDto>.Failure(
                    $"الكمية المرتجعة للصنف «{invoiceLine.Item.Name}» تتجاوز الكمية المتاحة للرد ({returnable:N0}).");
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

        string number;
        SalesReturn salesReturn;
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

        try
        {
            number = await numberGenerator.NextAsync(NumberSeries.SalesReturn, ct);

            salesReturn = SalesReturn.Create(
                number,
                invoice.Id,
                warehouseId.Value,
                invoice.CustomerId,
                invoice.PaymentType,
                request.Notes,
                DateTime.Now);

            salesReturn.SetReason(request.Reason!);

            var totalCost = 0m;
            foreach (var (line, quantity) in resolved)
            {
                var unit = invoice.Items.First(i => i.Id == line.Id).ItemUnit;
                var effectiveUnitPrice = line.Quantity > 0 ? line.LineTotal / line.Quantity : line.FinalPrice;
                salesReturn.AddItem(line.Id, line.ItemId, line.ItemUnitId, quantity, effectiveUnitPrice);

                var item = itemLookup[line.ItemId];
                var baseQuantity = quantity * unit.ConversionFactor;
                var stock = item.Stocks.FirstOrDefault(s => s.WarehouseId == warehouseId.Value);
                if (stock is null)
                {
                    return Result<SalesReturnDto>.Failure($"الصنف {line.Item.Name} غير متواجد في المخزن المحدد.");
                }

                // التكلفة المرتجعة بترجع للطبقة الأصلية اللي البيع خصم منها،
                // عشان الرصيد والتكلفة يفضلوا مظبوطين بعد كل مرتجع.
                var restored = await fifoCost.RestoreAsync(
                    line.ItemId,
                    warehouseId.Value,
                    line.Id,
                    baseQuantity,
                    unit.PurchaseCost,
                    "SalesReturn",
                    salesReturn.ReturnDate,
                    ct);

                if (!restored.IsSuccess)
                {
                    return Result<SalesReturnDto>.Failure(restored.Error!);
                }

                totalCost += restored.Value;

                item.AdjustStock(
                    warehouseId.Value,
                    baseQuantity,
                    StockMovementType.SalesReturn,
                    reference: number);
            }

            var defaultsResult = await accountDefaults.GetAsync(ct);
            if (!defaultsResult.IsSuccess)
            {
                return Result<SalesReturnDto>.Failure(defaultsResult.Error!);
            }

            var defaults = defaultsResult.Value!;

            var returnTotal = salesReturn.Total;
            var paidNotReturned = Math.Max(0m, invoice.PaidAmount - invoice.ReturnedAmount);

            // طريقة الرد: كاش، أو رصيد على حساب العميل، أو التلقائي (كاش لحد المدفوع والباقي على الحساب).
            var cashRefund = request.RefundMode switch
            {
                SalesReturnRefundMode.CustomerCredit => 0m,
                _ => Math.Min(returnTotal, Math.Round(paidNotReturned, 2, MidpointRounding.AwayFromZero)),
            };
            var receivableReduction = returnTotal - cashRefund;

            var postingLines = new List<PostingLine>
            {
                new(defaults.RevenueId, returnTotal, 0m, $"عكس إيراد المبيعات (مردود {number})"),
            };

            if (cashRefund > 0m)
            {
                postingLines.Add(new PostingLine(defaults.CashId, 0m, cashRefund, $"رد نقدي للعميل (مردود {number})"));
            }

            if (receivableReduction > 0m)
            {
                postingLines.Add(new PostingLine(defaults.ReceivableId, 0m, receivableReduction, "تخفيض ذمم العملاء", CustomerId: invoice.CustomerId));
            }

            if (totalCost > 0m)
            {
                postingLines.Add(new PostingLine(defaults.InventoryId, totalCost, 0m, "إعادة بضاعة للمخزون"));
                postingLines.Add(new PostingLine(defaults.CogsId, 0m, totalCost, "عكس تكلفة البضاعة المباعة"));
            }

            var posting = await postingService.PostAsync(
                new PostJournalEntryRequest(
                    JournalType.SalesReturn,
                    DateTime.Now,
                    $"مردود مبيعات رقم {number}",
                    currentUser.UserId,
                    postingLines,
                    PostingSourceType.SalesReturn,
                    salesReturn.Id,
                    number),
                ct);

            if (!posting.IsSuccess)
            {
                return Result<SalesReturnDto>.Failure(posting.Error!);
            }

            returns.Add(salesReturn);
            invoice.RegisterReturn(salesReturn.Total);
            salesReturn.AttachToShift(await ShiftLink.OpenShiftIdAsync(shifts, currentUser, ct));
                        await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<SalesReturnDto>.Failure(ex.Message);
        }

        var unitNames = invoice.Items.ToDictionary(i => i.Id, i => i.ItemUnit.UnitOfMeasure.Name);

        var dto = new SalesReturnDto(
            salesReturn.Id,
            salesReturn.Number,
            salesReturn.ReturnDate,
            salesReturn.PaymentType,
            salesReturn.Total,
            salesReturn.Notes,
            salesReturn.Items.Select(x => new SalesReturnItemDto(
                x.Id,
                x.ItemId,
                itemLookup[x.ItemId].Name,
                unitNames.GetValueOrDefault(x.SalesInvoiceItemId, string.Empty),
                x.Quantity,
                x.UnitPrice,
                x.LineTotal)).ToList());

        return Result<SalesReturnDto>.Success(dto);
    }
}
