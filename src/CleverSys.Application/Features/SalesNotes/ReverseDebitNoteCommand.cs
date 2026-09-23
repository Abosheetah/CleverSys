using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.SalesNotes;

public sealed record ReverseDebitNoteCommand(Guid DebitNoteId, string? Reason = null) : IRequest<Result<SalesCreditNoteDto>>;

public sealed class ReverseDebitNoteCommandValidator : AbstractValidator<ReverseDebitNoteCommand>
{
    public ReverseDebitNoteCommandValidator()
    {
        RuleFor(x => x.DebitNoteId).NotEmpty();
    }
}

/// <summary>
/// يعكس إشعار مدين بإنشاء إشعار دائن مقابل بنفس القيمة — ترحيل عكسي في اليومية ودفتر الأستاذ.
/// </summary>
public sealed class ReverseDebitNoteCommandHandler(
IRepository<SalesDebitNote> debitNotes,
    IRepository<SalesCreditNote> creditNotes,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser,
    ISalesNotePostingService postingService,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<ReverseDebitNoteCommand, Result<SalesCreditNoteDto>>
{
    public async Task<Result<SalesCreditNoteDto>> Handle(ReverseDebitNoteCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<SalesCreditNoteDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var original = await debitNotes.Query()
            .Include(n => n.SalesInvoice)
            .Include(n => n.Customer)
            .FirstOrDefaultAsync(n => n.Id == request.DebitNoteId, ct);

        if (original is null)
        {
            return Result<SalesCreditNoteDto>.Failure("إشعار المدين غير موجود.");
        }

        if (original.Status != NoteStatus.Posted)
        {
            return Result<SalesCreditNoteDto>.Failure("لا يمكن عكس إشعار غير مرحّل.");
        }

        if (original.SettlementState == NoteSettlementState.Settled)
        {
            return Result<SalesCreditNoteDto>.Failure("الإشعار مُحصَّل نقداً — لا يمكن عكسه مباشرة؛ اعكس معالجة التحصيل أولاً.");
        }

        if (original.SalesInvoiceId is null && currentUser.Role != UserRole.Admin)
        {
            return Result<SalesCreditNoteDto>.Failure("عكس إشعار مدين مستقل مسموح للأدمن فقط.");
        }

        var defaultsResult = await accountDefaults.GetAsync(ct);
        if (!defaultsResult.IsSuccess)
        {
            return Result<SalesCreditNoteDto>.Failure(defaultsResult.Error!);
        }

        var defaults = defaultsResult.Value!;

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        SalesCreditNote counter;
        try
        {
            var number = await numberGenerator.NextAsync(NumberSeries.CreditNote, ct);
            var date = DateTime.Now;
            var reason = $"عكس إشعار المدين رقم {original.Number} — {request.Reason}";

            counter = SalesCreditNote.Create(
                number,
                date,
                original.SalesInvoiceId,
                null,
                original.CustomerId,
                reason,
                original.SubTotal,
                original.TaxRate,
                original.TaxAmount,
                original.Total,
                standaloneAllowed: original.SalesInvoiceId is null);

            counter.Post(currentUser.UserId.Value);

            var posting = await postingService.PostCreditNoteGlAsync(counter, defaults, currentUser.UserId.Value, ct);
            if (!posting.IsSuccess)
            {
                await transaction.RollbackAsync(ct);
                unitOfWork.ClearChanges();
                return Result<SalesCreditNoteDto>.Failure(posting.Error!);
            }

            creditNotes.Add(counter);

            if (original.SalesInvoiceId.HasValue)
            {
                original.SalesInvoice!.RegisterCreditNote(counter.Total);
            }

            original.MarkReversed(counter.Id);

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
            counter.Id,
            counter.Number,
            counter.NoteDate,
            counter.SalesInvoiceId,
            original.SalesInvoice?.Number,
            counter.SalesReturnId,
            null,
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
            counter.Items.Select(x => new SalesCreditNoteLineDto(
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