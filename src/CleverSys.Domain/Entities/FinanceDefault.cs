using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// الحسابات الافتراضية للنظام (Default Accounts) — صف واحد يحدد الحسابات
/// المستخدمة في الترحيل التلقائي للعمليات (بيع، شراء، سداد، مصروف...).
/// على غرار الحسابات الافتراضية للشركة في Odoo / ERPNext.
/// </summary>
public class FinanceDefault : AuditableEntity
{
    public Guid? CashAccountId { get; private set; }
    public Account? CashAccount { get; private set; }
    public Guid? BankAccountId { get; private set; }
    public Account? BankAccount { get; private set; }
    public Guid? ReceivableAccountId { get; private set; }
    public Account? ReceivableAccount { get; private set; }
    public Guid? PayableAccountId { get; private set; }
    public Account? PayableAccount { get; private set; }
    public Guid? RevenueAccountId { get; private set; }
    public Account? RevenueAccount { get; private set; }
    public Guid? CogsAccountId { get; private set; }
    public Account? CogsAccount { get; private set; }
    public Guid? InventoryAccountId { get; private set; }
    public Account? InventoryAccount { get; private set; }
    public Guid? ExpenseAccountId { get; private set; }
    public Account? ExpenseAccount { get; private set; }
    public Guid? WriteOffAccountId { get; private set; }
    public Account? WriteOffAccount { get; private set; }

    /// <summary>حساب ضريبة المبيعات المستحقة (Output Tax / VAT Payable) لإشعارات المدين والدائن.</summary>
    public Guid? OutputTaxAccountId { get; private set; }
    public Account? OutputTaxAccount { get; private set; }

    /// <summary>حساب مردودات ومسموحات المبيعات (Sales Returns &amp; Allowances) لإشعارات الدائن.</summary>
    public Guid? SalesReturnsAccountId { get; private set; }
    public Account? SalesReturnsAccount { get; private set; }

    /// <summary>حساب الأرصدة الافتتاحية (حقوق ملكية) — الطرف الدائن لقيد الرصيد الافتتاحي للمخزون.</summary>
    public Guid? OpeningBalanceAccountId { get; private set; }
    public Account? OpeningBalanceAccount { get; private set; }

    protected FinanceDefault()
    {
    }

    private FinanceDefault(
        Guid? cashAccountId,
        Guid? bankAccountId,
        Guid? receivableAccountId,
        Guid? payableAccountId,
        Guid? revenueAccountId,
        Guid? cogsAccountId,
        Guid? inventoryAccountId,
        Guid? expenseAccountId,
        Guid? writeOffAccountId,
        Guid? outputTaxAccountId,
        Guid? salesReturnsAccountId,
        Guid? openingBalanceAccountId = null)
    {
        CashAccountId = cashAccountId;
        BankAccountId = bankAccountId;
        ReceivableAccountId = receivableAccountId;
        PayableAccountId = payableAccountId;
        RevenueAccountId = revenueAccountId;
        CogsAccountId = cogsAccountId;
        InventoryAccountId = inventoryAccountId;
        ExpenseAccountId = expenseAccountId;
        WriteOffAccountId = writeOffAccountId;
        OutputTaxAccountId = outputTaxAccountId;
        SalesReturnsAccountId = salesReturnsAccountId;
        OpeningBalanceAccountId = openingBalanceAccountId;
    }

    public static FinanceDefault Create(
        Guid? cashAccountId,
        Guid? bankAccountId,
        Guid? receivableAccountId,
        Guid? payableAccountId,
        Guid? revenueAccountId,
        Guid? cogsAccountId,
        Guid? inventoryAccountId,
        Guid? expenseAccountId,
        Guid? writeOffAccountId,
        Guid? outputTaxAccountId = null,
        Guid? salesReturnsAccountId = null,
        Guid? openingBalanceAccountId = null)
        => new(
            cashAccountId,
            bankAccountId,
            receivableAccountId,
            payableAccountId,
            revenueAccountId,
            cogsAccountId,
            inventoryAccountId,
            expenseAccountId,
            writeOffAccountId,
            outputTaxAccountId,
            salesReturnsAccountId,
            openingBalanceAccountId);

    /// <summary>يضبط حساب الأرصدة الافتتاحية على صف الإعدادات الموجود (للترقيات).</summary>
    public void SetOpeningBalanceAccount(Guid? accountId)
    {
        OpeningBalanceAccountId = accountId;
        Touch();
    }

    public FinanceDefault Update(
        Guid? cashAccountId,
        Guid? bankAccountId,
        Guid? receivableAccountId,
        Guid? payableAccountId,
        Guid? revenueAccountId,
        Guid? cogsAccountId,
        Guid? inventoryAccountId,
        Guid? expenseAccountId,
        Guid? writeOffAccountId,
        Guid? outputTaxAccountId,
        Guid? salesReturnsAccountId,
        Guid? openingBalanceAccountId = null)
    {
        CashAccountId = cashAccountId;
        BankAccountId = bankAccountId;
        ReceivableAccountId = receivableAccountId;
        PayableAccountId = payableAccountId;
        RevenueAccountId = revenueAccountId;
        CogsAccountId = cogsAccountId;
        InventoryAccountId = inventoryAccountId;
        ExpenseAccountId = expenseAccountId;
        WriteOffAccountId = writeOffAccountId;
        OutputTaxAccountId = outputTaxAccountId;
        SalesReturnsAccountId = salesReturnsAccountId;
        OpeningBalanceAccountId = openingBalanceAccountId;
        Touch();

        return this;
    }
}
