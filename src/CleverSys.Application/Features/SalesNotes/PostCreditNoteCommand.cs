using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.SalesNotes;

public sealed record PostCreditNoteCommand(
    DateTime NoteDate,
    Guid? SalesInvoiceId,
    Guid? SalesReturnId,
    Guid? CustomerId,
    string ReasonForIssue,
    decimal SubTotal,
    decimal TaxRate = 0m,
    bool RefundInCash = false,
    Guid? CashAccountId = null,
    List<SalesCreditNoteItemRequest>? Items = null)
    : IRequest<Result<SalesCreditNoteDto>>;

public sealed class PostCreditNoteCommandValidator : AbstractValidator<PostCreditNoteCommand>
{
    public PostCreditNoteCommandValidator()
    {
        RuleFor(x => x.NoteDate).NotEmpty();
        RuleFor(x => x.SubTotal).GreaterThan(0).WithMessage("القيمة الأساسية للإشعار يجب أن أكبر من صفر.");
        RuleFor(x => x.TaxRate).InclusiveBetween(0m, 1m).WithMessage("نسبة الضريبة يجب أن تكون بين 0% و 100%.");
        RuleFor(x => x.ReasonForIssue).NotEmpty().WithMessage("يجب توضيح سبب إصدار الإشعار.");
        RuleFor(x => x.RefundInCash).Must((cmd, refund) => !refund || cmd.CashAccountId.HasValue)
            .WithMessage("يجب تحديد حساب الخزنة عند الرد النقدي الفوري.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("الكمية يجب أن تكون أكبر من صفر.");
        });
    }
}

