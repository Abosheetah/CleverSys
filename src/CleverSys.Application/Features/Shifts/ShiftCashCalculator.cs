using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Shifts;

/// <summary>
/// نقدية الوردية: الأرقام اللي الموظف بيسلّم عليها في نهاية الوردية.
/// </summary>
public sealed record ShiftCashSummary(
    decimal OpeningBalance,
    decimal CashSales,
    decimal CashReturns,
    decimal CashReceipts,
    decimal CashExpenses,
    decimal InTotal,
    decimal OutTotal,
    decimal ExpectedCash);

/// <summary>
/// المصدر الوحيد لحساب نقدية الوردية في النظام كله.
/// المتوقع = الوديعة الافتتاحية + مبيعات نقدية − مرتجعات نقدية + تحصيلات نقدية − مصروفات،
/// وكله مربوط بحركة الوردية نفسها (CashierShiftId) مش برصيد حساب الخزنة الكلي.
/// لوحة الشاشة والإقفال ومستند التسليم والتقارير كلهم بياخدوا الرقم من هنا —
/// ممنوع أي حساب تاني في مكان مختلف، عشان الرقم ما يختلفش بين شاشة وشاشة.
/// </summary>
public sealed class ShiftCashCalculator(
    IRepository<SalesInvoice> salesInvoices,
    IRepository<SalesReturn> salesReturns,
    IRepository<CustomerPayment> customerPayments,
    IRepository<Expense> expenses,
    IRepository<PurchaseInvoice> purchaseInvoices,
    IRepository<PurchaseReturn> purchaseReturns,
    IRepository<SupplierPayment> supplierPayments,
    IRepository<SalesCreditNote> creditNotes,
    IRepository<SalesDebitNote> debitNotes)
{
    public async Task<ShiftCashSummary> CalculateAsync(CashierShift shift, CancellationToken ct = default)
    {
        var shiftId = shift.Id;

        var cashSales = await salesInvoices.Query()
            .AsNoTracking()
            .Where(i => !i.IsDeleted
                        && i.CashierShiftId == shiftId
                        && i.Status == InvoiceStatus.Posted
                        && i.PaymentType != PaymentType.Credit)
            .SumAsync(i => (decimal?)i.PaidAmount, ct) ?? 0m;

        var cashReturns = await salesReturns.Query()
            .AsNoTracking()
            .Where(r => !r.IsDeleted
                        && r.SalesInvoice != null
                        && r.SalesInvoice!.CashierShiftId == shiftId
                        && r.SalesInvoice!.Status == InvoiceStatus.Posted
                        && r.SalesInvoice!.PaymentType != PaymentType.Credit)
            .SumAsync(r => (decimal?)r.Total, ct) ?? 0m;

        var cashReceipts = await customerPayments.Query()
            .AsNoTracking()
            .Where(p => !p.IsDeleted
                        && p.CashierShiftId == shiftId
                        && p.PaymentMethod == PaymentMethod.Cash)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

        var cashExpenses = await expenses.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.CashierShiftId == shiftId)
            .SumAsync(e => (decimal?)e.Amount, ct) ?? 0m;

        // حركات كاش تانية بتحصل في الدرج وبرضه لازم تتحسب على الوردية:
        // شراء نقدي (صادر)، مرتجع شراء باسترداد نقدي (وارد)، سداد مورد نقدي (صادر)،
        // وتسوية إشعار دائن (صادر — بنرد للعميل) وإشعار مدين (وارد — بنحصّل من العميل).
        var cashPurchases = await purchaseInvoices.Query()
            .AsNoTracking()
            .Where(i => i.CashierShiftId == shiftId && i.PaymentType != PaymentType.Credit)
            .SumAsync(i => (decimal?)i.PaidAmount, ct) ?? 0m;

        var cashPurchaseReturns = await purchaseReturns.Query()
            .AsNoTracking()
            .Where(r => r.CashierShiftId == shiftId && r.PaymentType != PaymentType.Credit)
            .SumAsync(r => (decimal?)r.Total, ct) ?? 0m;

        var cashSupplierPayments = await supplierPayments.Query()
            .AsNoTracking()
            .Where(p => p.CashierShiftId == shiftId && p.PaymentMethod == PaymentMethod.Cash)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

        var creditNoteRefunds = await creditNotes.Query()
            .AsNoTracking()
            .Where(n => n.CashierShiftId == shiftId)
            .SumAsync(n => (decimal?)n.Total, ct) ?? 0m;

        var debitNoteCollections = await debitNotes.Query()
            .AsNoTracking()
            .Where(n => n.CashierShiftId == shiftId)
            .SumAsync(n => (decimal?)n.Total, ct) ?? 0m;

        var inTotal = cashSales + cashReceipts + cashPurchaseReturns + debitNoteCollections;
        var outTotal = cashReturns + cashExpenses + cashPurchases + cashSupplierPayments + creditNoteRefunds;

        return new ShiftCashSummary(
            shift.OpeningBalance,
            cashSales,
            cashReturns,
            cashReceipts,
            cashExpenses,
            inTotal,
            outTotal,
            shift.OpeningBalance + inTotal - outTotal);
    }
}
