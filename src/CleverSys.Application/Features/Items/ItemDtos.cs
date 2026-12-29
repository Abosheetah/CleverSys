namespace CleverSys.Application.Features.Items;

public sealed record ItemUnitDto(
    Guid Id,
    Guid UnitOfMeasureId,
    string UnitName,
    decimal ConversionFactor,
    decimal PurchaseCost,
    decimal DefaultSellingPrice,
    decimal? FinalSellingPrice,
    decimal? WholesalePrice = null);

public sealed record ItemBarcodeDto(Guid Id, string Barcode, bool IsPrimary, Guid? ItemUnitId, string? Description);

public sealed record ItemStockDto(
    Guid WarehouseId,
    string WarehouseName,
    decimal Quantity,
    decimal AllocatedQuantity,
    decimal DangerQuantity,
    decimal AvailableQuantity,
    bool IsBelowDangerLevel);

public sealed record ItemDto(
    Guid Id,
    string Code,
    string Name,
    Guid? MainCategoryId,
    Guid? SubCategoryId,
    Guid? BrandId,
    Guid? DefaultSupplierId,
    decimal PurchaseUnitCost,
    decimal DefaultSellingPrice,
    decimal? FinalSellingPrice,
    DateOnly? ProductionDate,
    DateOnly? ExpiryDate,
    string? Notes,
    bool IsActive,
    List<ItemUnitDto> Units,
    List<ItemBarcodeDto> Barcodes,
    List<ItemStockDto> Stocks,
    bool IsWeighed = false,
    string? WeightCode = null,
    decimal AverageCost = 0m,
    decimal LastPurchaseCost = 0m,
    DateTime? LastPurchaseAt = null);

public sealed record ItemListItemDto(
    Guid Id,
    string Code,
    string Name,
    string? PrimaryBarcode,
    string? CategoryName,
    string? BrandName,
    decimal PurchaseUnitCost,
    decimal DefaultSellingPrice,
    decimal? FinalSellingPrice,
    decimal TotalQuantity,
    decimal TotalAvailable,
    bool IsBelowDangerLevel,
    bool IsWeighed = false,
    bool IsActive = true,
    decimal AverageCost = 0m);

/// <summary>
/// Exact barcode resolution: the matched item plus the unit the barcode belongs
/// to (a barcode may identify a pack, not the base unit) and the variant/type
/// description bound to the scanned barcode (e.g. "نكهة فراولة").
/// A weighed-item label carries the paid price inside the barcode, so the lookup
/// may also override the line quantity/price.
/// </summary>
public sealed record BarcodeLookupResult(
    ItemDto Item,
    Guid? ItemUnitId,
    string? VariantDescription = null,
    decimal? UnitPriceOverride = null,
    decimal? QuantityOverride = null);

