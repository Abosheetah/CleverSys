using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Services.PartnerLedger;

public sealed record PartnerLedgerEntryDto(
    Guid Id,
    DateTime TransactionDate,
    string ReferenceNumber,
    string Description,
    LedgerEntryType EntryType,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance,
    bool IsReconciled);

public sealed record PartnerLedgerDto(
    Guid PartnerId,
    string PartnerName,
    decimal OpeningBalance,
    IReadOnlyList<PartnerLedgerEntryDto> Entries,
    decimal FinalBalance);

/// <summary>
/// دفتر أستاذ الشريك — المصدر الموحد لكشف حساب ورصيد العميل/المورد.
/// يُشتق مباشرة من سطور القيود المرحّلة (محور الشريك) على نموذج Odoo / Dynamics 365:
/// الرصيد = رصيد افتتاحي (من سجل الشريك) + Σ(مدين − دائن) على سطور الشريك.
/// لا يوجد أي شعاع يدوي مضاعف في مسار الحقيقة.
/// </summary>
public interface IPartnerLedgerService
{
    Task<Result<decimal>> GetCustomerBalanceAsync(Guid customerId, CancellationToken ct = default);
    Task<Result<decimal>> GetSupplierBalanceAsync(Guid supplierId, CancellationToken ct = default);

    Task<Result<Dictionary<Guid, decimal>>> GetCustomerBalancesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
    Task<Result<Dictionary<Guid, decimal>>> GetSupplierBalancesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    Task<Result<PartnerLedgerDto>> GetCustomerLedgerAsync(Guid customerId, DateTime fromDate, DateTime toDate, CancellationToken ct = default);
    Task<Result<PartnerLedgerDto>> GetSupplierLedgerAsync(Guid supplierId, DateTime fromDate, DateTime toDate, CancellationToken ct = default);
}

