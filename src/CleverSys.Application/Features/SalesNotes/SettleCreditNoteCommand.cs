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

public sealed record SettleCreditNoteCommand(Guid CreditNoteId) : IRequest<Result<SalesCreditNoteDto>>;

public sealed class SettleCreditNoteCommandValidator : AbstractValidator<SettleCreditNoteCommand>
{
    public SettleCreditNoteCommandValidator()
    {
        RuleFor(x => x.CreditNoteId).NotEmpty();
    }
}

public sealed class SettleCreditNoteCommandHandler(
    IRepository<SalesCreditNote> notes,
    IRepository<CashierShift> shifts,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    ISalesNotePostingService postingService,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<SettleCreditNoteCommand, Result<SalesCreditNoteDto>>
{
    public async Task<Result<SalesCreditNoteDto>> Handle(SettleCreditNoteCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<SalesCreditNoteDto>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var note = await notes.Query()
            .Include(n => n.SalesInvoice)
            .Include(n => n.SalesReturn)
            .Include(n => n.Customer)
            .FirstOrDefaultAsync(n => n.Id == request.CreditNoteId, ct);

        if (note is null)
        {
            return Result<SalesCreditNoteDto>.Failure("إشعار الدائن غير موجود.");
        }

        if (note.SettlementState == NoteSettlementState.Settled)
        {
            return Result<SalesCreditNoteDto>.Failure("إشعار الدائن مُسدَّد بالفعل — لا يمكن رده نقدياً مجدداً.");
        }

        var defaultResult = await accountDefaults.GetAsync(ct);
        if (!defaultResult.IsSuccess)
        {
            return Result<SalesCreditNoteDto>.Failure(defaultResult.Error!);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
var refund = await postingService.PostCashRefundAsync(
                defaultResult.Value!.CashId,
                note.Total,
                note.Number,
                currentUser.UserId.Value,
                sourceId: note.Id,
                customerId: note.CustomerId,
                ct);

            if (!refund.IsSuccess)
            {
                return Result<SalesCreditNoteDto>.Failure(refund.Error!);
            }

note.MarkSettled(refund.Value, currentUser.UserId.ToString());

            note.AttachToShift(await ShiftLink.OpenShiftIdAsync(shifts, currentUser, ct));
                        await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<SalesCreditNoteDto>.Failure(ex.Message);
        }

        return Result<SalesCreditNoteDto>.Success(new SalesCreditNoteDto(
            note.Id,
            note.Number,
            note.NoteDate,
            note.SalesInvoiceId,
            note.SalesInvoice?.Number,
            note.SalesReturnId,
            note.SalesReturn?.Number,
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
            note.Items.Select(x => new SalesCreditNoteLineDto(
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
