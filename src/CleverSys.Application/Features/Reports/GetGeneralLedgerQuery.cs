using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Reports;

public sealed record GeneralLedgerLineDto(
    Guid AccountId,
    DateTime PostingDate,
    string Number,
    string? Description,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance,
    JournalType JournalType,
    PostingSourceType? SourceType,
    string? SourceNumber);

public sealed record GeneralLedgerDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    decimal OpeningBalance,
    List<GeneralLedgerLineDto> Lines,
    decimal ClosingBalance);

public sealed record GetGeneralLedgerQuery(
    Guid AccountId,
    DateTime? From = null,
    DateTime? To = null)
    : IRequest<Result<GeneralLedgerDto>>;

public sealed class GetGeneralLedgerQueryHandler(
    IRepository<Account> accounts,
    IRepository<JournalEntry> entries)
    : IRequestHandler<GetGeneralLedgerQuery, Result<GeneralLedgerDto>>
{
    public async Task<Result<GeneralLedgerDto>> Handle(GetGeneralLedgerQuery request, CancellationToken ct)
    {
        var account = await accounts.Query()
            .AsNoTracking()
            .Where(a => a.Id == request.AccountId && !a.IsDeleted)
            .Select(a => new { a.Id, a.Code, a.Name })
            .FirstOrDefaultAsync(ct);

        if (account is null)
        {
            return Result<GeneralLedgerDto>.Failure("الحساب غير موجود.");
        }

        var posted = await entries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted && e.Lines.Any(l => l.AccountId == request.AccountId))
            .SelectMany(e => e.Lines
                .Where(l => l.AccountId == request.AccountId)
                .Select(l => new { e.PostingDate, e.Number, e.Description, l.Debit, l.Credit, e.JournalType, e.SourceType, e.SourceNumber }))
            .OrderBy(x => x.PostingDate)
            .ThenBy(x => x.Number)
            .ToListAsync(ct);

        var from = request.From?.Date;
        var toExclusive = request.To?.Date.AddDays(1);

        var inPeriod = posted
            .Where(x => (!from.HasValue || x.PostingDate >= from.Value)
                       && (!toExclusive.HasValue || x.PostingDate < toExclusive.Value))
            .ToList();

        var opening = posted
            .Where(x => from.HasValue && x.PostingDate < from.Value)
            .Sum(x => x.Debit - x.Credit);

        var running = opening;
        var lines = inPeriod.Select(x =>
        {
            running += x.Debit - x.Credit;
            return new GeneralLedgerLineDto(
                request.AccountId,
                x.PostingDate,
                x.Number,
                x.Description,
                x.Debit,
                x.Credit,
                running,
                x.JournalType,
                x.SourceType,
                x.SourceNumber);
        }).ToList();

        var closing = opening + inPeriod.Sum(x => x.Debit - x.Credit);

        return Result<GeneralLedgerDto>.Success(new GeneralLedgerDto(
            account.Id,
            account.Code,
            account.Name,
            opening,
            lines,
            closing));
    }
}