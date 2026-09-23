using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;
using CleverSys.Domain.Events;

namespace CleverSys.Domain.Entities;

/// <summary>
/// الصنف (السلعة/المنتج) — الـ Aggregate Root الأساسي لإدارة المخزون والأسعار والباركودات والوحدات.
/// </summary>
public class Item : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;

    public Guid? MainCategoryId { get; private set; }
    public Category? MainCategory { get; private set; }
    public Guid? SubCategoryId { get; private set; }
    public Category? SubCategory { get; private set; }
    public Guid? BrandId { get; private set; }
    public Brand? Brand { get; private set; }
    public Guid? DefaultSupplierId { get; private set; }
    public Supplier? DefaultSupplier { get; private set; }

    public decimal PurchaseUnitCost { get; private set; }
    public decimal DefaultSellingPrice { get; private set; }
    public decimal? FinalSellingPrice { get; private set; }

    public DateOnly? ProductionDate { get; private set; }
    public DateOnly? ExpiryDate { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; } = true;

    /// <summary>يُباع بالوزن: يُوزن على الميزان الرقمي ويُطبع له ليبل باركود.</summary>
    public bool IsWeighed { get; private set; }

    /// <summary>كود الوزن (5 أرقام) المستخدم داخل باركود الليبل للتعرف على الصنف عند المسح.</summary>
    public string? WeightCode { get; private set; }

    public ICollection<ItemBarcode> Barcodes { get; private set; } = [];
    public ICollection<ItemUnit> Units { get; private set; } = [];
    public ICollection<ItemWarehouseStock> Stocks { get; private set; } = [];

    protected Item()
    {
    }

    private Item(
        string code,
        string name,
        decimal purchaseUnitCost,
        decimal defaultSellingPrice,
        decimal? finalSellingPrice,
        Guid? mainCategoryId,
        Guid? subCategoryId,
        Guid? brandId,
        Guid? defaultSupplierId,
        DateOnly? productionDate,
        DateOnly? expiryDate,
        string? notes,
        bool isWeighed,
        string? weightCode)
    {
        Code = code;
        Name = name;
        PurchaseUnitCost = purchaseUnitCost;
        DefaultSellingPrice = defaultSellingPrice;
        FinalSellingPrice = finalSellingPrice;
        MainCategoryId = mainCategoryId;
        SubCategoryId = subCategoryId;
        BrandId = brandId;
        DefaultSupplierId = defaultSupplierId;
        ProductionDate = productionDate;
        ExpiryDate = expiryDate;
        Notes = notes;
        IsWeighed = isWeighed;
        WeightCode = isWeighed ? NormalizeWeightCode(weightCode) : null;
    }

    public static Item Create(
        string code,
        string name,
        decimal purchaseUnitCost = 0,
        decimal defaultSellingPrice = 0,
        decimal? finalSellingPrice = null,
        Guid? mainCategoryId = null,
        Guid? subCategoryId = null,
        Guid? brandId = null,
        Guid? defaultSupplierId = null,
        DateOnly? productionDate = null,
        DateOnly? expiryDate = null,
        string? notes = null,
        bool isWeighed = false,
        string? weightCode = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (purchaseUnitCost < 0 || defaultSellingPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(purchaseUnitCost), "الأسعار لا يمكن أن تكون سالبة.");
        }

        if (expiryDate.HasValue && productionDate.HasValue && expiryDate < productionDate)
        {
            throw new ArgumentException("تاريخ الانتهاء لا يمكن أن يسبق تاريخ الإنتاج.");
        }

        if (isWeighed && NormalizeWeightCode(weightCode) is null)
        {
            throw new ArgumentException("كود الوزن مطلوب للصنف الذي يُباع بالوزن.", nameof(weightCode));
        }

        return new Item(
            code.Trim(),
            name.Trim(),
            purchaseUnitCost,
            defaultSellingPrice,
            finalSellingPrice,
            mainCategoryId,
            subCategoryId,
            brandId,
            defaultSupplierId,
            productionDate,
            expiryDate,
            notes,
            isWeighed,
            weightCode);
    }

    public void UpdateBasicInfo(
        string name,
        Guid? mainCategoryId,
        Guid? subCategoryId,
        Guid? brandId,
        Guid? defaultSupplierId,
        string? notes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name.Trim();
        MainCategoryId = mainCategoryId;
        SubCategoryId = subCategoryId;
        BrandId = brandId;
        DefaultSupplierId = defaultSupplierId;
        Notes = notes;
        Touch();
    }

    public void SetDates(DateOnly? productionDate, DateOnly? expiryDate)
    {
        if (expiryDate.HasValue && productionDate.HasValue && expiryDate < productionDate)
        {
            throw new ArgumentException("تاريخ الانتهاء لا يمكن أن يسبق تاريخ الإنتاج.");
        }

        ProductionDate = productionDate;
        ExpiryDate = expiryDate;
        Touch();
    }

    public void SetPrices(decimal purchaseUnitCost, decimal defaultSellingPrice, decimal? finalSellingPrice = null)
    {
        if (purchaseUnitCost < 0 || defaultSellingPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(purchaseUnitCost), "الأسعار لا يمكن أن تكون سالبة.");
        }

        PurchaseUnitCost = purchaseUnitCost;
        DefaultSellingPrice = defaultSellingPrice;
        FinalSellingPrice = finalSellingPrice;
        Touch();
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        Touch();
    }

    /// <summary>
    /// يضبط خاصية البيع بالوزن وكود الوزن المستخدم في باركود الليبل.
    /// عند إلغاء البيع بالوزن يُمسح كود الوزن.
    /// </summary>
    public void SetWeighing(bool isWeighed, string? weightCode)
    {
        if (isWeighed && NormalizeWeightCode(weightCode) is null)
        {
            throw new ArgumentException("كود الوزن مطلوب للصنف الذي يُباع بالوزن.", nameof(weightCode));
        }

        IsWeighed = isWeighed;
        WeightCode = isWeighed ? NormalizeWeightCode(weightCode) : null;
        Touch();
    }

    private static string? NormalizeWeightCode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 0)
        {
            return null;
        }

        if (digits.Length > 5)
        {
            digits = digits[^5..];
        }

        return digits.PadLeft(5, '0');
    }

    public ItemUnit AddUnit(
        Guid unitOfMeasureId,
        decimal conversionFactor,
        decimal purchaseCost,
        decimal defaultSellingPrice,
        decimal? finalSellingPrice = null)
    {
        if (Units.Count == 0 && conversionFactor != 1m)
        {
            throw new InvalidOperationException("أول وحدة للصنف يجب أن تكون الوحدة الأساسية بمعامل تحويل = 1.");
        }

        if (Units.Any(u => u.UnitOfMeasureId == unitOfMeasureId))
        {
            throw new InvalidOperationException("هذه الوحدة مضافّة بالفعل لهذا الصنف.");
        }

        var unit = ItemUnit.Create(Id, unitOfMeasureId, conversionFactor, purchaseCost, defaultSellingPrice, finalSellingPrice);
        Units.Add(unit);
        Touch();

        return unit;
    }

    public ItemBarcode AddBarcode(string barcode, bool isPrimary = false, Guid? itemUnitId = null, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);

        if (eagerGetBarcodes().Any(b => string.Equals(b.Barcode.Trim(), barcode.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("هذا الباركود مسجّل مسبقاً.");
        }

        if (isPrimary)
        {
            foreach (var b in eagerGetBarcodes())
            {
                b.SetPrimary(false);
            }
        }

        var itemBarcode = ItemBarcode.Create(Id, barcode, isPrimary, itemUnitId, description);
        Barcodes?.Add(itemBarcode);
        Touch();

        return itemBarcode;
    }

    public void RemoveBarcode(Guid barcodeId)
    {
        var existing = eagerGetBarcodes().FirstOrDefault(b => b.Id == barcodeId)
            ?? throw new InvalidOperationException("الباركود غير موجود.");
        Barcodes!.Remove(existing);
        Touch();
    }

    /// <summary>
    /// يجعل باركوداً معيناً هو الأساسي الوحيد للصنف (يُزيل أساسية أي باركود آخر).
    /// </summary>
    public ItemBarcode SetPrimaryBarcode(Guid barcodeId)
    {
        var target = eagerGetBarcodes().FirstOrDefault(b => b.Id == barcodeId)
            ?? throw new InvalidOperationException("الباركود غير موجود.");

        foreach (var barcode in eagerGetBarcodes())
        {
            barcode.SetPrimary(barcode.Id == target.Id);
        }

        Touch();
        return target;
    }

    /// <summary>
    /// يضمن وجود باركود أساسي واحد على الأقل للصنف:
    /// إن لم تُوجد باركودات أصلاً يُنشأ باركود أساسي افتراضي من كود الصنف (SKU)،
    /// وإن وُجدت باركودات دون باركود أساسي يُرقّى أولها ليصبح الأساسي.
    /// </summary>
    public ItemBarcode EnsurePrimaryBarcodeOrDefault(string sku)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);

        var all = eagerGetBarcodes().ToList();

        if (all.Count == 0)
        {
            return AddBarcode(sku.Trim(), isPrimary: true);
        }

        var primary = all.FirstOrDefault(b => b.IsPrimary);
        if (primary is null)
        {
            all[0].SetPrimary(true);
            Touch();
            primary = all[0];
        }

        return primary;
    }

    public ItemWarehouseStock AddStock(Guid warehouseId, decimal openingQuantity = 0, decimal dangerQuantity = 0)
    {
        if (eagerGetStocks().Any(s => s.WarehouseId == warehouseId))
        {
            throw new InvalidOperationException("الصنف مضاف بالفعل لهذا المخزن.");
        }

        var stock = ItemWarehouseStock.Create(Id, warehouseId, openingQuantity, dangerQuantity);
        Stocks?.Add(stock);
        Touch();

        return stock;
    }

    public void AdjustStock(
        Guid warehouseId,
        decimal quantityDelta,
        StockMovementType movementType,
        string? reference = null,
        string? notes = null)
    {
        var stock = eagerGetStocks().FirstOrDefault(s => s.WarehouseId == warehouseId)
            ?? throw new InvalidOperationException("الصنف غير مسجّل في هذا المخزن.");

        stock.AdjustQuantity(quantityDelta);

        RaiseDomainEvent(new StockAdjustedDomainEvent(
            Id,
            warehouseId,
            quantityDelta,
            movementType.ToString(),
            reference,
            DateTime.UtcNow));

        Touch();
    }

    public void AllocateStock(Guid warehouseId, decimal quantity)
    {
        var stock = eagerGetStocks().FirstOrDefault(s => s.WarehouseId == warehouseId)
            ?? throw new InvalidOperationException("الصنف غير مسجّل في هذا المخزن.");

        stock.Allocate(quantity);
        Touch();
    }

    /// <summary>
    /// تطبيق حركة مخزون على سجل رصيد مُدار خارجياً (أنشأه نطاق الأمر الذي يتعامل مع
    /// صنف متعقّب، حيث لا يمكن إضافة السجل للمجموعة المتعقّبة) — يحدّث الكمية ويطلق
    /// حدث الحركة لسجل حركة المخزون، مع حفاظ المجموعة على الاتساق عبر الحفظ.
    /// </summary>
    public void ApplyStockMovement(
        ItemWarehouseStock stock,
        decimal quantityDelta,
        StockMovementType movementType,
        string? reference = null,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(stock);
        if (quantityDelta == 0)
        {
            return;
        }

        stock.AdjustQuantity(quantityDelta);

        RaiseDomainEvent(new StockAdjustedDomainEvent(
            Id,
            stock.WarehouseId,
            quantityDelta,
            movementType.ToString(),
            reference,
            DateTime.UtcNow));

        Touch();
    }

    public void ReleaseAllocatedStock(Guid warehouseId, decimal quantity)
    {
        var stock = eagerGetStocks().FirstOrDefault(s => s.WarehouseId == warehouseId)
            ?? throw new InvalidOperationException("الصنف غير مسجّل في هذا المخزن.");

        stock.ReleaseAllocation(quantity);
        Touch();
    }

    private ICollection<ItemBarcode> eagerGetBarcodes() => Barcodes;

    private ICollection<ItemWarehouseStock> eagerGetStocks() => Stocks;
}