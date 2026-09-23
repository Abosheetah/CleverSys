using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// إشعار داخلي محفوظ — يُولَّد تلقائيًا قبل استحقاق أقساط التقسيط ويُدار (قراءة/حذف).
/// </summary>
public class Notification : AuditableEntity
{
    public NotificationKind Kind { get; private set; }
    public Guid? CustomerId { get; private set; }
    public Customer? Customer { get; private set; }
    public Guid? SalesInvoiceId { get; private set; }
    public SalesInvoice? SalesInvoice { get; private set; }
    public Guid? InstallmentPlanId { get; private set; }
    public InstallmentPlan? InstallmentPlan { get; private set; }
    public int? InstallmentSequence { get; private set; }
    public DateTime DueDate { get; private set; }
    public string? Message { get; private set; }
    public bool IsRead { get; private set; }
    public DateTime? ReadAt { get; private set; }

    protected Notification()
    {
    }

    private Notification(
        NotificationKind kind,
        Guid? customerId,
        Guid? salesInvoiceId,
        Guid? installmentPlanId,
        int? installmentSequence,
        DateTime dueDate,
        string message)
    {
        Kind = kind;
        CustomerId = customerId;
        SalesInvoiceId = salesInvoiceId;
        InstallmentPlanId = installmentPlanId;
        InstallmentSequence = installmentSequence;
        DueDate = dueDate;
        Message = message;
    }

    public static Notification Create(
        NotificationKind kind,
        string message,
        DateTime dueDate,
        Guid? customerId = null,
        Guid? salesInvoiceId = null,
        Guid? installmentPlanId = null,
        int? installmentSequence = null)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("نص الإشعار لا يمكن أن يكون فارغاً.", nameof(message));
        }

        return new Notification(kind, customerId, salesInvoiceId, installmentPlanId, installmentSequence, dueDate, message);
    }

    public void MarkRead()
    {
        if (IsRead)
        {
            return;
        }

        IsRead = true;
        ReadAt = DateTime.Now;
        Touch();
    }
}