using CleverSys.Domain.Entities;

namespace CleverSys.Application.Features.Items;

internal static class ItemMapper
{
    public static ItemDto ToDto(Item item) => new(
        item.Id,
        item.Code,
        item.Name,
        item.MainCategoryId,
        item.SubCategoryId,
        item.BrandId,
        item.DefaultSupplierId,
        item.PurchaseUnitCost,
        item.DefaultSellingPrice,
        item.FinalSellingPrice,
        item.ProductionDate,
        item.ExpiryDate,
        item.Notes,
        item.IsActive,
        item.Units.Select(u => new ItemUnitDto(
            u.Id, u.UnitOfMeasureId, u.UnitOfMeasure?.Name ?? string.Empty, u.ConversionFactor, u.PurchaseCost, u.DefaultSellingPrice, u.FinalSellingPrice, u.WholesalePrice)).ToList(),
        item.Barcodes.Select(b => new ItemBarcodeDto(b.Id, b.Barcode, b.IsPrimary, b.ItemUnitId, b.Description)).ToList(),
        item.Stocks.Select(s => new ItemStockDto(
            s.WarehouseId,
            s.Warehouse?.Name ?? string.Empty,
            s.Quantity,
            s.AllocatedQuantity,
            s.DangerQuantity,
            s.AvailableQuantity,
            s.IsBelowDangerLevel)).ToList(),
        item.IsWeighed,
        item.WeightCode,
        item.AverageCost,
        item.LastPurchaseCost,
        item.LastPurchaseAt);
}
