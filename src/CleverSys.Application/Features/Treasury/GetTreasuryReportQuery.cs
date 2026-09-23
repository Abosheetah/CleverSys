using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Treasury;

public sealed record TreasuryMovementRowDto(
    Guid Id,
    DateTime PostingDate,
    string Reference,
    string? Description,
    decimal InAmount,
    decimal OutAmount,
    decimal RunningBalance);

public sealed record TreasuryReportDto(
    Guid AccountId,
    decimal OpeningBalance,
    decimal InTotal,
    decimal OutTotal,
    decimal ClosingBalance,
    IReadOnlyList<TreasuryMovementRowDto> Rows);

public sealed record GetTreasuryReportQuery(
        Guid? AccountId = null,
        DateTime? DateFrom = null,
        DateTime? DateTo = null)
    : IRequest<Result<TreasuryReportDto>>;

public sealed class GetTreasuryReportQueryHandler(
    IRepository<JournalEntry> journalEntries,
    IAccountDefaultsService accountDefaults)
    : IRequestHandler<GetTreasuryReportQuery, Result<TreasuryReportDto>>
{
    public async Task<Result<TreasuryReportDto>> Handle(GetTreasuryReportQuery request, CancellationToken ct)
    {
        Guid accountId;
        if (request.AccountId.HasValue)
        {
            accountId = request.AccountId.Value;
        }
        else
        {
            var defaults = await accountDefaults.GetAsync(ct);
            if (!defaults.IsSuccess)
            {
                return Result<TreasuryReportDto>.Failure(defaults.Error!);
            }

            accountId = defaults.Value.CashId;
        }

        var baseQuery = journalEntries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted)
            .SelectMany(e => e.Lines, (e, l) => new { e, l })
            .Where(x => x.l.AccountId == accountId);

        var allLines = await baseQuery
            .OrderBy(x => x.e.PostingDate)
            .ThenBy(x => x.e.Number)
            .Select(x => new
            {
                x.l.Id,
                x.e.PostingDate,
                Reference = x.e.SourceNumber ?? x.e.Number,
                x.e.Description,
                x.l.Debit,
                x.l.Credit,
                Included = !request.DateFrom.HasValue || x.e.PostingDate >= request.DateFrom.Value,
                WithinTo = !request.DateTo.HasValue || x.e.PostingDate <= request.DateTo.Value
            })
            .ToListAsync(ct);

        var opening = allLines.Where(l => !l.Included).Sum(l => l.Debit - l.Credit);
        var rowsInRange = allLines
            .Where(l => l.Included && l.WithinTo)
            .Select(l => new TreasuryMovementRowDto(
                l.Id,
                l.PostingDate,
                l.Reference,
                l.Description,
                l.Debit,
                l.Credit,
                0))
            .ToList();

        var running = opening;
        for (var i = 0; i < rowsInRange.Count; i++)
        {
            var row = rowsInRange[i];
            running += row.InAmount - row.OutAmount;
            rowsInRange[i] = row with { RunningBalance = running };
        }

        var inTotal = rowsInRange.Sum(r => r.InAmount);
        var outTotal = rowsInRange.Sum(r => r.OutAmount);

        return Result<TreasuryReportDto>.Success(new TreasuryReportDto(
            accountId,
            opening,
            inTotal,
            outTotal,
            opening + inTotal - outTotal,
            rowsInRange));
    }
}
