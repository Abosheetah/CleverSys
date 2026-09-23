using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.SalesNotes;

public sealed record ReverseCreditNoteCommand(Guid CreditNoteId, string? Reason = null) : IRequest<Result<SalesDebitNoteDto>>;

public sealed class ReverseCreditNoteCommandValidator : AbstractValidator<ReverseCreditNoteCommand>
{
    public ReverseCreditNoteCommandValidator()
    {
        RuleFor(x => x.CreditNoteId).NotEmpty();
    }
}

/// <summary>
/// يعكس إشعار دائن بإنشاء إشعار مدين مقابل بنفس القيمة — ترحيل عكسي في اليومية ودفتر الأستاذ.
/// </summary>
public sealed class ReverseCreditNoteCommandHandler(
IRepository<SalesCreditNote> creditNotes,
    IRepository<SalesDebitNote> debitNotes,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    ISalesNotePostingService postingService,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<ReverseCreditNoteCommand, Result<SalesDebitNoteDto>>
{
    public async Task<Result<SalesDebitNoteDto>> Handle(ReverseCreditNoteCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<SalesDebitNoteDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var original = await creditNotes.Query()
            .Include(n => n.SalesInvoice)
            .Include(n => n.Customer)
            .FirstOrDefaultAsync(n => n.Id == request.CreditNoteId, ct);

        if (original is null)
        {
            return Result<SalesDebitNoteDto>.Failure("إشعار الدائن غير موجود.");
        }

        if (original.Status != NoteStatus.Posted)
        {
            return Result<SalesDebitNoteDto>.Failure("لا يمكن عكس إشعار غير مرحّل.");
        }

        if (original.SettlementState == NoteSettlementState.Settled)
        {
            return Result<SalesDebitNoteDto>.Failure("الإشعار مُردّ نقداً — لا يمكن عكسه مباشرة؛ اعكس معالجة الرد أولاً.");
        }

        if (original.SalesInvoiceId is null && original.SalesReturnId is null && currentUser.Role != UserRole.Admin)
        {
            return Result<SalesDebitNoteDto>.Failure("عكس إشعار دائن مستقل مسموح للأدمن فقط.");
        }

        var defaultsResult = await accountDefaults.GetAsync(ct);
        if (!defaultsResult.IsSuccess)
        {
            return Result<SalesDebitNoteDto>.Failure(defaultsResult.Error!);
        }

        var defaults = defaultsResult.Value!;

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        SalesDebitNote counter;
        try
        {
            var number = await numberGenerator.NextAsync(NumberSeries.DebitNote, ct);
            var date = DateTime.Now;
            var reason = $"عكس إشعار الدائن رقم {original.Number} — {request.Reason}";

            counter = SalesDebitNote.Create(
                number,
                date,
                original.SalesInvoiceId,
                original.CustomerId,
                reason,
                original.SubTotal,
                original.TaxRate,
                original.TaxAmount,
                original.Total,
                standaloneAllowed: original.SalesInvoiceId is null);

            counter.Post(currentUser.UserId.Value);

            var posting = await postingService.PostDebitNoteGlAsync(counter, defaults, currentUser.UserId.Value, ct);
            if (!posting.IsSuccess)
            {
                return Result<SalesDebitNoteDto>.Failure(posting.Error!);
            }

debitNotes.Add(counter);

            if (original.SalesInvoiceId.HasValue)
            {
original.SalesInvoice!.RegisterDebitNote(counter.Total);
            }

            original.MarkReversed(counter.Id);

            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<SalesDebitNoteDto>.Failure(ex.Message);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<SalesDebitNoteDto>.Failure(ex.Message);
        }

        return Result<SalesDebitNoteDto>.Success(new SalesDebitNoteDto(
            counter.Id,
            counter.Number,
            counter.NoteDate,
            counter.SalesInvoiceId,
            original.SalesInvoice?.Number,
            counter.CustomerId,
            original.Customer?.Name,
            counter.ReasonForIssue,
            counter.SubTotal,
            counter.TaxRate,
            counter.TaxAmount,
            counter.Total,
            counter.Status,
            counter.SettlementState,
            counter.PostedByUserId,
            counter.PostedAt,
            counter.ReversalNoteId,
            counter.SettlementJournalEntryId,
            counter.Items.Select(x => new SalesDebitNoteLineDto(
                x.Id,
                x.SalesInvoiceItemId,
                x.ItemId,
                x.Item?.Name,
                x.ItemUnit?.UnitOfMeasure?.Name,
                x.Quantity,
                x.UnitPrice,
                x.LineTotal)).ToList()));
    }
}