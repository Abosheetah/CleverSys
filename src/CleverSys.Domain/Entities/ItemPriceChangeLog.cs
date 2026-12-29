using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// سجل تغيير سعر البيع: كل تعديل سعر بيسجل السعر القديم والجديد ومين عمله وامتى وليه.
/// السعر من الموبايل مفتوح بلا سقف (قرار الخطة)، والسجل ده اللي بيمسك الأثر.
/// </summary>
public class ItemPriceChangeLog : AuditableEntity
{
    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }
    public decimal OldPrice { get; private set; }
    public decimal NewPrice { get; private set; }
    public string? ChangedByUsername { get; private set; }
    public Guid? ChangedByUserId { get; private set; }
    public DateTime ChangedAt { get; private set; }
    public string? Reason { get; private set; }

    protected ItemPriceChangeLog()
    {
    }

    private ItemPriceChangeLog(
        Guid itemId,
        decimal oldPrice,
        decimal newPrice,
        string? changedByUsername,
        Guid? changedByUserId,
        DateTime changedAt,
        string? reason)
    {
        ItemId = itemId;
        OldPrice = oldPrice;
        NewPrice = newPrice;
        ChangedByUsername = changedByUsername;
        ChangedByUserId = changedByUserId;
        ChangedAt = changedAt;
        Reason = reason;
    }

    public static ItemPriceChangeLog Create(
        Guid itemId,
        decimal oldPrice,
        decimal newPrice,
        string? changedByUsername,
        Guid? changedByUserId,
        DateTime changedAt,
        string? reason = null)
    {
        if (itemId == Guid.Empty)
        {
            throw new ArgumentException("الصنف مطلوب في سجل تغيير السعر.", nameof(itemId));
        }

        if (newPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newPrice), "السعر لا يمكن أن يكون سالباً.");
        }

        return new ItemPriceChangeLog(
            itemId,
            oldPrice,
            newPrice,
            changedByUsername,
            changedByUserId,
            changedAt,
            string.IsNullOrWhiteSpace(reason) ? null : reason.Trim());
    }

    public decimal Difference => NewPrice - OldPrice;
}
