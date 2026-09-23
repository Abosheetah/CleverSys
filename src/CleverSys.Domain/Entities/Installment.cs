using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// قسط من خطة تقسيط فاتورة بيع.
/// </summary>
public class Installment : Entity
{
    public Guid PlanId { get; private set; }
    public InstallmentPlan? Plan { get; private set; }
    public int Sequence { get; private set; }
    public DateTime DueDate { get; private set; }
    public decimal Amount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public DateTime? PaidAt { get; private set; }

    public bool IsPaid => PaidAmount >= Amount;

    protected Installment()
    {
    }

    private Installment(Guid planId, int sequence, DateTime dueDate, decimal amount)
    {
        PlanId = planId;
        Sequence = sequence;
        DueDate = dueDate;
        Amount = amount;
    }

    public static Installment Create(Guid planId, int sequence, DateTime dueDate, decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "قيمة القسط يجب أن تكون أكبر من صفر.");
        }

        return new Installment(planId, sequence, dueDate, amount);
    }

    public void RegisterPayment(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "الدفعة يجب أن تكون أكبر من صفر.");
        }

        if (IsPaid)
        {
            throw new InvalidOperationException("القسط مسدَّد بالكامل بالفعل.");
        }

        PaidAmount = Math.Min(Amount, PaidAmount + amount);

        if (IsPaid)
        {
            PaidAt = DateTime.Now;
        }
    }
}