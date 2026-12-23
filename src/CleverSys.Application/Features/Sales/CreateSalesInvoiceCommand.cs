using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Sales;

public sealed record CreateSalesInvoiceCommand(
    DateTime InvoiceDate,
    Guid? CustomerId,
    Guid? WarehouseId,
    PaymentType PaymentType,
    Guid? CashierShiftId,
    Guid? CreatedByUserId,
    decimal PaidAmount,
    int? InstallmentCount,
    decimal? DownPayment,
    string? Notes,
    List<SalesLineRequest> Items,
    bool AllowExpiredLots = false)
    : IRequest<Result<SalesInvoiceDto>>;

public sealed class CreateSalesInvoiceCommandValidator : AbstractValidator<CreateSalesInvoiceCommand>
{
    public CreateSalesInvoiceCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().WithMessage("يجب إضافة بند واحد على الأقل.");
        RuleFor(x => x.WarehouseId).NotNull().WithMessage("يجب تحديد المخزن.");
        RuleFor(x => x.PaidAmount).GreaterThanOrEqualTo(0);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("الكمية يجب أن تكون أكبر من صفر.");
            item.RuleFor(x => x.FinalPrice).GreaterThanOrEqualTo(0);
        });
        RuleFor(x => x.CustomerId)
            .NotNull().When(x => x.PaymentType != PaymentType.Cash)
            .WithMessage("الفاتورة الآجلة أو بالتقسيط تتطلب تحديد عميل.");
        RuleFor(x => x.InstallmentCount)
            .GreaterThanOrEqualTo(2).When(x => x.PaymentType == PaymentType.Installment)
            .WithMessage("عدد الأقساط يجب أن يكون اثنين على الأقل.");
    }
}

