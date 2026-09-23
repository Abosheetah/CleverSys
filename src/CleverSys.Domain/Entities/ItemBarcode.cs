using System.ComponentModel.DataAnnotations.Schema;
using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// باركود صنف — الصنف الواحد له أكثر من باركود (مثال: باركود لكل وحدة تعبئة،
/// أو لكل نكهة/لون/بديل يشترك في نفس الصنف والسعر والمخزون مثل نكهات بيبسي).
/// </summary>
public class ItemBarcode : AuditableEntity
{
    public Guid ItemId { get; private set; }
    public Item Item { get; private set; } = null!;
    public string Barcode { get; private set; } = string.Empty;
    public bool IsPrimary { get; private set; }
    public Guid? ItemUnitId { get; private set; }
    public ItemUnit? ItemUnit { get; private set; }

    /// <summary>وصف البديل/النوع المرتبط بهذا الباركود (مثال: "نكهة فراولة"، "رائحة فانيليا").</summary>
    public string? Description { get; private set; }

    /// <summary>الاسم المرادف لوصف البديل — خاصية قراءة فقط لأغراض التوثيق (لا تُخزَّن كعمود مستقل).</summary>
    [NotMapped]
    public string? VariantDescription => Description;

    protected ItemBarcode()
    {
    }

    private ItemBarcode(Guid itemId, string barcode, bool isPrimary, Guid? itemUnitId, string? description)
    {
        ItemId = itemId;
        Barcode = barcode;
        IsPrimary = isPrimary;
        ItemUnitId = itemUnitId;
        Description = description;
    }

    public static ItemBarcode Create(Guid itemId, string barcode, bool isPrimary = false, Guid? itemUnitId = null, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);

        return new ItemBarcode(itemId, barcode.Trim(), isPrimary, itemUnitId, description);
    }

    public void SetPrimary(bool isPrimary)
    {
        IsPrimary = isPrimary;
        Touch();
    }

    public void SetUnit(Guid? itemUnitId)
    {
        ItemUnitId = itemUnitId;
        Touch();
    }

    public void ChangeBarcode(string barcode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);
        Barcode = barcode.Trim();
        Touch();
    }

    /// <summary>تحديث وصف البديل/النوع (نكهة، لون، رائحة...) المرتبط بالباركود.</summary>
    public void UpdateVariantDescription(string? description)
    {
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Touch();
    }
}