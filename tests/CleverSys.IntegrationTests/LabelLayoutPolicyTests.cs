using CleverSys.Application.Features.Printing;

namespace CleverSys.IntegrationTests;

/// <summary>
/// قالب الملصق كان بيسمح بباركود أطول من الملصق نفسه، فالباركود بياخد الملصق كله
/// والنص بيتحسب بره الحدود — ملصق بباركود كبير من غير اسم ولا سعر (شكوى جهاز العميل).
/// </summary>
public sealed class LabelLayoutPolicyTests
{
    private const int LabelDots = 320; // ملصق 56×40 مم عند 203 نقطة/بوصة

    [Fact]
    public void FitBarcodeHeight_TallBarcodeOnShortLabel_ShrinksToLeaveRoomForText()
    {
        var height = LabelLayoutPolicy.FitBarcodeHeight(LabelDots, y: 0, requestedHeight: 300);

        Assert.Equal(LabelDots - LabelLayoutPolicy.MinTextRoomDots, height);
        Assert.True(height + LabelLayoutPolicy.MinTextRoomDots <= LabelDots);
    }

    [Fact]
    public void FitBarcodeHeight_BarcodeFits_KeepsRequestedHeight()
    {
        Assert.Equal(80, LabelLayoutPolicy.FitBarcodeHeight(LabelDots, y: 0, requestedHeight: 80));
    }

    [Fact]
    public void FitBarcodeHeight_TextLineAboveBarcode_TakesTheOffsetIntoAccount()
    {
        var height = LabelLayoutPolicy.FitBarcodeHeight(LabelDots, y: 42, requestedHeight: 300);

        Assert.Equal(LabelDots - 42 - LabelLayoutPolicy.MinTextRoomDots, height);
    }

    [Fact]
    public void FitBarcodeHeight_NoRoomLeft_KeepsMinimumHeight()
    {
        Assert.Equal(LabelLayoutPolicy.MinBarcodeHeightDots, LabelLayoutPolicy.FitBarcodeHeight(100, y: 90, requestedHeight: 300));
    }

    [Fact]
    public void VisibleFields_OnlyPriceSelected_PrintsBarcodeNameAndPrice()
    {
        var fields = LabelLayoutPolicy.VisibleFields(
            "barcode,name,price,expiry,warehouse,location",
            includePrice: true,
            includeExpiryDate: false,
            includeWarehouse: false,
            includeLocation: false);

        Assert.Equal(new[] { "barcode", "name", "price" }, fields);
    }

    [Fact]
    public void VisibleFields_NothingSelected_KeepsBarcodeAndName()
    {
        var fields = LabelLayoutPolicy.VisibleFields(
            "barcode,name,price,expiry,warehouse,location",
            includePrice: false,
            includeExpiryDate: false,
            includeWarehouse: false,
            includeLocation: false);

        Assert.Equal(new[] { "barcode", "name" }, fields);
    }

    [Fact]
    public void VisibleFields_KeepsTemplateOrder()
    {
        var fields = LabelLayoutPolicy.VisibleFields(
            "name,price,barcode",
            includePrice: true,
            includeExpiryDate: true,
            includeWarehouse: true,
            includeLocation: true);

        Assert.Equal(new[] { "name", "price", "barcode" }, fields);
    }
}