public sealed class CreateSalesInvoiceCommandHandler(
    IRepository<SalesInvoice> invoices,
    IRepository<Item> items,
    IRepository<CashierShift> shifts,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    IPostingService postingService,
    IAccountDefaultsService accountDefaults,
    IFifoCostService fifoCost,
    IRepository<InventoryCostLayer> costLayers)
    : IRequestHandler<CreateSalesInvoiceCommand, Result<SalesInvoiceDto>>
{
    public async Task<Result<SalesInvoiceDto>> Handle(CreateSalesInvoiceCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<SalesInvoiceDto>.Failure("يجب تسجيل الدخول أولاً قبل إصدار فاتورة.");
        }

        if (!request.CashierShiftId.HasValue)
        {
            var openShift = await shifts.Query()
                .Where(s => !s.IsDeleted && s.UserId == currentUser.UserId.Value && s.Status == Domain.Enums.ShiftStatus.Open)
                .OrderByDescending(s => s.OpenedAt)
                .FirstOrDefaultAsync(ct);

            if (openShift is null)
            {
                return Result<SalesInvoiceDto>.Failure("لا توجد وردية مفتوحة — افتح وردية أولاً قبل إصدار الفاتورة.");
            }

            request = request with
            {
                CashierShiftId = openShift.Id,
                CreatedByUserId = currentUser.UserId.Value,
            };
        }
        else
        {
            // وردية جاية صريحة من الشاشة: لازم تكون موجودة ومفتوحة،
            // وغير الأدمن مسموح له بولايته هو بس — البيع بيتسجّل باسم صاحب الوردية.
            var requestedShift = await shifts.Query()
                .FirstOrDefaultAsync(
                    s => s.Id == request.CashierShiftId!.Value && !s.IsDeleted,
                    ct);

            if (requestedShift is null || requestedShift.Status != Domain.Enums.ShiftStatus.Open)
            {
                return Result<SalesInvoiceDto>.Failure(
                    "الوردية المحددة غير موجودة أو مغلقة — اختر وردية مفتوحة قبل إصدار الفاتورة.");
            }

            var isAdmin = currentUser.Role == UserRole.Admin;
            if (!isAdmin && requestedShift.UserId != currentUser.UserId.Value)
            {
                return Result<SalesInvoiceDto>.Failure(
                    "مش مسموح تسجّل بيع على وردية مش بتاعتك — البيع بيتسجّل باسم صاحب الوردية.");
            }

            if (request.CreatedByUserId is null)
            {
                request = request with { CreatedByUserId = currentUser.UserId.Value };
            }
        }

        var warehouseId = request.WarehouseId!.Value;

        var lineItemIds = request.Items.Select(i => i.ItemId).Distinct().ToList();
        var loadedItems = await items.Query()
            .Include(i => i.Units)
            .Include(i => i.Stocks)
            .Where(i => lineItemIds.Contains(i.Id))
            .ToListAsync(ct);

        var itemLookup = loadedItems.ToDictionary(i => i.Id);

        // الصلاحية قبل أي خصم من المخزون: نشوف الدفعة اللي البيع هيمسكها فعلاً.
        // ترتيب الصرف بالأقرب انتهاءً، فأي طبقة منتهية ليها رصيد هي أول اللي هتتصرف.
        var today = DateOnly.FromDateTime(DateTime.Today);
        var expiredPerItem = await costLayers.Query()
            .AsNoTracking()
            .Where(l => l.WarehouseId == warehouseId
                        && lineItemIds.Contains(l.ItemId)
                        && l.RemainingQuantity > 0m
                        && l.ExpiryDate != null
                        && l.ExpiryDate < today)
            .Select(l => new { l.ItemId, l.LotNumber, ExpiryDate = l.ExpiryDate!.Value })
            .ToListAsync(ct);

        var expiredLots = expiredPerItem
            .GroupBy(x => x.ItemId)
            .Select(g => g.OrderBy(x => x.ExpiryDate).First())
            .ToList();

        string? expiredMarker = null;
        if (expiredLots.Count > 0)
        {
            var details = string.Join("؛ ", expiredLots.Select(e =>
                $"«{itemLookup[e.ItemId].Name}» دفعة {e.LotNumber ?? "بدون لوط"} انتهت {e.ExpiryDate:dd/MM/yyyy}"));

            if (!request.AllowExpiredLots)
            {
                return Result<SalesInvoiceDto>.Failure(
                    $"فيه بضاعة هتتصرف من دفعات منتهية الصلاحية: {details}. لو البيع من دفعة منتهية مقصود، اضغط «أكد البيع من دفعة منتهية» وأعد المحاولة.");
            }

            expiredMarker = "[بيع من دفعة منتهية] " + details + " — تم التأكيد بواسطة المستخدم.";
        }

        var invoiceNotes = string.IsNullOrWhiteSpace(expiredMarker)
            ? request.Notes
            : string.IsNullOrWhiteSpace(request.Notes)
                ? expiredMarker
                : request.Notes.Trim() + "\n" + expiredMarker;

        string number;
        SalesInvoice invoice;

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

        try
        {
            number = await numberGenerator.NextAsync(NumberSeries.SalesInvoice, ct);

            invoice = SalesInvoice.Create(
                number,
                request.InvoiceDate,
                request.CustomerId,
                warehouseId,
                request.PaymentType,
                request.CashierShiftId,
                request.CreatedByUserId,
                invoiceNotes);

            var resolvedLines = new List<(Item Item, ItemUnit Unit, ItemWarehouseStock Stock, decimal BaseQuantity)>();
            decimal totalCogs = 0;

            foreach (var line in request.Items)
            {
                if (!itemLookup.TryGetValue(line.ItemId, out var item))
                {
                    return Result<SalesInvoiceDto>.Failure($"الصنف {line.ItemId} غير موجود.");
                }

                // إعادة التحقق لحظة الحفظ: السلة ممكن تكون اتفتحت قبل ما الصنف يتوقف.
                // الرفض بيحصل قبل أي خصم من المخزون وقبل الترحيل، وجوه نفس المعاملة.
                if (!item.IsActive)
                {
                    return Result<SalesInvoiceDto>.Failure($"الصنف «{item.Name}» موقوف — مش متاح للبيع. احذف البند من التذكرة أو فعّل الصنف الأول.");
                }

                var unit = item.Units.FirstOrDefault(u => u.Id == line.ItemUnitId);
                if (unit is null)
                {
                    return Result<SalesInvoiceDto>.Failure($"الوحدة المحددة غير مسجلة للصنف {item.Name}.");
                }

                var stock = item.Stocks.FirstOrDefault(s => s.WarehouseId == warehouseId);
                if (stock is null)
                {
                    return Result<SalesInvoiceDto>.Failure($"الصنف {item.Name} غير متواجد في المخزن المحدد.");
                }

                var baseQuantity = line.Quantity * unit.ConversionFactor;
                if (stock.AvailableQuantity < baseQuantity)
                {
                    return Result<SalesInvoiceDto>.Failure(
                        $"الكمية المتاحة للصنف {item.Name} غير كافية (المتاح: {stock.AvailableQuantity:N0} {unit.UnitOfMeasure?.Name}).");
                }

                invoice.AddItem(line.ItemId, line.ItemUnitId, line.Quantity, line.DefaultPrice, line.FinalPrice, line.DiscountAmount, line.ScannedBarcode, line.VariantDescription);
                var createdLine = invoice.Items.Last();

                // تكلفة البند من طبقات الوارد أولاً صادر أولاً (أقدم دفعة أولاً)،
                // وبنربط الاستهلاك بسطر الفاتورة عشان المرتجع يرجّع لنفس الطبقة.
                var cogs = await fifoCost.ConsumeAsync(
                    item.Id,
                    warehouseId,
                    baseQuantity,
                    unit.PurchaseCost,
                    "SalesIssue",
                    request.InvoiceDate,
                    invoice.Id,
                    createdLine.Id,
                    ct);

                if (!cogs.IsSuccess)
                {
                    return Result<SalesInvoiceDto>.Failure(cogs.Error!);
                }

                totalCogs += cogs.Value;
                resolvedLines.Add((item, unit, stock, baseQuantity));
            }

            invoice.SetPayment(request.PaidAmount);

            if (request.PaymentType == PaymentType.Installment)
            {
                invoice.AddInstallmentPlan(request.InstallmentCount!.Value, request.DownPayment ?? 0, request.InvoiceDate);
            }

            foreach (var (item, _, _, baseQuantity) in resolvedLines)
            {
                item.AdjustStock(
                    warehouseId,
                    -baseQuantity,
                    StockMovementType.SalesIssue,
                    reference: number);
            }
            invoice.MarkPosted();

            // الترحيل المحاسبي التلقائي: Dr النقدية/ذمم العملاء → Cr المبيعات + زوج تكلفة المبيعات
            var defaultsResult = await accountDefaults.GetAsync(ct);
            if (!defaultsResult.IsSuccess)
            {
                return Result<SalesInvoiceDto>.Failure(defaultsResult.Error!);
            }

            var da = defaultsResult.Value!;
            var postingLines = new List<PostingLine>();

            if (invoice.PaidAmount > 0)
            {
                postingLines.Add(new PostingLine(da.CashId, invoice.PaidAmount, 0, "من حـ/ الخزينة"));
            }

            var receivableAmount = invoice.Total - invoice.PaidAmount;
            if (receivableAmount > 0)
            {
                postingLines.Add(new PostingLine(da.ReceivableId, receivableAmount, 0, "من حـ/ ذمم العملاء", CustomerId: invoice.CustomerId));
            }

            postingLines.Add(new PostingLine(da.RevenueId, 0, invoice.Total, "إلى حـ/ المبيعات"));

            if (totalCogs > 0)
            {
                postingLines.Add(new PostingLine(da.CogsId, totalCogs, 0, "من حـ/ تكلفة البضاعة المباعة"));
                postingLines.Add(new PostingLine(da.InventoryId, 0, totalCogs, "إلى حـ/ المخزون"));
            }

            var posting = await postingService.PostAsync(new PostJournalEntryRequest(
                JournalType.Sales,
                request.InvoiceDate,
                $"فاتورة بيع رقم {number}",
                request.CreatedByUserId,
                postingLines,
                PostingSourceType.SalesInvoice,
                invoice.Id,
                number), ct);

            if (!posting.IsSuccess)
            {
                return Result<SalesInvoiceDto>.Failure(posting.Error!);
            }

            invoices.Add(invoice);
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<SalesInvoiceDto>.Failure(ex.Message);
        }

        var dto = await ProjectToDto(invoice.Id, ct);

        return Result<SalesInvoiceDto>.Success(dto);
    }

    private async Task<SalesInvoiceDto> ProjectToDto(Guid invoiceId, CancellationToken ct)
    {
        var dto = await invoices.Query()
            .AsNoTracking()
            .Include(i => i.Customer)
            .Include(i => i.Warehouse)
            .Include(i => i.Items).ThenInclude(it => it.ItemUnit).ThenInclude(u => u.UnitOfMeasure)
            .Where(i => i.Id == invoiceId)
            .Select(i => new SalesInvoiceDto(
                i.Id,
                i.Number,
                i.InvoiceDate,
                i.CustomerId,
                i.Customer != null ? i.Customer.Name : null,
                i.WarehouseId,
                i.Warehouse != null ? i.Warehouse.Name : null,
                i.PaymentType,
                i.Status,
                i.SubTotal,
                i.DiscountAmount,
                i.Total,
                i.ReturnedAmount,
                i.PaidAmount,
                i.DebitNoteAmount,
                i.CreditNoteAmount,
                i.RemainingAmount,
                i.Items.Select(x => new SalesInvoiceItemDto(
                    x.Id,
                    x.ItemId,
                    x.Item.Name,
                    x.ItemUnit.UnitOfMeasure.Name,
                    x.Quantity,
                    x.DefaultPrice,
                    x.FinalPrice,
                    x.DiscountAmount,
                    x.LineTotal,
                    x.ScannedBarcode,
                    x.VariantDescription)).ToList()))
            .FirstAsync(ct);

        return dto;
    }
}

