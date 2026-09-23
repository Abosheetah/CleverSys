using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

/// <summary>
/// اختبارات دفتر الأستاذ المساعد (AR/AP): تراكم الرصيد الجاري في
/// دفتر حركات العميل، واتساق فاتورة البيع (AR)، وفاتورة الشراء (AP)
/// في الحالات الحدية غير المشمولة في اختبارات الحالة الأساسية.
/// </summary>
public sealed class LedgerReconciliationTests
{
    private const string RefInvoice = "SI-AR-001";
    private const string RefPayment = "CP-AR-001";
    private const string RefCredit = "CN-AR-001";

    [Fact]
    public void CustomerLedger_Create_RecordsFirstMovementWithRunningBalance()
    {
        var customerId = Guid.NewGuid();

        var move = CustomerLedger.Create(customerId, DateTime.Today, RefInvoice, "فاتورة بيع", LedgerEntryType.Invoice, 100m, 0m, 100m);

        Assert.Equal(100m, move.Debit);
        Assert.Equal(0m, move.Credit);
        Assert.Equal(100m, move.RunningBalance);
        Assert.False(move.IsReconciled);
    }

    [Fact]
    public void CustomerLedger_SequentialMovements_AccumulateRunningBalance()
    {
        var customerId = Guid.NewGuid();
        var day = DateTime.Today;

        var invoice = CustomerLedger.Create(customerId, day, RefInvoice, "فاتورة", LedgerEntryType.Invoice, 100m, 0m, 100m);
        var payment = CustomerLedger.Create(customerId, day.AddDays(1), RefPayment, "سند قبض", LedgerEntryType.Payment, 0m, 30m, 70m);
        var credit = CustomerLedger.Create(customerId, day.AddDays(2), RefCredit, "إشعار دائن", LedgerEntryType.CreditNote, 0m, 20m, 50m);

        Assert.Equal(100m, invoice.RunningBalance);
        Assert.Equal(70m, payment.RunningBalance);
        Assert.Equal(50m, credit.RunningBalance);
    }

    [Fact]
    public void CustomerLedger_MarkReconciled_SetsFlag()
    {
        var move = CustomerLedger.Create(Guid.NewGuid(), DateTime.Today, RefInvoice, "تسوية", LedgerEntryType.OpeningBalance, 0m, 0m, 0m);
        move.MarkAsReconciled();

        Assert.True(move.IsReconciled);
    }

    [Fact]
    public void SalesInvoice_RemoveItem_AfterFullPayment_ClampsPaidToNewTotal()
    {
        var itemId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var invoice = SalesInvoice.Create("SI-CLAMP", DateTime.Today, customerId: null, warehouseId: null, PaymentType.Cash);

        invoice.AddItem(itemId, unitId, 1m, 100m, 100m);
        invoice.SetPayment(100m);
        Assert.Equal(100m, invoice.Total);
        Assert.Equal(100m, invoice.PaidAmount);

        invoice.RemoveItem(invoice.Items.Single().Id);

        Assert.Equal(0m, invoice.Total);
        Assert.Equal(0m, invoice.PaidAmount);
    }

    [Fact]
    public void SalesInvoice_CreditNoteExactlySettlingBalance_IsFullyPaid()
    {
        var itemId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var invoice = SalesInvoice.Create("SI-SETTLE", DateTime.Today, customerId: null, warehouseId: null, PaymentType.Cash);

        invoice.AddItem(itemId, unitId, 1m, 100m, 100m);
        invoice.RecordPayment(60m);
        invoice.RegisterCreditNote(40m);

        Assert.Equal(0m, invoice.RemainingAmount);
        Assert.Equal(InvoicePaymentState.Paid, invoice.PaymentState);
    }

    [Fact]
    public void SalesInvoice_RemainingAmount_MatchesBalanceIdentity()
    {
        var itemId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var invoice = SalesInvoice.Create("SI-ID", DateTime.Today, customerId: null, warehouseId: null, PaymentType.Cash);

        invoice.AddItem(itemId, unitId, 1m, 100m, 100m);
        invoice.RecordPayment(40m);
        invoice.RegisterCreditNote(10m);
        invoice.RegisterDebitNote(5m);
        invoice.RegisterReturn(20m);

        Assert.Equal(100m, invoice.Total);
        var expected = invoice.Total + invoice.DebitNoteAmount - invoice.PaidAmount - invoice.ReturnedAmount - invoice.CreditNoteAmount;
        Assert.Equal(expected, invoice.RemainingAmount);
    }

    /// <summary>
    /// GOLDEN — العقد الحالي يسمح بصافي سالب على فاتورة الشراء عند السداد الكامل
    /// ثم المردود (يُصبح المورد مديناً للشركة). قابل للمراجعة كقاعدة عمل
    /// (انظر docs/qa/test-strategy.md §الملاحظات).
    /// </summary>
    [Fact]
    public void PurchaseInvoice_FullPayment_ThenReturn_ProducesNegativeRemaining()
    {
        var itemId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var invoice = PurchaseInvoice.Create("PI-RET", DateTime.Today, supplierId: null, warehouseId: null, PaymentType.Cash);

        invoice.AddItem(itemId, unitId, 2m, 100m);
        Assert.Equal(200m, invoice.Total);

        invoice.SetPayment(200m);
        Assert.Equal(0m, invoice.RemainingAmount);

        invoice.RegisterReturn(50m);
        Assert.Equal(-50m, invoice.RemainingAmount);
    }

    [Fact]
    public void PurchaseInvoice_Return_ExceedingInvoiceTotal_IsRejected()
    {
        var itemId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var invoice = PurchaseInvoice.Create("PI-OVR", DateTime.Today, supplierId: null, warehouseId: null, PaymentType.Cash);

        invoice.AddItem(itemId, unitId, 1m, 100m);
        Assert.Throws<InvalidOperationException>(() => invoice.RegisterReturn(100.01m));
    }
}