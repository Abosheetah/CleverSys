using CleverSys.Application.Abstractions;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Mobile;

/// <summary>صف في شاشة «المديونيات» — عميل ورصيده الحالي من دفتر الحسابات.</summary>
public sealed record CustomerDebtDto(
    Guid CustomerId,
    string Code,
    string Name,
    string? Mobile,
    decimal Balance,
    decimal CreditLimit,
    bool OverCreditLimit,
    DateTime? LastInvoiceDate,
    DateTime? LastMovementDate);

public sealed record GetCustomerDebtsQuery(int Limit = 100, decimal MinBalance = 0.01m)
    : IRequest<Result<List<CustomerDebtDto>>>;

public sealed class GetCustomerDebtsQueryHandler(
    IRepository<Customer> customers,
    IRepository<SalesInvoice> salesInvoices,
    IRepository<SalesReturn> salesReturns,
    IRepository<CustomerPayment> customerPayments,
    IPartnerLedgerService partnerLedger)
    : IRequestHandler<GetCustomerDebtsQuery, Result<List<CustomerDebtDto>>>
{
    public async Task<Result<List<CustomerDebtDto>>> Handle(GetCustomerDebtsQuery request, CancellationToken ct)
    {
        var limit = request.Limit <= 0 ? 100 : Math.Min(request.Limit, 500);

        var list = await customers.Query()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.IsActive)
            .ToListAsync(ct);

        var ids = list.Select(c => c.Id).ToList();

        // الرصيد من دفتر الحسابات (نفس مصدر البرنامج) مش من عمود مخزّن.
        var balances = await partnerLedger.GetCustomerBalancesAsync(ids, ct);
        var balanceMap = balances.IsSuccess && balances.Value is not null
            ? balances.Value
            : new Dictionary<Guid, decimal>();

        var lastInvoiceDates = await salesInvoices.Query()
            .AsNoTracking()
            .Where(i => i.CustomerId.HasValue
                && i.Status == InvoiceStatus.Posted
                && !i.IsDeleted)
            .GroupBy(i => i.CustomerId!.Value)
            .Select(g => new { CustomerId = g.Key, Last = g.Max(x => x.InvoiceDate) })
            .ToListAsync(ct);

        var lastInvoiceMap = lastInvoiceDates.ToDictionary(x => x.CustomerId, x => (DateTime?)x.Last);

        // آخر حركة = أحدث (بيع / مردود / سند قبض) — عشان العميل يبان آخر تعامل معاه إمتى
        var lastReturnDates = await salesReturns.Query()
            .AsNoTracking()
            .Where(r => r.CustomerId.HasValue && !r.IsDeleted)
            .GroupBy(r => r.CustomerId!.Value)
            .Select(g => new { CustomerId = g.Key, Last = g.Max(x => x.ReturnDate) })
            .ToListAsync(ct);

        var lastReturnMap = lastReturnDates.ToDictionary(x => x.CustomerId, x => (DateTime?)x.Last);

        var lastPaymentDates = await customerPayments.Query()
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .GroupBy(p => p.CustomerId)
            .Select(g => new { CustomerId = g.Key, Last = g.Max(x => x.PaymentDate) })
            .ToListAsync(ct);

        var lastPaymentMap = lastPaymentDates.ToDictionary(x => x.CustomerId, x => (DateTime?)x.Last);

        var rows = list
            .Select(c => new CustomerDebtDto(
                c.Id,
                c.Code,
                c.Name,
                c.Contact.Mobile,
                balanceMap.GetValueOrDefault(c.Id),
                c.CreditLimit,
                c.CreditLimit > 0m && balanceMap.GetValueOrDefault(c.Id) > c.CreditLimit,
                lastInvoiceMap.GetValueOrDefault(c.Id),
                Latest(
                    lastInvoiceMap.GetValueOrDefault(c.Id),
                    lastReturnMap.GetValueOrDefault(c.Id),
                    lastPaymentMap.GetValueOrDefault(c.Id))))
            .Where(x => x.Balance >= request.MinBalance)
            .OrderByDescending(x => x.Balance)
            .Take(limit)
            .ToList();

        return Result<List<CustomerDebtDto>>.Success(rows);
    }

    private static DateTime? Latest(params DateTime?[] dates)
    {
        DateTime? latest = null;
        foreach (var date in dates)
        {
            if (date is { } value && (latest is null || value > latest))
            {
                latest = value;
            }
        }

        return latest;
    }
}