public sealed class PartnerLedgerService(
    IRepository<Customer> customers,
    IRepository<Supplier> suppliers,
    IRepository<JournalEntry> journalEntries)
    : IPartnerLedgerService
{
    public async Task<Result<decimal>> GetCustomerBalanceAsync(Guid customerId, CancellationToken ct)
    {
        var customer = await customers.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == customerId && !c.IsDeleted, ct);
        if (customer is null) return Result<decimal>.Failure("العميل غير موجود.");

        var net = await CustomerNetSameAsync(customerId, ct);
        return Result<decimal>.Success(customer.OpeningBalance + net);
    }

    public async Task<Result<decimal>> GetSupplierBalanceAsync(Guid supplierId, CancellationToken ct)
    {
        var supplier = await suppliers.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == supplierId && !s.IsDeleted, ct);
        if (supplier is null) return Result<decimal>.Failure("المورد غير موجود.");

        var net = await SupplierNetSameAsync(supplierId, ct);
        return Result<decimal>.Success(supplier.OpeningBalance + net);
    }

    public async Task<Result<Dictionary<Guid, decimal>>> GetCustomerBalancesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return Result<Dictionary<Guid, decimal>>.Success([]);

        var openings = await customers.Query()
            .AsNoTracking()
            .Where(c => ids.Contains(c.Id) && !c.IsDeleted)
            .Select(c => new { c.Id, c.OpeningBalance })
            .ToDictionaryAsync(x => x.Id, x => x.OpeningBalance, ct);

        var nets = await CustomerNetsAsync(ids, ct);

        var result = new Dictionary<Guid, decimal>();
        foreach (var id in ids)
        {
            if (openings.TryGetValue(id, out var opening))
            {
                result[id] = opening + nets.GetValueOrDefault(id);
            }
        }

        return Result<Dictionary<Guid, decimal>>.Success(result);
    }

    public async Task<Result<Dictionary<Guid, decimal>>> GetSupplierBalancesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return Result<Dictionary<Guid, decimal>>.Success([]);

        var openings = await suppliers.Query()
            .AsNoTracking()
            .Where(s => ids.Contains(s.Id) && !s.IsDeleted)
            .Select(s => new { s.Id, s.OpeningBalance })
            .ToDictionaryAsync(x => x.Id, x => x.OpeningBalance, ct);

        var nets = await SupplierNetsAsync(ids, ct);

        var result = new Dictionary<Guid, decimal>();
        foreach (var id in ids)
        {
            if (openings.TryGetValue(id, out var opening))
            {
                result[id] = opening + nets.GetValueOrDefault(id);
            }
        }

        return Result<Dictionary<Guid, decimal>>.Success(result);
    }

    public async Task<Result<PartnerLedgerDto>> GetCustomerLedgerAsync(Guid customerId, DateTime fromDate, DateTime toDate, CancellationToken ct)
    {
        var customer = await customers.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == customerId && !c.IsDeleted, ct);
        if (customer is null) return Result<PartnerLedgerDto>.Failure("العميل غير موجود.");

        return Result<PartnerLedgerDto>.Success(
            await BuildLedgerAsync(customer.Id, customer.Name, customer.OpeningBalance, isCustomer: true, fromDate, toDate, ct));
    }

    public async Task<Result<PartnerLedgerDto>> GetSupplierLedgerAsync(Guid supplierId, DateTime fromDate, DateTime toDate, CancellationToken ct)
    {
        var supplier = await suppliers.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == supplierId && !s.IsDeleted, ct);
        if (supplier is null) return Result<PartnerLedgerDto>.Failure("المورد غير موجود.");

        return Result<PartnerLedgerDto>.Success(
            await BuildLedgerAsync(supplier.Id, supplier.Name, supplier.OpeningBalance, isCustomer: false, fromDate, toDate, ct));
    }

    private async Task<decimal> CustomerNetSameAsync(Guid customerId, CancellationToken ct)
    {
        return await journalEntries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted)
            .SelectMany(e => e.Lines, (e, l) => new LineNet { CustomerId = l.CustomerId, SupplierId = l.SupplierId, Debit = l.Debit, Credit = l.Credit })
            .Where(l => l.CustomerId == customerId)
            .SumAsync(l => (decimal?)(l.Debit - l.Credit), ct) ?? 0m;
    }

    private async Task<decimal> SupplierNetSameAsync(Guid supplierId, CancellationToken ct)
    {
        return await journalEntries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted)
            .SelectMany(e => e.Lines, (e, l) => new LineNet { CustomerId = l.CustomerId, SupplierId = l.SupplierId, Debit = l.Debit, Credit = l.Credit })
            .Where(l => l.SupplierId == supplierId)
            .SumAsync(l => (decimal?)(l.Debit - l.Credit), ct) ?? 0m;
    }

    private async Task<Dictionary<Guid, decimal>> CustomerNetsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        return await journalEntries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted)
            .SelectMany(e => e.Lines, (e, l) => new LineNet { CustomerId = l.CustomerId, SupplierId = l.SupplierId, Debit = l.Debit, Credit = l.Credit })
            .Where(l => l.CustomerId != null && ids.Contains(l.CustomerId.Value))
            .GroupBy(l => l.CustomerId!.Value)
            .Select(g => new { PartnerId = g.Key, Total = g.Sum(l => l.Debit - l.Credit) })
            .ToDictionaryAsync(x => x.PartnerId, x => x.Total, ct);
    }

    private async Task<Dictionary<Guid, decimal>> SupplierNetsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        return await journalEntries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted)
            .SelectMany(e => e.Lines, (e, l) => new LineNet { CustomerId = l.CustomerId, SupplierId = l.SupplierId, Debit = l.Debit, Credit = l.Credit })
            .Where(l => l.SupplierId != null && ids.Contains(l.SupplierId.Value))
            .GroupBy(l => l.SupplierId!.Value)
            .Select(g => new { PartnerId = g.Key, Total = g.Sum(l => l.Debit - l.Credit) })
            .ToDictionaryAsync(x => x.PartnerId, x => x.Total, ct);
    }

    private async Task<PartnerLedgerDto> BuildLedgerAsync(
        Guid partnerId,
        string partnerName,
        decimal partyOpening,
        bool isCustomer,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken ct)
    {
        var entries = await journalEntries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted)
            .Select(e => new
            {
                e.Id,
                e.PostingDate,
                e.CreatedAt,
                e.SourceType,
                e.SourceNumber,
                e.Number,
                e.Description,
                Lines = e.Lines.Select(l => isCustomer
                    ? new LineProjection
                    {
                        LineId = l.Id,
                        CustomerId = l.CustomerId,
                        SupplierId = null,
                        Debit = l.Debit,
                        Credit = l.Credit,
                        Description = l.Description,
                    }
                    : new LineProjection
                    {
                        LineId = l.Id,
                        CustomerId = null,
                        SupplierId = l.SupplierId,
                        Debit = l.Debit,
                        Credit = l.Credit,
                        Description = l.Description,
                    }),
            })
            .ToListAsync(ct);

        Func<LineProjection, bool> match = isCustomer
            ? l => l.CustomerId == partnerId
            : l => l.SupplierId == partnerId;

        var rows = entries
            .Where(e => e.Lines.Any(match))
            .SelectMany(e => e.Lines.Where(match), (e, l) => new LedgerRow
            {
                Id = l.LineId,
                TransactionDate = e.PostingDate,
                CreatedAt = e.CreatedAt,
                ReferenceNumber = e.SourceNumber ?? e.Number,
                Description = e.Description ?? l.Description ?? string.Empty,
                EntryType = MapEntryType(e.SourceType),
                Debit = l.Debit,
                Credit = l.Credit,
            })
            .OrderBy(r => r.TransactionDate)
            .ThenBy(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .ToList();

        var opening = partyOpening + rows.Where(r => r.TransactionDate < fromDate).Sum(r => r.Debit - r.Credit);
        var periodRows = rows.Where(r => r.TransactionDate >= fromDate && r.TransactionDate <= toDate).ToList();

        var running = opening;
        var periodDtos = periodRows.Select(r =>
        {
            running += r.Debit - r.Credit;
            return new PartnerLedgerEntryDto(r.Id, r.TransactionDate, r.ReferenceNumber, r.Description, r.EntryType, r.Debit, r.Credit, running, false);
        }).ToList();

        var finalBalance = opening + periodRows.Sum(r => r.Debit - r.Credit);
        return new PartnerLedgerDto(partnerId, partnerName, opening, periodDtos, finalBalance);
    }

    private static LedgerEntryType MapEntryType(PostingSourceType? sourceType) => sourceType switch
    {
        PostingSourceType.SalesInvoice or PostingSourceType.PurchaseInvoice => LedgerEntryType.Invoice,
        PostingSourceType.CustomerPayment or PostingSourceType.SupplierPayment
            or PostingSourceType.SalesDebitNoteSettlement or PostingSourceType.SalesCreditNoteSettlement => LedgerEntryType.Payment,
        PostingSourceType.SalesReturn or PostingSourceType.PurchaseReturn => LedgerEntryType.Return,
        PostingSourceType.SalesDebitNote => LedgerEntryType.DebitNote,
        PostingSourceType.SalesCreditNote => LedgerEntryType.CreditNote,
        PostingSourceType.OpeningBalance => LedgerEntryType.OpeningBalance,
        _ => LedgerEntryType.Invoice,
    };

    private sealed record LedgerRow
    {
        public Guid Id { get; init; }
        public DateTime TransactionDate { get; init; }
        public DateTime CreatedAt { get; init; }
        public string ReferenceNumber { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public LedgerEntryType EntryType { get; init; }
        public decimal Debit { get; init; }
        public decimal Credit { get; init; }
    }

    private sealed class LineProjection
    {
        public Guid LineId { get; init; }
        public Guid? CustomerId { get; init; }
        public Guid? SupplierId { get; init; }
        public decimal Debit { get; init; }
        public decimal Credit { get; init; }
        public string? Description { get; init; }
    }

    private sealed class LineNet
    {
        public Guid? CustomerId { get; init; }
        public Guid? SupplierId { get; init; }
        public decimal Debit { get; init; }
        public decimal Credit { get; init; }
    }
}