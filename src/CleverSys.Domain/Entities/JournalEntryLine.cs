using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// سطر قيد محاسبي — طرف مدين أو طرف دائن على حساب محدد، وعلى الأقل صِفر في أحد الأطراف.
/// </summary>
public class JournalEntryLine : Entity
{
    public Guid EntryId { get; private set; }
    public JournalEntry? Entry { get; private set; }
    public Guid AccountId { get; private set; }
    public Account? Account { get; private set; }
    public decimal Debit { get; private set; }
    public decimal Credit { get; private set; }
    public string? Description { get; private set; }

    /// <summary>محور الشريك — العميل المرتبط بهذا السطر (يُحدد على سطر الذمم عادةً).</summary>
    public Guid? CustomerId { get; private set; }
    public Customer? Customer { get; private set; }

    /// <summary>محور الشريك — المورد المرتبط بهذا السطر (يُحدد على سطر الذمم عادةً).</summary>
    public Guid? SupplierId { get; private set; }
    public Supplier? Supplier { get; private set; }

    protected JournalEntryLine()
    {
    }

    private JournalEntryLine(Guid entryId, Guid accountId, decimal debit, decimal credit, string? description, Guid? customerId, Guid? supplierId)
    {
        EntryId = entryId;
        AccountId = accountId;
        Debit = debit;
        Credit = credit;
        Description = description;
        CustomerId = customerId;
        SupplierId = supplierId;
    }

    public static JournalEntryLine Create(Guid entryId, Guid accountId, decimal debit, decimal credit, string? description = null, Guid? customerId = null, Guid? supplierId = null)
    {
        if (debit < 0 || credit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(debit), "قيم القيد لا يمكن أن تكون سالبة.");
        }

        if (debit == 0 && credit == 0)
        {
            throw new InvalidOperationException("يجب تحديد طرف مدين أو طرف دائن على الأقل.");
        }

        if (debit > 0 && credit > 0)
        {
            throw new InvalidOperationException("لا يمكن أن يكون الطرف مديناً ودائناً معاً في نفس السطر.");
        }

        return new JournalEntryLine(entryId, accountId, debit, credit, description, customerId, supplierId);
    }
}