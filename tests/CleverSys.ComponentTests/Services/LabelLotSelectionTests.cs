using System.Text;
using CleverSys.App.Services.Printing;
using CleverSys.Application.Features.Printing;
using CleverSys.ComponentTests.Support;
using Xunit;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// اختيار الدفعة على الملصق: الافتراضي أقرب صلاحية (FEFO)، واللي المستخدم اختاره بيتحترم،
/// ورقم الدفعة يظهر على الملصق لو القالب فيه حقل «lot».
/// </summary>
public sealed class LabelLotSelectionTests
{
    [Fact]
    public void Aggregate_SumsLayersOfTheSameLotAndOrdersByNearestExpiry()
    {
        var available = LabelLotSelection.Aggregate(new (string?, DateOnly?, decimal)[]
        {
            ("LOT-FAR", new DateOnly(2027, 6, 30), 5m),
            ("LOT-NEAR", new DateOnly(2027, 1, 31), 3m),
            ("LOT-NEAR", new DateOnly(2027, 1, 31), 2m),
            (string.Empty, new DateOnly(2026, 12, 31), 9m),
        });

        Assert.Equal(2, available.Count);
        Assert.Equal("LOT-NEAR", available[0].LotNumber);
        Assert.Equal(5m, available[0].RemainingQuantity);
        Assert.Equal(new DateOnly(2027, 1, 31), available[0].ExpiryDate);
        Assert.Equal("LOT-FAR", available[1].LotNumber);
    }

    [Fact]
    public void Aggregate_PutsLotsWithoutExpiryLast()
    {
        var available = LabelLotSelection.Aggregate(new (string?, DateOnly?, decimal)[]
        {
            ("LOT-NO-EXPIRY", null, 4m),
            ("LOT-DATED", new DateOnly(2027, 5, 1), 4m),
        });

        Assert.Equal("LOT-DATED", available[0].LotNumber);
        Assert.Equal("LOT-NO-EXPIRY", available[1].LotNumber);
    }

    [Fact]
    public void Choose_HonoursTheChosenLot_AndFallsBackToNearestExpiry()
    {
        var available = LabelLotSelection.Aggregate(new (string?, DateOnly?, decimal)[]
        {
            ("LOT-FAR", new DateOnly(2027, 6, 30), 5m),
            ("LOT-NEAR", new DateOnly(2027, 1, 31), 3m),
        });

        Assert.Equal("LOT-FAR", LabelLotSelection.Choose(available, "lot-far")?.LotNumber);
        Assert.Equal("LOT-NEAR", LabelLotSelection.Choose(available, null)?.LotNumber);
        Assert.Equal("LOT-NEAR", LabelLotSelection.Choose(available, "LOT-DOES-NOT-EXIST")?.LotNumber);
        Assert.Null(LabelLotSelection.Choose(Array.Empty<LabelLotDto>(), "LOT-NEAR"));
    }

    [Fact]
    public void BuildZpl_PrintsTheLotNumberWhenTheTemplateHasTheField()
    {
        var template = TestData.LabelTemplate() with { FieldOrder = "barcode,name,lot" };
        var content = new LabelContent("629100000001", Name: "Milk 1L", Expiry: "2027-01-31", Lot: "LOT-NEAR");

        var zpl = Encoding.UTF8.GetString(
            new LabelZplBuilder().BuildZpl(template, TestData.PrinterConfiguration(), content));

        Assert.Contains("^FDLOT-NEAR^FS", zpl);
        Assert.Contains("^FDMilk 1L^FS", zpl);
    }

    [Fact]
    public void BuildZpl_SkipsTheLotLineWhenThereIsNoLot()
    {
        var template = TestData.LabelTemplate() with { FieldOrder = "barcode,name,lot" };
        var content = new LabelContent("629100000001", Name: "Milk 1L");

        var zpl = Encoding.UTF8.GetString(
            new LabelZplBuilder().BuildZpl(template, TestData.PrinterConfiguration(), content));

        Assert.DoesNotContain("^FD^FS", zpl);
    }
}
