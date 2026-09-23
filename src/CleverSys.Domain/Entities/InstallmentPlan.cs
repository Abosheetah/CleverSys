using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// خطة تقسيط فاتورة بيع — توزع المبلغ (بعد خصم المقدم) على دفعات شهرية/دورية.
/// </summary>
public class InstallmentPlan : AuditableEntity
{
    public Guid SalesInvoiceId { get; private set; }
    public SalesInvoice? SalesInvoice { get; private set; }
    public int InstallmentCount { get; private set; }
    public decimal DownPayment { get; private set; }
    public decimal FinancedAmount { get; private set; }
    public DateTime StartDate { get; private set; }
    public bool IsCompleted { get; private set; }

    public ICollection<Installment> Installments { get; private set; } = [];

    protected InstallmentPlan()
    {
    }

    private InstallmentPlan(Guid salesInvoiceId, int installmentCount, decimal downPayment, decimal financedAmount, DateTime startDate)
    {
        SalesInvoiceId = salesInvoiceId;
        InstallmentCount = installmentCount;
        DownPayment = downPayment;
        FinancedAmount = financedAmount;
        StartDate = startDate;

        GenerateInstallments();
    }

    public static InstallmentPlan Create(
        Guid salesInvoiceId,
        int installmentCount,
        decimal downPayment,
        decimal financedAmount,
        DateTime startDate)
    {
        if (installmentCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(installmentCount), "عدد الأقساط يجب أن يكون واحداً على الأقل.");
        }

        if (downPayment < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(downPayment), "المقدم لا يمكن أن يكون سالباً.");
        }

        return new InstallmentPlan(salesInvoiceId, installmentCount, downPayment, financedAmount, startDate);
    }

    public void RegisterInstallmentPayment(int sequence, decimal amount)
    {
        var installment = Installments.FirstOrDefault(i => i.Sequence == sequence)
            ?? throw new InvalidOperationException("القسط غير موجود.");

        installment.RegisterPayment(amount);
        CheckCompletion();
        Touch();
    }

    private void GenerateInstallments()
    {
        var evenAmount = Math.Round(FinancedAmount / InstallmentCount, 2);
        var remainder = FinancedAmount - (evenAmount * InstallmentCount);

        for (var i = 1; i <= InstallmentCount; i++)
        {
            var amount = i == InstallmentCount ? evenAmount + remainder : evenAmount;
            var dueDate = StartDate.AddMonths(i);

            Installments.Add(Installment.Create(Id, i, dueDate, amount));
        }
    }

    private void CheckCompletion()
    {
        IsCompleted = Installments.All(i => i.IsPaid);
    }
}