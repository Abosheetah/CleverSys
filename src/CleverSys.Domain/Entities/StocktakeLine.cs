using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// بند جرد: رصيد النظام وقت العد + الكمية اللي العامل عدّها + الفرق.
/// رصيد النظام بيتسجل أول مرة بس، عشان الفرق يتحسب على لحظة العد.
/// </summary>
public class StocktakeLine : Entity
{
    public Guid StocktakeSessionId { get; private set; }
    public StocktakeSession? StocktakeSession { get; private set; }
    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }

    /// <summary>رصيد النظام وقت أول عدّ للصنف.</summary>
    public decimal SystemQuantity { get; private set; }

    /// <summary>الكمية اللي اتعدّت فعلاً.</summary>
    public decimal CountedQuantity { get; private set; }

    /// <summary>الفرق: موجب زيادة في الرف، سالب عجز.</summary>
    public decimal Variance => CountedQuantity - SystemQuantity;

    protected StocktakeLine()
    {
    }

    private StocktakeLine(Guid sessionId, Guid itemId, decimal systemQuantity, decimal countedQuantity)
    {
        StocktakeSessionId = sessionId;
        ItemId = itemId;
        SystemQuantity = systemQuantity;
        CountedQuantity = countedQuantity;
    }

    public static StocktakeLine Create(Guid sessionId, Guid itemId, decimal systemQuantity, decimal countedQuantity)
    {
        if (sessionId == Guid.Empty)
        {
            throw new ArgumentException("جلسة الجرد مطلوبة.", nameof(sessionId));
        }

        if (itemId == Guid.Empty)
        {
            throw new ArgumentException("الصنف مطلوب.", nameof(itemId));
        }

        return new StocktakeLine(sessionId, itemId, systemQuantity, countedQuantity);
    }

    /// <summary>إعادة عدّ نفس الصنف: الكمية المعدودة بتتحدث، ورصيد النظام بيفضل زي ما اتسجل أول مرة.</summary>
    public void Recount(decimal countedQuantity)
    {
        if (countedQuantity < 0 || decimal.Round(countedQuantity, 4) != countedQuantity)
        {
            throw new ArgumentOutOfRangeException(nameof(countedQuantity), "الكمية المعدودة لازم تكون صفر أو أكبر وبأربعة منازل عشرية كحد أقصى.");
        }

        CountedQuantity = countedQuantity;
    }
}
