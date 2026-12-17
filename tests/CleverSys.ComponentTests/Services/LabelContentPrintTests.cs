using System.Text;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.App.Services.Printing;
using CleverSys.ComponentTests.Support;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// الملصق لازم يطبع الاسم والسعر والصلاحية فعلياً — قبل كده كانت الحقول
/// بتطلع نصاً فارغاً والملصق بيخرج ناقص بدون أي تحذير.
/// </summary>
public sealed class LabelContentPrintTests
{
    private readonly LabelZplBuilder _builder = new();

    [Fact]
    public void BuildZpl_WithContent_PrintsNamePriceAndExpiry()
    {
        var zpl = Build(new LabelContent(
            Name: "شاي العروسة 250 جم",
            Price: 125.5m,
            ExpiryDate: new DateOnly(2027, 3, 31),
            LotNumber: "L-2027-03"));

        Assert.Contains("شاي العروسة 250 جم", zpl);
        Assert.Contains("125.50", zpl);
        Assert.Contains("2027-03-31", zpl);
    }

    [Fact]
    public void BuildZpl_WithLot_PrintsLotNumber()
    {
        var zpl = Build(new LabelContent(Name: "صنف", Price: 10m, ExpiryDate: null, LotNumber: "LOT-77"));

        Assert.Contains("LOT-77", zpl);
    }

    [Fact]
    public void BuildZpl_WithoutContent_StaysValidAndPrintsNoValues()
    {
        var zpl = Build(content: null);

        Assert.Contains("^XA", zpl);
        Assert.Contains("^XZ", zpl);
        Assert.Contains("^BCN", zpl);
        Assert.DoesNotContain("125.50", zpl);
    }

    [Fact]
    public void BuildZpl_WithEmptyContent_PrintsBlankFieldsInsteadOfBreaking()
    {
        var zpl = Build(new LabelContent());

        Assert.Contains("^XA", zpl);
        Assert.Contains("^XZ", zpl);
    }

    private string Build(LabelContent? content)
    {
        var template = TestData.LabelTemplate();
        var printer = TestData.PrinterConfiguration();

        var bytes = _builder.BuildZpl(template, printer, "1234567", copies: 1, content: content);
        return Encoding.UTF8.GetString(bytes);
    }
}
