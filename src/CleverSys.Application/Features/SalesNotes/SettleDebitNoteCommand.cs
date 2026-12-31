using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Shifts;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.SalesNotes;

public sealed record SettleDebitNoteCommand(Guid DebitNoteId) : IRequest<Result<SalesDebitNoteDto>>;

public sealed class SettleDebitNoteCommandValidator : AbstractValidator<SettleDebitNoteCommand>
{
    public SettleDebitNoteCommandValidator()
    {
        RuleFor(x => x.DebitNoteId).NotEmpty();
    }
}

public sealed class SettleDebitNoteCommandHandler(
    IRepository<SalesDebitNote> notes,
    IRepository<CashierShift> shifts,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    ISalesNotePostingService postingService,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<SettleDebitNoteCommand, Result<SalesDebitNoteDto>>
{
    public async Task<Result<SalesDebitNoteDto>> Handle(SettleDebitNoteCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<SalesDebitNoteDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var note = await notes.Query()
            .Include(n => n.SalesInvoice)
            .Include(n => n.Customer)
            .FirstOrDefaultAsync(n => n.Id == request.DebitNoteId, ct);

        if (note is null)
        {
            return Result<SalesDebitNoteDto>.Failure("إشعار المدين غير موجود.");
        }

        if (note.SalesInvoiceId.HasValue)
        {
            return Result<SalesDebitNoteDto>.Failure("إشعار المدين المرتبط بفاتورة يُحصَّل ضمن سندات القبض المرتبطة بالفاتورة — لا يتطلب تسوية منفصلة.");
        }

        if (note.SettlementState == NoteSettlementState.Settled)
        {
            return Result<SalesDebitNoteDto>.Failure("إشعار المدين مُحصَّل بالفعل — لا يمكن تحصيله نقدياً مجدداً.");
        }

        var defaultResult = await accountDefaults.GetAsync(ct);
        if (!defaultResult.IsSuccess)
        {
            return Result<SalesDebitNoteDto>.Failure(defaultResult.Error!);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
var collection = await postingService.PostCashCollectionAsync(
                defaultResult.Value!.CashId,
                note.Total,
                note.Number,
                currentUser.UserId.Value,
                sourceId: note.Id,
                customerId: note.CustomerId,
                ct);

            if (!collection.IsSuccess)
            {
                return Result<SalesDebitNoteDto>.Failure(collection.Error!);
            }

note.MarkSettled(collection.Value, currentUser.UserId.ToString());

            note.AttachToShift(await ShiftLink.OpenShiftIdAsync(shifts, currentUser, ct));
                        await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<SalesDebitNoteDto>.Failure(ex.Message);
        }

        return Result<SalesDebitNoteDto>.Success(new SalesDebitNoteDto(
            note.Id,
            note.Number,
            note.NoteDate,
            note.SalesInvoiceId,
            note.SalesInvoice?.Number,
            note.CustomerId,
            note.Customer?.Name,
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
                x.Item?.Name,
                x.ItemUnit?.UnitOfMeasure?.Name,
                x.Quantity,
                x.UnitPrice,
                x.LineTotal)).ToList()));
    }
}
