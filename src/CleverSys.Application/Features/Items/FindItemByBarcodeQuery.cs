using CleverSys.Application.Abstractions;
using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Items;

/// <summary>
/// Resolves a scanned barcode to exactly one item. Unlike the free-text
/// <see cref="ListItemsQuery"/> (which does a <c>Contains</c> search across
/// name/code/barcode), this is an exact, indexable match — the contract a
/// scanner needs, where a partial hit would add the wrong product to a ticket.
/// When no product barcode matches, the code is tried as a weighed-item label
/// (EAN-13 carrying the paid price) so scale-printed labels sell correctly at POS.
/// </summary>
public sealed record FindItemByBarcodeQuery(string Barcode) : IRequest<Result<BarcodeLookupResult>>;

public sealed class FindItemByBarcodeQueryHandler(
    IRepository<ItemBarcode> barcodes,
    IRepository<Item> items,
    IRepository<DigitalScaleSetting> scaleSettings)
    : IRequestHandler<FindItemByBarcodeQuery, Result<BarcodeLookupResult>>
{
    public async Task<Result<BarcodeLookupResult>> Handle(FindItemByBarcodeQuery request, CancellationToken ct)
    {
        var code = request.Barcode?.Trim();

        if (string.IsNullOrWhiteSpace(code))
        {
            return Result<BarcodeLookupResult>.Failure("الباركود فارغ.");
        }

        // ItemBarcode.Barcode is nvarchar(128) — reject overlong scanner noise early.
        if (code.Length > 128)
        {
            return Result<BarcodeLookupResult>.Failure("قيمة الباركود غير صالحة.");
        }

        // ProductBarcodes-first: seek on the unique Barcode index (single row,
        // sub-millisecond), then navigate to the owning item. The old query
        // started from Items and joined through the collection — functionally
        // equivalent, but this is the scanner's hot path and reads less.
        var matched = await barcodes.Query()
            .AsNoTracking()
            .Include(b => b.Item).ThenInclude(i => i.Units).ThenInclude(u => u.UnitOfMeasure)
            .Include(b => b.Item).ThenInclude(i => i.Stocks).ThenInclude(s => s.Warehouse)
            .FirstOrDefaultAsync(b => b.Barcode == code && !b.Item.IsDeleted, ct);

        if (matched is not null)
        {
            var item = matched.Item;

            // الصنف الموقوف مش بيتضاف لتذكرة بيع — حتى لو ملصق الباركود اتطبع قبل الإيقاف.
            if (!item.IsActive)
            {
                return Result<BarcodeLookupResult>.Failure($"الصنف «{item.Name}» موقوف — مش متاح للبيع.");
            }

            // Prefer the unit the barcode is bound to; fall back to the base unit.
            var unitId = matched.ItemUnitId;

            if (unitId is null || item.Units.All(u => u.Id != unitId))
            {
                unitId = item.Units.FirstOrDefault(u => u.ConversionFactor == 1m)?.Id
                    ?? item.Units.FirstOrDefault()?.Id;
            }

            return Result<BarcodeLookupResult>.Success(new BarcodeLookupResult(ItemMapper.ToDto(item), unitId, matched.Description));
        }

        return await ResolveWeighedLabelAsync(code, ct)
            ?? Result<BarcodeLookupResult>.Failure($"لا يوجد صنف مسجّل بالباركود «{code}».");
    }

    /// <summary>
    /// A printed scale label is an EAN-13 barcode: prefix + weight code + paid
    /// price + check digit. Resolve it to the weighed item and let the label's
    /// price drive the ticket line (weight is derived from the price per kg).
    /// </summary>
    private async Task<Result<BarcodeLookupResult>?> ResolveWeighedLabelAsync(string code, CancellationToken ct)
    {
        var setting = await scaleSettings.Query().AsNoTracking().FirstOrDefaultAsync(ct);
        if (setting is null || !WeighingBarcode.TryParse(code, setting.BarcodePrefix, out var weightCode, out var labelPrice))
        {
            return null;
        }

        var weighed = await items.Query()
            .AsNoTracking()
            .Include(i => i.Barcodes)
            .Include(i => i.Units).ThenInclude(u => u.UnitOfMeasure)
            .Include(i => i.Stocks).ThenInclude(s => s.Warehouse)
            .FirstOrDefaultAsync(i => i.IsWeighed && i.WeightCode == weightCode && !i.IsDeleted, ct);

        if (weighed is null)
        {
            return null;
        }

        if (!weighed.IsActive)
        {
            return Result<BarcodeLookupResult>.Failure($"الصنف «{weighed.Name}» موقوف — مش متاح للبيع.");
        }

        var baseUnit = weighed.Units.FirstOrDefault(u => u.ConversionFactor == 1m) ?? weighed.Units.FirstOrDefault();
        var unitId = baseUnit?.Id;
        var pricePerKg = baseUnit?.FinalSellingPrice ?? baseUnit?.DefaultSellingPrice
            ?? weighed.FinalSellingPrice ?? weighed.DefaultSellingPrice;

        var unitPriceOverride = pricePerKg > 0 ? pricePerKg : labelPrice;
        var quantityOverride = pricePerKg > 0
            ? Math.Round(labelPrice / pricePerKg, 3, MidpointRounding.AwayFromZero)
            : 1m;

        return Result<BarcodeLookupResult>.Success(new BarcodeLookupResult(
            ItemMapper.ToDto(weighed),
            unitId,
            VariantDescription: null,
            UnitPriceOverride: unitPriceOverride,
            QuantityOverride: quantityOverride < 0.001m ? 0.001m : quantityOverride));
    }
}
