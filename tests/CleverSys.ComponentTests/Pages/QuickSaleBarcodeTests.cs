using Bunit;
using CleverSys.Application.Features.Customers;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Lookups;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Microsoft.AspNetCore.Components.Web;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class QuickSaleBarcodeTests
{
    private static void PosSetup(
        Mock<ISender> sender,
        ItemDto? item = null,
        Guid? unitId = null,
        params CustomerListItemDto[] customers)
    {
        sender
            .Returns<GetLookupsQuery, LookupsDto>(TestData.SingleWarehouse())
            .Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(TestData.PageOf(customers.ToList()))
            .Returns<ListItemsQuery, PagedResult<ItemListItemDto>>(TestData.PageOf(new List<ItemListItemDto>()));

        if (item is not null)
        {
            sender.Returns<FindItemByBarcodeQuery, BarcodeLookupResult>(new BarcodeLookupResult(item, unitId));
        }
    }

    private static IRenderedComponent<CleverSys.App.Components.Pages.QuickSale> RenderPos(BunitContext ctx)
    {
        var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".pos-shell")));
        return cut;
    }

    [Fact]
    public async Task QuickSale_Scan_KnownBarcode_AddsLineAndClearsInput()
    {
        var unit = TestData.ItemUnit(conversion: 1m, sellPrice: 20m);
        var item = TestData.Item(name: "شامبو", code: "1001", units: unit);

        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => PosSetup(s, item, unit.Id));
        using var cut = RenderPos(ctx);

        await cut.InvokeAsync(() => ctx.BarcodeScanner().Raise("6291001234567"));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        Assert.Equal("شامبو", cut.Find(".tl-name").TextContent);
        Assert.Equal("20.00 ج.م.", cut.Find(".money-total").TextContent);
        Assert.Contains("أُضيف", cut.Find(".pos-scan-badge").TextContent);
        Assert.True(string.IsNullOrEmpty(cut.Find(".pos-scan-input").GetAttribute("value")));

        sender.Verify(
            m => m.Send(It.Is<FindItemByBarcodeQuery>(q => q.Barcode == "6291001234567"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task QuickSale_Scan_UnknownBarcode_ShowsErrorAndRetainsCode()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s =>
        {
            PosSetup(s);
            s.Fails<FindItemByBarcodeQuery, BarcodeLookupResult>("لا يوجد صنف مسجّل بالباركود «000».");
        });
        using var cut = RenderPos(ctx);

        await cut.InvokeAsync(() => ctx.BarcodeScanner().Raise("000"));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".alert-error")));
        Assert.Contains("لا يوجد صنف", cut.Find(".alert-error").TextContent);
        Assert.Equal("000", cut.Find(".pos-scan-input").GetAttribute("value"));
        Assert.Empty(cut.FindAll(".ticket-line"));
    }

    [Fact]
    public async Task QuickSale_Scan_BarcodeBoundToPackUnit_UsesThatUnitAndPrice()
    {
        var baseUnit = TestData.ItemUnit(conversion: 1m, sellPrice: 20m, unitName: "قطعة");
        var pack = TestData.ItemUnit(conversion: 12m, sellPrice: 200m, unitName: "كرتونة");
        var item = TestData.Item(name: "مياه", code: "2001", units: new[] { baseUnit, pack });

        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => PosSetup(s, item, pack.Id));
        using var cut = RenderPos(ctx);

        await cut.InvokeAsync(() => ctx.BarcodeScanner().Raise("2001999"));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        var selected = cut.FindAll(".tl-unit option").First(o => o.HasAttribute("selected"));
        Assert.Equal(pack.Id.ToString(), selected.GetAttribute("value"));
        Assert.Equal("200.00 ج.م.", cut.Find(".money-total").TextContent);
    }

    [Fact]
    public async Task QuickSale_ScanSameItemTwice_IncrementsSingleLine()
    {
        var unit = TestData.ItemUnit(conversion: 1m, sellPrice: 20m);
        var item = TestData.Item(name: "شامبو", code: "1001", units: unit);

        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => PosSetup(s, item, unit.Id));
        using var cut = RenderPos(ctx);
        var scanner = ctx.BarcodeScanner();

        await cut.InvokeAsync(async () =>
        {
            await scanner.Raise("1001");
            await scanner.Raise("1001");
        });

        cut.WaitForAssertion(() => Assert.Equal(1, cut.FindAll(".ticket-line").Count));
        Assert.Equal("40.00 ج.م.", cut.Find(".money-total").TextContent);
    }

    [Fact]
    public async Task QuickSale_ManualBarcodeEntry_EnterSubmits()
    {
        var unit = TestData.ItemUnit(conversion: 1m, sellPrice: 20m);
        var item = TestData.Item(name: "شامبو", code: "1001", units: unit);

        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => PosSetup(s, item, unit.Id));
        using var cut = RenderPos(ctx);

        cut.Find(".pos-scan-input").Input("1001");
        await cut.Find(".pos-scan-input").TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "Enter" });

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        sender.Verify(
            m => m.Send(It.Is<FindItemByBarcodeQuery>(q => q.Barcode == "1001"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task QuickSale_ManualBarcodeEntry_EmptyEnterDoesNothing()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => PosSetup(s));
        using var cut = RenderPos(ctx);

        await cut.Find(".pos-scan-input").TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "Enter" });

        sender.Verify(
            m => m.Send(It.IsAny<FindItemByBarcodeQuery>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>
    /// Regression: a second scan arriving while the first lookup is still in
    /// flight must be queued, not dropped (real cashier behaviour is rapid
    /// back-to-back scanning).
    /// </summary>
    [Fact]
    public async Task QuickSale_RapidConsecutiveScans_BothProcessedWithoutLoss()
    {
        var unit = TestData.ItemUnit(conversion: 1m, sellPrice: 20m);
        var itemA = TestData.Item(name: "شامبو", code: "1001", units: unit);
        var itemB = TestData.Item(name: "مياه", code: "2001", units: unit);

        var firstLookupGate = new TaskCompletionSource();

        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s =>
        {
            PosSetup(s);

            // First lookup blocks (simulates a slow DB round-trip), later ones resolve immediately.
            s.Setup(m => m.Send(It.IsAny<FindItemByBarcodeQuery>(), It.IsAny<CancellationToken>()))
                .Returns<FindItemByBarcodeQuery, CancellationToken>(async (q, ct) =>
                {
                    if (q.Barcode == "6291001234567")
                    {
                        await firstLookupGate.Task;
                        return Result<BarcodeLookupResult>.Success(new BarcodeLookupResult(itemA, unit.Id));
                    }

                    return Result<BarcodeLookupResult>.Success(new BarcodeLookupResult(itemB, unit.Id));
                });
        });

        using var cut = RenderPos(ctx);

        await cut.InvokeAsync(async () =>
        {
            var scanner = ctx.BarcodeScanner();
            var first = scanner.Raise("6291001234567"); // starts, then blocks on the gate
            await Task.Yield();
            var second = scanner.Raise("6291009999999"); // arrives while first is in flight

            firstLookupGate.SetResult();
            await Task.WhenAll(first, second);
        });

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Equal(2, cut.FindAll(".ticket-line").Count);
        sender.Verify(
            m => m.Send(It.Is<FindItemByBarcodeQuery>(q => q.Barcode == "6291001234567"), It.IsAny<CancellationToken>()),
            Times.Once);
        sender.Verify(
            m => m.Send(It.Is<FindItemByBarcodeQuery>(q => q.Barcode == "6291009999999"), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
