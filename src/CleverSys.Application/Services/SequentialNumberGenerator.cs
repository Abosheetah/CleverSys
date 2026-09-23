using System.Globalization;
using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Services;

/// <summary>
/// توليد رقم تسلسلي لكل سلسلة: يقرأ أقصى رقم موجود في الجدول ويزيد واحداً.
/// الصيغة: S-00001 للبيع، P-00001 للمشتريات، JE-00001 للقيود.
/// </summary>
public sealed class SequentialNumberGenerator : INumberGenerator
{
    private readonly IRepository<SalesInvoice> _sales;
    private readonly IRepository<PurchaseInvoice> _purchases;
    private readonly IRepository<JournalEntry> _journal;
    private readonly IRepository<SalesReturn> _returns;
    private readonly IRepository<CustomerPayment> _customerPayments;
    private readonly IRepository<SupplierPayment> _supplierPayments;
    private readonly IRepository<PurchaseReturn> _purchaseReturns;
    private readonly IRepository<InventoryAdjustment> _adjustments;
    private readonly IRepository<SalesDebitNote> _debitNotes;
    private readonly IRepository<SalesCreditNote> _creditNotes;

    public SequentialNumberGenerator(
        IRepository<SalesInvoice> sales,
        IRepository<PurchaseInvoice> purchases,
        IRepository<JournalEntry> journal,
        IRepository<SalesReturn> returns,
        IRepository<CustomerPayment> customerPayments,
        IRepository<SupplierPayment> supplierPayments,
        IRepository<PurchaseReturn> purchaseReturns,
        IRepository<InventoryAdjustment> adjustments,
        IRepository<SalesDebitNote> debitNotes,
        IRepository<SalesCreditNote> creditNotes)
    {
        _sales = sales;
        _purchases = purchases;
        _journal = journal;
        _returns = returns;
        _customerPayments = customerPayments;
        _supplierPayments = supplierPayments;
        _purchaseReturns = purchaseReturns;
        _adjustments = adjustments;
        _debitNotes = debitNotes;
        _creditNotes = creditNotes;
    }

    public async Task<string> NextAsync(NumberSeries series, CancellationToken ct = default)
    {
        var (prefix, numbers) = series switch
        {
            NumberSeries.SalesInvoice => ("S", await _sales.Query().Select(x => x.Number).ToListAsync(ct)),
            NumberSeries.PurchaseInvoice => ("P", await _purchases.Query().Select(x => x.Number).ToListAsync(ct)),
            NumberSeries.JournalEntry => ("JE", await _journal.Query().Select(x => x.Number).ToListAsync(ct)),
            NumberSeries.SalesReturn => ("SR", await _returns.Query().Select(x => x.Number).ToListAsync(ct)),
            NumberSeries.CustomerPayment => ("CP", await _customerPayments.Query().Select(x => x.Number).ToListAsync(ct)),
            NumberSeries.SupplierPayment => ("SP", await _supplierPayments.Query().Select(x => x.Number).ToListAsync(ct)),
            NumberSeries.PurchaseReturn => ("PR", await _purchaseReturns.Query().Select(x => x.Number).ToListAsync(ct)),
            NumberSeries.InventoryAdjustment => ("ADJ", await _adjustments.Query().Select(x => x.Number).ToListAsync(ct)),
            NumberSeries.DebitNote => ("DN", await _debitNotes.Query().Select(x => x.Number).ToListAsync(ct)),
            NumberSeries.CreditNote => ("CN", await _creditNotes.Query().Select(x => x.Number).ToListAsync(ct)),
            _ => throw new NotSupportedException($"السلسلة {series} غير مدعومة."),
        };

        var max = numbers
            .Select(ParseSuffix)
            .DefaultIfEmpty(0)
            .Max();

        return $"{prefix}-{(max + 1).ToString("00000", CultureInfo.InvariantCulture)}";
    }

    private static long ParseSuffix(string value)
    {
        var dashIndex = value.LastIndexOf('-');
        if (dashIndex < 0 || dashIndex == value.Length - 1)
        {
            return 0;
        }

        return long.TryParse(value[(dashIndex + 1)..], out var suffix) ? suffix : 0;
    }
}