public sealed class PostCreditNoteCommandHandler(
    IRepository<SalesCreditNote> notes,
    IRepository<SalesCreditNoteItem> noteItems,
    IRepository<Customer> customers,
    IRepository<Item> items,
    IRepository<SalesInvoice> invoices,
IRepository<SalesReturn> salesReturns,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    ISalesNotePostingService postingService,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<PostCreditNoteCommand, Result<SalesCreditNoteDto>>
{
    public async Task<Result<SalesCreditNoteDto>> Handle(PostCreditNoteCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<SalesCreditNoteDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var period = await postingService.EnsurePeriodAllowsAsync(request.NoteDate, ct);
        if (!period.IsSuccess)
        {
            return Result<SalesCreditNoteDto>.Failure(period.Error!);
        }

        Customer? customer = null;
        SalesInvoice? invoice = null;
        SalesReturn? salesReturn = null;

        if (request.SalesInvoiceId.HasValue)
        {
            invoice = await invoices.Query()
                .Include(i => i.Customer)
                .Include(i => i.Items).ThenInclude(it => it.Item)
                .Include(i => i.Items).ThenInclude(it => it.ItemUnit).ThenInclude(u => u.UnitOfMeasure)
                .FirstOrDefaultAsync(i => i.Id == request.SalesInvoiceId.Value && !i.IsDeleted, ct);

            if (invoice is null)
            {
                return Result<SalesCreditNoteDto>.Failure("الفاتورة غير موجودة.");
            }

            if (invoice.Status != InvoiceStatus.Posted)
            {
                return Result<SalesCreditNoteDto>.Failure("لا يمكن إصدار إشعار دائن إلا على فاتورة بيع مرحّلة.");
            }

            customer = invoice.Customer;

var invoiced = request.Items is not null
                ? request.Items.Where(i => i.Quantity > 0).Sum(i => i.Quantity * i.UnitPrice)
                : 0m;
            var requestedTotal = invoiced > 0 && Math.Abs(invoiced - request.SubTotal) > 0.01m
                ? invoiced
                : request.SubTotal;

            if (request.RefundInCash)
            {
                var alreadyRefunded = await notes.Query()
                    .Where(n => n.SalesInvoiceId == invoice.Id && n.SettlementState == NoteSettlementState.Settled)
                    .SumAsync(n => (decimal?)n.Total, ct) ?? 0m;
                var refundable = Math.Max(0m, invoice.PaidAmount - invoice.CreditNoteAmount - alreadyRefunded);
                if (requestedTotal > refundable)
                {
                    return Result<SalesCreditNoteDto>.Failure($"المبلغ المطلوب ردّه ({requestedTotal:N2}) يتجاوز المبلغ المدفوع القابل للرد ({refundable:N2}).");
                }
            }
            else
            {
                var remainingToCredit = Math.Max(0m, invoice.RemainingAmount);
                if (requestedTotal > remainingToCredit)
                {
                    return Result<SalesCreditNoteDto>.Failure($"الإشعار الدائن ({requestedTotal:N2}) يتجاوز المبلغ المتبقي الذي يمكن ردّه للفاتورة ({remainingToCredit:N2}).");
                }
            }
        }
        else if (request.SalesReturnId.HasValue)
        {
            salesReturn = await salesReturns.Query()
                .Include(r => r.Items)
                .FirstOrDefaultAsync(r => r.Id == request.SalesReturnId.Value && !r.IsDeleted, ct);

            if (salesReturn is null)
            {
                return Result<SalesCreditNoteDto>.Failure("المردود غير موجود.");
            }

            if (salesReturn.Total > 0 && request.SubTotal > salesReturn.Total)
            {
                return Result<SalesCreditNoteDto>.Failure($"الإشعار الدائن ({request.SubTotal:N2}) يتجاوز قيمة المردود ({salesReturn.Total:N2}).");
            }

            customer = await customers.Query().FirstOrDefaultAsync(c => c.Id == salesReturn.CustomerId && !c.IsDeleted, ct);
        }
        else
        {
            if (currentUser.Role != UserRole.Admin)
            {
                return Result<SalesCreditNoteDto>.Failure("إصدار إشعار دائن مستقل (بدون ربط) مسموح للأدمن فقط.");
            }

            if (!request.CustomerId.HasValue)
            {
                return Result<SalesCreditNoteDto>.Failure("يجب تحديد العميل للإشعار الدائن المستقل.");
            }

            customer = await customers.Query().FirstOrDefaultAsync(c => c.Id == request.CustomerId.Value && !c.IsDeleted, ct);
            if (customer is null)
            {
                return Result<SalesCreditNoteDto>.Failure("العميل غير موجود.");
            }
        }

        if (customer is null)
        {
            return Result<SalesCreditNoteDto>.Failure("العميل المرتبط غير موجود.");
        }

        var defaultsResult = await accountDefaults.GetAsync(ct);
        if (!defaultsResult.IsSuccess)
        {
            return Result<SalesCreditNoteDto>.Failure(defaultsResult.Error!);
        }

        var defaults = defaultsResult.Value!;
        var taxAmount = request.SubTotal * request.TaxRate;

        var itemLookup = new Dictionary<Guid, Item>();
        if (invoice is not null && request.Items is not null && request.Items.Count > 0)
        {
            var itemIds = request.Items.Where(i => i.ItemId != Guid.Empty).Select(i => i.ItemId).Distinct().ToList();
            itemLookup = await items.Query().AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);

            if (itemLookup.Count != itemIds.Count)
            {
                return Result<SalesCreditNoteDto>.Failure("أحد الأصناف المحددة في الإشعار غير موجود.");
            }

            if (request.Items.Any(i => i.SalesInvoiceItemId.HasValue && !invoice.Items.Any(inv => inv.Id == i.SalesInvoiceItemId.Value)))
            {
                return Result<SalesCreditNoteDto>.Failure("أحد البنود المحددة لا ينتمي للفاتورة.");
            }

            var previouslyCredited = await (
                    from ci in noteItems.Query()
                    join cn in notes.Query() on ci.SalesCreditNoteId equals cn.Id
                    where cn.SalesInvoiceId == invoice.Id
                    group ci by ci.SalesInvoiceItemId into g
                    select new { SalesInvoiceItemId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                .ToListAsync(ct);

            var creditedLookup = previouslyCredited.ToDictionary(p => p.SalesInvoiceItemId ?? Guid.Empty, p => p.Quantity);
            var lineLookup = invoice.Items.ToDictionary(i => i.Id);

            foreach (var line in request.Items.Where(i => i.Quantity > 0))
            {
                if (!line.SalesInvoiceItemId.HasValue || !lineLookup.TryGetValue(line.SalesInvoiceItemId.Value, out var invoiceLine))
                {
                    return Result<SalesCreditNoteDto>.Failure("يجب تحديد بند الفاتورة الذي يُردّ عليه الإشعار.");
                }

                var already = creditedLookup.GetValueOrDefault(line.SalesInvoiceItemId.Value, 0m);
                var creditable = Math.Max(0m, invoiceLine.Quantity - already);
                if (line.Quantity > creditable)
                {
                    return Result<SalesCreditNoteDto>.Failure($"الكمية المردودة للصنف «{invoiceLine.Item.Name}» تتجاوز الكمية المتاحة ({creditable:N0}).");
                }
            }
        }

        string number;
        SalesCreditNote note;

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            number = await numberGenerator.NextAsync(NumberSeries.CreditNote, ct);

            note = SalesCreditNote.Create(
                number,
                request.NoteDate,
                request.SalesInvoiceId,
                request.SalesReturnId,
                customer.Id,
                request.ReasonForIssue,
                request.SubTotal,
                request.TaxRate,
                taxAmount,
                request.SubTotal + taxAmount,
                standaloneAllowed: request.SalesInvoiceId is null && request.SalesReturnId is null);

            if (request.Items is not null)
            {
                foreach (var item in request.Items.Where(i => i.Quantity > 0))
                {
                    note.AddItem(item.SalesInvoiceItemId, item.ItemId, item.ItemUnitId, item.Quantity, item.UnitPrice);
                }
            }

            note.Post(currentUser.UserId.Value);

            notes.Add(note);

            if (request.RefundInCash)
            {
                var refund = await postingService.PostCreditNoteRefundedGlAsync(
                    note,
                    request.CashAccountId!.Value,
                    defaults,
                    currentUser.UserId.Value,
                    ct);

                if (!refund.IsSuccess)
                {
                    await transaction.RollbackAsync(ct);
                    unitOfWork.ClearChanges();
                    return Result<SalesCreditNoteDto>.Failure(refund.Error!);
                }

                note.MarkSettled(refund.Value, currentUser.UserId.ToString());
            }
            else
            {
                var posting = await postingService.PostCreditNoteGlAsync(note, defaults, currentUser.UserId.Value, ct);
                if (!posting.IsSuccess)
                {
                    await transaction.RollbackAsync(ct);
                    unitOfWork.ClearChanges();
                    return Result<SalesCreditNoteDto>.Failure(posting.Error!);
                }

                if (request.SalesInvoiceId.HasValue)
                {
                    invoice!.RegisterCreditNote(note.Total);
                }
            }

            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            unitOfWork.ClearChanges();
            throw;
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            unitOfWork.ClearChanges();
            return Result<SalesCreditNoteDto>.Failure(ex.Message);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            unitOfWork.ClearChanges();
            return Result<SalesCreditNoteDto>.Failure(ex.Message);
        }

        return Result<SalesCreditNoteDto>.Success(new SalesCreditNoteDto(
            note.Id,
            note.Number,
            note.NoteDate,
            note.SalesInvoiceId,
            invoice?.Number ?? salesReturn?.SalesInvoice?.Number,
            note.SalesReturnId,
            salesReturn?.Number,
            customer.Id,
            customer.Name,
            note.ReasonForIssue,
            note.SubTotal,
            note.TaxRate,
            note.TaxAmount,
            note.Total,
            note.Status,
            note.SettlementState,
            note.PostedByUserId,
            note.PostedAt,
            note.ReversalNoteId,
            note.SettlementJournalEntryId,
            note.Items.Select(x => new SalesCreditNoteLineDto(
                x.Id,
                x.SalesInvoiceItemId,
                x.ItemId,
                x.Item != null ? x.Item.Name : (itemLookup.GetValueOrDefault(x.ItemId)?.Name),
                x.ItemUnit != null ? x.ItemUnit.UnitOfMeasure?.Name : null,
                x.Quantity,
                x.UnitPrice,
                x.LineTotal)).ToList()));
    }
}