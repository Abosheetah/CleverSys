using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Accounts;

public sealed record ReverseJournalEntryCommand(
    Guid JournalEntryId,
    string? Reason)
    : IRequest<Result<Guid>>;

public sealed class ReverseJournalEntryCommandHandler(
    IRepository<JournalEntry> entries,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IPostingService postingService)
    : IRequestHandler<ReverseJournalEntryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReverseJournalEntryCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<Guid>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var entry = await entries.Query()
            .Include(e => e.Lines)
            .Where(e => e.Id == request.JournalEntryId)
            .FirstOrDefaultAsync(ct);

        if (entry is null)
        {
            return Result<Guid>.Failure("القيد غير موجود.");
        }

        if (!entry.IsPosted)
        {
            return Result<Guid>.Failure("لا يمكن عكس قيد غير مرحّل.");
        }

        if (entry.IsReversed)
        {
            return Result<Guid>.Failure("القيد معكوس بالفعل.");
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

        try
        {
            var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();

            var reversalLines = entry.Lines
                .Where(l => l.Debit > 0 || l.Credit > 0)
                .Select(l => new PostingLine(
                    l.AccountId,
                    l.Credit,
                    l.Debit,
                    l.Description,
                    l.CustomerId,
                    l.SupplierId))
                .ToList();

            var posting = await postingService.PostAsync(new PostJournalEntryRequest(
                entry.JournalType,
                DateTime.Now,
                $"عكس القيد {entry.Number}" + (reason is null ? string.Empty : $" — {reason}"),
                currentUser.UserId,
                reversalLines,
                PostingSourceType.Reversal,
                entry.Id,
                entry.Number), ct);

            if (!posting.IsSuccess)
            {
                return Result<Guid>.Failure(posting.Error!);
            }

            entry.MarkReversed(posting.Value);
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<Guid>.Success(posting.Value);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<Guid>.Failure(ex.Message);
        }
    }
}