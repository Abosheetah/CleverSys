using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Reports;

public sealed record TrialBalanceLineDto(
    string AccountCode,
    string AccountName,
    decimal Debit,
    decimal Credit,
    decimal NetBalance);

public sealed record TrialBalanceDto(decimal DebitTotal, decimal CreditTotal, List<TrialBalanceLineDto> Lines);

public sealed record GetTrialBalanceQuery(DateTime? From = null, DateTime? To = null)
    : IRequest<Result<TrialBalanceDto>>;

public sealed class GetTrialBalanceQueryHandler(IRepository<JournalEntry> entries, IRepository<Account> accounts)
    : IRequestHandler<GetTrialBalanceQuery, Result<TrialBalanceDto>>
{
    public async Task<Result<TrialBalanceDto>> Handle(GetTrialBalanceQuery request, CancellationToken ct)
    {
        var query = entries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted);

        if (request.From.HasValue)
        {
            query = query.Where(e => e.PostingDate >= request.From.Value.Date);
        }

        if (request.To.HasValue)
        {
            query = query.Where(e => e.PostingDate < request.To.Value.Date.AddDays(1));
        }

        var lines = await query
            .SelectMany(e => e.Lines.Select(l => new { l.Account!.Code, l.Account.Name, l.Debit, l.Credit }))
            .GroupBy(g => new { g.Code, g.Name })
            .OrderBy(g => g.Key.Code)
            .Select(g => new TrialBalanceLineDto(g.Key.Code, g.Key.Name, g.Sum(x => x.Debit), g.Sum(x => x.Credit), g.Sum(x => x.Debit) - g.Sum(x => x.Credit)))
            .ToListAsync(ct);

        // include every account in the chart of accounts (even without movement in the period)
        var chart = await accounts.Query()
            .AsNoTracking()
            .Where(a => !a.IsDeleted)
            .OrderBy(a => a.Code)
            .Select(a => new { a.Code, a.Name })
            .ToListAsync(ct);

        var byCode = lines.ToDictionary(l => l.AccountCode);

        var merged = new List<TrialBalanceLineDto>();
        foreach (var a in chart)
        {
            if (byCode.TryGetValue(a.Code, out var existing))
            {
                merged.Add(existing);
            }
            else
            {
                merged.Add(new TrialBalanceLineDto(a.Code, a.Name, 0m, 0m, 0m));
            }
        }

        var debitTotal = lines.Sum(l => l.Debit);
        var creditTotal = lines.Sum(l => l.Credit);

        return Result<TrialBalanceDto>.Success(new TrialBalanceDto(debitTotal, creditTotal, merged));
    }
}