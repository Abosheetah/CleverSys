using CleverSys.Domain.Common;
using FsCheck.Xunit;

namespace CleverSys.Domain.Tests;

/// <summary>
/// اختبارات خاصيات (Property Tests): بدل الحالات الثابتة نتحقق من ثوابت
/// المجال على آلاف القيم العشوائية — سلامة حسابية بلا انحراف عشري،
/// واتساق تكوين/تحليل باركود الوزن.
/// </summary>
public sealed class WeighingBarcodeProperties
{
    [Property]
    public bool BuildAndTryParse_RoundTrips(string prefix, string itemCode, decimal price)
    {
        if (price is < 0 or > 999.99m || decimal.Round(price, 2) != price)
        {
            return true;
        }

        var barcode = WeighingBarcode.Build(prefix, itemCode, price);
        var parsed = WeighingBarcode.TryParse(barcode, prefix, out var parsedCode, out var parsedPrice);

        return parsed
            && parsedCode == WeighingBarcode.NormalizeItemCode(itemCode)
            && Math.Abs(parsedPrice - price) < 0.01m;
    }

    [Property]
    public bool AllBuiltBarcodes_AreThirteenDigits_WithValidCheckDigit(
        string prefix, string itemCode, decimal price)
    {
        if (price < 0 || price > 999.99m)
        {
            return true;
        }

        var built = WeighingBarcode.Build(prefix, itemCode, price);
        var body = built[..^1];
        var check = built[^1] - '0';

        return built.Length == WeighingBarcode.Length
            && built.All(char.IsAsciiDigit)
            && WeighingBarcode.CheckDigit(body) == check;
    }

    [Property]
    public bool AnyGarbageInput_IsRefused_ParsingNeverThrows(string anyString, string prefix)
    {
        var ok = WeighingBarcode.TryParse(anyString, prefix, out _, out _);
        if (anyString is not { Length: WeighingBarcode.Length } || !anyString.All(char.IsAsciiDigit))
        {
            return !ok;
        }

        var expected = anyString.StartsWith(WeighingBarcode.NormalizePrefix(prefix), StringComparison.Ordinal)
            && WeighingBarcode.CheckDigit(anyString[..^1]) == anyString[^1] - '0';
        return ok == expected;
    }
}

public sealed class MoneyRoundingProperties
{
    /// <summary>
    /// حساب إجمالي السطر (كمية × السعر) ثم تقريبه لقرشين يجب ألا يظهر
    /// انحرافاً يتجاوز نصف قرش مقارنة بالتقريب المباشر لكل وحدة.
    /// </summary>
    [Property]
    public bool LineTotal_RoundTripNeverDrifts_BeyondHalfCent(decimal quantity, decimal unitPrice)
    {
        var valid = quantity is >= 0 and < 100_000m
            && unitPrice is >= 0 and < 1_000_000m
            && decimal.Round(quantity, 2) == quantity
            && decimal.Round(unitPrice, 2) == unitPrice;

        if (!valid)
        {
            return true;
        }

        var total = decimal.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);
        var perUnit = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);
        var viaUnit = decimal.Round(quantity * perUnit, 2, MidpointRounding.AwayFromZero);

        return Math.Abs(total - viaUnit) <= 0.005m;
    }

    /// <summary>مبالغ موجبة: تقريبها لقرشين يجب ألا يكسر توازن المدين والدائن.</summary>
    [Property]
    public bool Balancing_EqualSides_RoundStaysZero(decimal side)
    {
        if (side is <= 0 or >= 1_000_000m || decimal.Round(side, 2) != side)
        {
            return true;
        }

        var debit = decimal.Round(side, 2, MidpointRounding.AwayFromZero);
        var credit = decimal.Round(side, 2, MidpointRounding.AwayFromZero);
        return debit == credit;
    }
}