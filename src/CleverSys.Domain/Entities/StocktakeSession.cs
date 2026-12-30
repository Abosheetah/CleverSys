using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// جلسة جرد: العامل بيعدّ بالباركود من غير ما يشوف رصيد النظام (جرد أعمى)،
/// وبعد ما يسلّم الجلسة المالك بيراجع الفروق ويعتمدها بسبب مكتوب.
/// </summary>
public class StocktakeSession : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public Guid WarehouseId { get; private set; }
    public Warehouse? Warehouse { get; private set; }
    public StocktakeStatus Status { get; private set; } = StocktakeStatus.Counting;
    public DateTime StartedAt { get; private set; }
    public DateTime? SubmittedAt { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public Guid? ApprovedByUserId { get; private set; }
    public string? ApprovalReason { get; private set; }
    public string? Notes { get; private set; }

    public ICollection<StocktakeLine> Lines { get; private set; } = [];

    protected StocktakeSession()
    {
    }

    private StocktakeSession(string number, Guid warehouseId, string? notes)
    {
        Number = number;
        WarehouseId = warehouseId;
        Notes = notes;
        StartedAt = DateTime.Now;
        Status = StocktakeStatus.Counting;
    }

    public static StocktakeSession Create(string number, Guid warehouseId, string? notes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        if (warehouseId == Guid.Empty)
        {
            throw new ArgumentException("مخزن الجرد مطلوب.", nameof(warehouseId));
        }

        return new StocktakeSession(number.Trim(), warehouseId, notes?.Trim());
    }

    /// <summary>
    /// تسجيل عدّ صنف: أول مرة بيسجل رصيد النظام وقت العد (لحساب الفرق بعدين)،
    /// والمرة التانية بتحدّث الكمية المعدودة بس — من غير ما رصيد النظام يتغير.
    /// </summary>
    public StocktakeLine RecordCount(Guid itemId, decimal systemQuantity, decimal countedQuantity)
    {
        EnsureCounting();

        if (countedQuantity < 0 || decimal.Round(countedQuantity, 4) != countedQuantity)
        {
            throw new ArgumentOutOfRangeException(nameof(countedQuantity), "الكمية المعدودة لازم تكون صفر أو أكبر وبأربعة منازل عشرية كحد أقصى.");
        }

        var line = Lines.FirstOrDefault(l => l.ItemId == itemId);
        if (line is null)
        {
            line = StocktakeLine.Create(Id, itemId, systemQuantity, countedQuantity);
            Lines.Add(line);
        }
        else
        {
            line.Recount(countedQuantity);
        }

        Touch();
        return line;
    }

    /// <summary>تسليم الجلسة للمالك — العد خلص والمراجعة تبدأ.</summary>
    public void Submit()
    {
        EnsureCounting();
        if (Lines.Count == 0)
        {
            throw new InvalidOperationException("جلسة الجرد من غير أي صنف — عدّ صنف واحد على الأقل قبل التسليم.");
        }

        Status = StocktakeStatus.PendingApproval;
        SubmittedAt = DateTime.Now;
        Touch();
    }

    /// <summary>
    /// اعتماد المالك: لو فيه فرق في أي بند، السبب إلزامي — الفرق في المخزون
    /// مايتقفلش بالسكوت، لازم يبقى مكتوب ليه حصل إيه.
    /// </summary>
    public void Approve(Guid approvedByUserId, string? reason)
    {
        if (Status != StocktakeStatus.PendingApproval)
        {
            throw new InvalidOperationException("الجلسة مش مستنية اعتماد — سلّمها الأول.");
        }

        if (approvedByUserId == Guid.Empty)
        {
            throw new ArgumentException("معرف المالك اللي بيعتمد مطلوب.", nameof(approvedByUserId));
        }

        var trimmed = reason?.Trim();
        if (HasVariance && string.IsNullOrWhiteSpace(trimmed))
        {
            throw new InvalidOperationException("في فرق بين العد ورصيد النظام — سبب الاعتماد إلزامي.");
        }

        ApprovedByUserId = approvedByUserId;
        ApprovalReason = string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
        ApprovedAt = DateTime.Now;
        Status = StocktakeStatus.Approved;
        Touch();
    }

    public void Cancel()
    {
        if (Status == StocktakeStatus.Approved)
        {
            throw new InvalidOperationException("جلسة جرد معتمدة لا يمكن إلغاؤها.");
        }

        Status = StocktakeStatus.Cancelled;
        Touch();
    }

    /// <summary>فيه أي فرق بين العد ورصيد النظام؟</summary>
    public bool HasVariance => Lines.Any(l => l.Variance != 0m);

    private void EnsureCounting()
    {
        if (Status != StocktakeStatus.Counting)
        {
            throw new InvalidOperationException("الجلسة اتسلّمت — مفيش عدّ جديد عليها.");
        }
    }
}
