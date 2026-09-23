using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.SalesNotes;

public sealed record PostDebitNoteCommand(
    DateTime NoteDate,
    Guid? SalesInvoiceId,
    Guid? CustomerId,
    string ReasonForIssue,
    decimal SubTotal,
    decimal TaxRate = 0m,
    bool CollectInCash = false,
    Guid? CashAccountId = null,
    List<SalesDebitNoteItemRequest>? Items = null)
    : IRequest<Result<SalesDebitNoteDto>>;

public sealed class PostDebitNoteCommandValidator : AbstractValidator<PostDebitNoteCommand>
{
    public PostDebitNoteCommandValidator()
    {
        RuleFor(x => x.NoteDate).NotEmpty();
        RuleFor(x => x.SubTotal).GreaterThan(0).WithMessage("القيمة الأساسية للإشعار يجب أن أكبر من صفر.");
        RuleFor(x => x.TaxRate).InclusiveBetween(0m, 1m).WithMessage("نسبة الضريبة يجب أن تكون بين 0% و 100%.");
        RuleFor(x => x.ReasonForIssue).NotEmpty().WithMessage("يجب توضيح سبب إصدار الإشعار.");
        RuleFor(x => x.CollectInCash).Must((cmd, collect) => !collect || cmd.CashAccountId.HasValue)
            .WithMessage("يجب تحديد حساب الخزنة عند التحصيل النقدي الفوري.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Quantity).GreaterThan(0).WithMessage("الكمية يجب أن تكون أكبر من صفر.");
        });
    }
}

public sealed class PostDebitNoteCommandHandler(
IRepository<SalesDebitNote> notes,
    IRepository<Customer> customers,
    IRepository<Item> items,
    IRepository<SalesInvoice> invoices,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    ISalesNotePostingService postingService,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<PostDebitNoteCommand, Result<SalesDebitNoteDto>>
{
    public async Task<Result<SalesDebitNoteDto>> Handle(PostDebitNoteCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<SalesDebitNoteDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var period = await postingService.EnsurePeriodAllowsAsync(request.NoteDate, ct);
        if (!period.IsSuccess)
        {
            return Result<SalesDebitNoteDto>.Failure(period.Error!);
        }

        Customer? customer = null;
        SalesInvoice? invoice = null;

        if (request.SalesInvoiceId.HasValue)
        {
            invoice = await invoices.Query()
                .Include(i => i.Customer)
                .Include(i => i.Items).ThenInclude(it => it.Item)
                .Include(i => i.Items).ThenInclude(it => it.ItemUnit).ThenInclude(u => u.UnitOfMeasure)
                .FirstOrDefaultAsync(i => i.Id == request.SalesInvoiceId.Value && !i.IsDeleted, ct);

            if (invoice is null)
            {
                return Result<SalesDebitNoteDto>.Failure("الفاتورة غير موجودة.");
            }

            if (invoice.Status != InvoiceStatus.Posted)
            {
                return Result<SalesDebitNoteDto>.Failure("لا يمكن إصدار إشعار مدين إلا على فاتورة بيع مرحّلة.");
            }

            customer = invoice.Customer;
        }
        else
        {
            if (currentUser.Role != UserRole.Admin)
            {
                return Result<SalesDebitNoteDto>.Failure("إصدار إشعار مدين مستقل (بدون فاتورة) مسموح للأدمن فقط.");
            }

            if (!request.CustomerId.HasValue)
            {
                return Result<SalesDebitNoteDto>.Failure("يجب تحديد العميل لإشعار المدين المستقل.");
            }

            customer = await customers.Query().FirstOrDefaultAsync(c => c.Id == request.CustomerId.Value && !c.IsDeleted, ct);
            if (customer is null)
            {
                return Result<SalesDebitNoteDto>.Failure("العميل غير موجود.");
            }
        }

        var defaultsResult = await accountDefaults.GetAsync(ct);
        if (!defaultsResult.IsSuccess)
        {
            return Result<SalesDebitNoteDto>.Failure(defaultsResult.Error!);
        }

        var defaults = defaultsResult.Value!;
        var taxAmount = request.SubTotal * request.TaxRate;

        var itemLookup = new Dictionary<Guid, Item>();
        if (request.Items is not null && request.Items.Count > 0)
        {
            var itemIds = request.Items.Where(i => i.ItemId != Guid.Empty).Select(i => i.ItemId).Distinct().ToList();
            itemLookup = await items.Query().AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);

            if (itemLookup.Count != itemIds.Count)
            {
                return Result<SalesDebitNoteDto>.Failure("أحد الأصناف المحددة في الإشعار غير موجود.");
            }

            if (invoice is not null
                && request.Items.Any(i => i.SalesInvoiceItemId.HasValue
                    && !invoice.Items.Any(inv => inv.Id == i.SalesInvoiceItemId.Value)))
            {
                return Result<SalesDebitNoteDto>.Failure("أحد البنود المحددة لا ينتمي للفاتورة.");
            }
        }

        string number;
        SalesDebitNote note;

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            number = await numberGenerator.NextAsync(NumberSeries.DebitNote, ct);

            note = SalesDebitNote.Create(
                number,
                request.NoteDate,
                request.SalesInvoiceId,
                customer.Id,
                request.ReasonForIssue,
                request.SubTotal,
                request.TaxRate,
                taxAmount,
                request.SubTotal + taxAmount,
                standaloneAllowed: request.SalesInvoiceId is null);

            if (request.Items is not null)
            {
                foreach (var item in request.Items.Where(i => i.Quantity > 0))
                {
                    note.AddItem(item.SalesInvoiceItemId, item.ItemId, item.ItemUnitId, item.Quantity, item.UnitPrice);
                }
            }

            note.Post(currentUser.UserId.Value);

            notes.Add(note);

            if (request.CollectInCash)
            {
                var collection = await postingService.PostDebitNoteCollectedGlAsync(
                    note,
                    request.CashAccountId!.Value,
                    defaults,
                    currentUser.UserId.Value,
                    ct);

                if (!collection.IsSuccess)
                {
                    await transaction.RollbackAsync(ct);
                    unitOfWork.ClearChanges();
                    return Result<SalesDebitNoteDto>.Failure(collection.Error!);
                }

                note.MarkSettled(collection.Value, currentUser.UserId.ToString());
            }
            else
            {
                var posting = await postingService.PostDebitNoteGlAsync(note, defaults, currentUser.UserId.Value, ct);
                if (!posting.IsSuccess)
                {
                    await transaction.RollbackAsync(ct);
                    unitOfWork.ClearChanges();
                    return Result<SalesDebitNoteDto>.Failure(posting.Error!);
                }

                if (request.SalesInvoiceId.HasValue)
                {
                    invoice!.RegisterDebitNote(note.Total);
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
            return Result<SalesDebitNoteDto>.Failure(ex.Message);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            unitOfWork.ClearChanges();
            return Result<SalesDebitNoteDto>.Failure(ex.Message);
        }

        return Result<SalesDebitNoteDto>.Success(new SalesDebitNoteDto(
            note.Id,
            note.Number,
            note.NoteDate,
            note.SalesInvoiceId,
            invoice?.Number,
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
            note.Items.Select(x => new SalesDebitNoteLineDto(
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