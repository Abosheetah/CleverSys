using Bunit;
using CleverSys.Application.Features.InventoryAdjustments;
using CleverSys.Application.Features.Lookups;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class InventoryAdjustmentNewTests
{
    private static void BaseSetup(
        Mock<ISender> sender,
        LookupsDto? lookups = null,
        params AdjustmentCatalogItemDto[] catalog) =>
        sender
            .Returns<GetLookupsQuery, LookupsDto>(lookups ?? TestData.Lookups())
            .Returns<ListInventoryAdjustmentsQuery, List<InventoryAdjustmentListItemDto>>(
                new() { TestData.AdjustmentLogItem() })
            .Returns<GetAdjustmentCatalogQuery, List<AdjustmentCatalogItemDto>>(catalog.ToList());

    private static void RefreshCatalog(Mock<ISender> sender, params AdjustmentCatalogItemDto[] catalog) =>
        sender.Returns<GetAdjustmentCatalogQuery, List<AdjustmentCatalogItemDto>>(catalog.ToList());

    [Fact]
    public async Task InventoryAdjustmentNew_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<LookupsDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Setup(m => m.Send(It.IsAny<GetLookupsQuery>(), It.IsAny<CancellationToken>()))
                 .Returns(gate.Task);
                s.Returns<ListInventoryAdjustmentsQuery, List<InventoryAdjustmentListItemDto>>(new());
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);
        Assert.Equal(0, cut.FindAll(".pos-shell").Count);

        gate.SetResult(Result<LookupsDto>.Success(TestData.Lookups()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find(".pos-shell"));
    }

    [Fact]
    public void InventoryAdjustmentNew_InitialRender_AutoSelectsSingleWarehouseAndLoadsCatalog()
    {
        var lookups = TestData.Lookups();
        var item = TestData.AdjustmentCatalogItem(code: "1001", name: "شامبو", available: 50m, purchaseCost: 10m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => BaseSetup(s, lookups, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        Assert.Equal(lookups.Warehouses[0].Id.ToString(), cut.FindAll(".ticket-settings select")[1].GetAttribute("value"));
        Assert.Equal("1 صنف", cut.Find(".pos-bar .badge-info").TextContent);

        var card = cut.Find(".pos-card");
        Assert.Contains("شامبو", card.TextContent);
        Assert.Contains("1001", card.TextContent);
        Assert.Contains("متاح 50", card.TextContent);
        Assert.Contains("تكلفة 10.00 ج.م.", card.TextContent);
        sender.Verify(m => m.Send(It.Is<GetAdjustmentCatalogQuery>(q => q.WarehouseId == lookups.Warehouses[0].Id),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void InventoryAdjustmentNew_NoWarehouses_ShowsCatalogHintAndKeepsLogEmpty()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => BaseSetup(s, TestData.Lookups(warehouses: new())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        Assert.Equal("0 صنف", cut.Find(".pos-bar .badge-info").TextContent);
        Assert.Contains("اختر المخزن لعرض أصنافه المسجّلة فيه.", cut.Find(".empty-card").TextContent);
        Assert.Equal(0, cut.FindAll(".pos-card").Count);
        sender.Verify(m => m.Send(It.IsAny<GetAdjustmentCatalogQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void InventoryAdjustmentNew_AdjustmentLog_RendersRows()
    {
        var log = TestData.AdjustmentLogItem(number: "ADJ-7", type: StockMovementType.Wastage, total: 150m, itemCount: 3, notes: "تلف");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                BaseSetup(s, lookups: TestData.Lookups(warehouses: new()), catalog: Array.Empty<AdjustmentCatalogItemDto>());
                s.Returns<ListInventoryAdjustmentsQuery, List<InventoryAdjustmentListItemDto>>(new() { log });
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        var row = cut.Find(".table tbody tr");
        Assert.Contains("ADJ-7", row.TextContent);
        Assert.Contains("150.00 ج.م.", row.TextContent);
        Assert.Contains("تلف", row.TextContent);
        Assert.Contains("danger", row.QuerySelector("span.badge").GetAttribute("class"));
    }

    [Fact]
    public void InventoryAdjustmentNew_AddCatalogItem_AddsTicketLine()
    {
        var item = TestData.AdjustmentCatalogItem(name: "شامبو", available: 50m, purchaseCost: 10m);
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, catalog: item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        Assert.Contains("شامبو", cut.Find(".tl-name").TextContent);
        Assert.Contains("متاح: 50", cut.Find(".tl-unit").TextContent);
        Assert.Equal("10.00 ج.م.", cut.Find(".money-total").TextContent);
        Assert.Contains("10.00 ج.م.", cut.Find(".ticket-totals").TextContent);
        Assert.Null(cut.Find(".btn-sale").GetAttribute("disabled"));
        sender.Verify(m => m.Send(It.IsAny<CreateInventoryAdjustmentCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void InventoryAdjustmentNew_AddSameItemTwice_IncrementsQuantity()
    {
        var item = TestData.AdjustmentCatalogItem(available: 50m, purchaseCost: 10m);
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, catalog: item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        cut.Find(".pos-card").Click();
        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() =>
        {
            Assert.Single(cut.FindAll(".ticket-line"));
            Assert.Equal("2", cut.Find(".qty-input").GetAttribute("value"));
        });
    }

    [Fact]
    public void InventoryAdjustmentNew_StepQty_AdjustsQuantityWithoutGoingNegative()
    {
        var item = TestData.AdjustmentCatalogItem(available: 50m, purchaseCost: 10m);
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, catalog: item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.FindAll(".qty-btn")[1].Click();
        cut.FindAll(".qty-btn")[1].Click();
        cut.WaitForAssertion(() => Assert.Contains("30.00 ج.م.", cut.Find(".ticket-totals").TextContent));

        cut.FindAll(".qty-btn")[0].Click();
        cut.FindAll(".qty-btn")[0].Click();
        cut.FindAll(".qty-btn")[0].Click();
        cut.WaitForAssertion(() => Assert.Equal("0", cut.Find(".qty-input").GetAttribute("value")));
        Assert.Equal("0.00 ج.م.", cut.Find(".ticket-totals .num").TextContent);
    }

    [Fact]
    public void InventoryAdjustmentNew_RemoveLine_ShowsEmptyTicketAndDisablesSave()
    {
        var item = TestData.AdjustmentCatalogItem(available: 50m, purchaseCost: 10m);
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, catalog: item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.Find(".tl-remove").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-empty")));
        Assert.NotNull(cut.Find(".btn-sale").GetAttribute("disabled"));
    }

    [Fact]
    public void InventoryAdjustmentNew_SaveWithZeroQuantityLines_ShowsValidationAndSendsNothing()
    {
        var item = TestData.AdjustmentCatalogItem(available: 50m, purchaseCost: 10m);
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, catalog: item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        cut.FindAll(".qty-btn")[0].Click();
        cut.WaitForAssertion(() => Assert.Equal("0", cut.Find(".qty-input").GetAttribute("value")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("حدد كمية أكبر من صفر لصنف واحد على الأقل.", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreateInventoryAdjustmentCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void InventoryAdjustmentNew_SaveNegativeTypeExceedingAvailable_ShowsValidationAndSendsNothing()
    {
        var item = TestData.AdjustmentCatalogItem(available: 2m, purchaseCost: 10m);
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, catalog: item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        cut.Find(".qty-input").Input("5");
        cut.WaitForAssertion(() => Assert.Equal("5", cut.Find(".qty-input").GetAttribute("value")));

        cut.FindAll(".ticket-settings select")[0].Change(StockMovementType.NegativeAdjustment.ToString());
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-totals")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("إحدى الكميات تتجاوز المتاح", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreateInventoryAdjustmentCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void InventoryAdjustmentNew_SaveSuccess_SendsCommandShowsSuccessAndClearsTicket()
    {
        var lookups = TestData.Lookups();
        var item = TestData.AdjustmentCatalogItem(available: 50m, purchaseCost: 10m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                BaseSetup(s, lookups, item);
                s.Returns<CreateInventoryAdjustmentCommand, InventoryAdjustmentDto>(
                    TestData.AdjustmentResult(warehouseId: lookups.Warehouses[0].Id));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("تم ترحيل التسوية ADJ-100 — قيد محاسبي مرتبط (JE).", cut.Find(".form-msg").TextContent));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-empty")));

        sender.Verify(m => m.Send(It.Is<CreateInventoryAdjustmentCommand>(c =>
            c.WarehouseId == lookups.Warehouses[0].Id
            && c.AdjustmentType == StockMovementType.PositiveAdjustment
            && c.Items.Count == 1
            && c.Items[0].ItemId == item.ItemId
            && c.Items[0].Quantity == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void InventoryAdjustmentNew_SaveFailure_ShowsServerErrorAndKeepsLines()
    {
        var item = TestData.AdjustmentCatalogItem(available: 50m, purchaseCost: 10m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                BaseSetup(s, catalog: item);
                s.Fails<CreateInventoryAdjustmentCommand, InventoryAdjustmentDto>("الكمية المطلوبة تتجاوز المتاح.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("الكمية المطلوبة تتجاوز المتاح.", cut.Find(".alert-error").TextContent));
        Assert.NotNull(cut.Find(".ticket-line"));
    }

    [Fact]
    public async Task InventoryAdjustmentNew_SaveWhileBusy_ShowsSavingStateAndDisablesButton()
    {
        var item = TestData.AdjustmentCatalogItem(available: 50m, purchaseCost: 10m);
        var gate = new TaskCompletionSource<Result<InventoryAdjustmentDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                BaseSetup(s, catalog: item);
                s.Setup(m => m.Send(It.IsAny<CreateInventoryAdjustmentCommand>(), It.IsAny<CancellationToken>()))
                 .Returns(gate.Task);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        cut.Find(".pos-card").Click();
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find(".ticket-line"));

        cut.Find(".btn-sale").Click();
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Equal("جارٍ الحفظ…", cut.Find(".btn-sale").TextContent);
        Assert.NotNull(cut.Find(".btn-sale").GetAttribute("disabled"));

        gate.SetResult(Result<InventoryAdjustmentDto>.Success(TestData.AdjustmentResult()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Contains("تم ترحيل التسوية", cut.Find(".form-msg").TextContent);
    }

    [Fact]
    public void InventoryAdjustmentNew_Search_FiltersCatalogClientSide()
    {
        var shampoo = TestData.AdjustmentCatalogItem(code: "1001", name: "شامبو");
        var juice = TestData.AdjustmentCatalogItem(code: "2002", name: "عصير");
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, catalog: new[] { shampoo, juice }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".pos-card").Count));

        cut.Find("input.toolbar-search-input").Input("شامبو");
        cut.WaitForAssertion(() =>
        {
            var cards = cut.FindAll(".pos-card");
            Assert.Single(cards);
            Assert.Contains("شامبو", cards[0].TextContent);
        });

        cut.Find("input.toolbar-search-input").Input("2002");
        cut.WaitForAssertion(() =>
        {
            var cards = cut.FindAll(".pos-card");
            Assert.Single(cards);
            Assert.Contains("عصير", cards[0].TextContent);
        });
    }

    [Fact]
    public void InventoryAdjustmentNew_WarehouseChange_ReloadsCatalogAndClearsTicket()
    {
        var first = TestData.AdjustmentCatalogItem(code: "1001", name: "شامبو");
        var second = TestData.AdjustmentCatalogItem(code: "3003", name: "سكر");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => BaseSetup(s, TestData.Lookups(), first));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.InventoryAdjustmentNew>();
        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        RefreshCatalog(sender, second);
        cut.FindAll(".ticket-settings select")[1].Change(Guid.NewGuid().ToString());
        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(cut.Find(".ticket-empty"));
            var cards = cut.FindAll(".pos-card");
            Assert.Single(cards);
            Assert.Contains("سكر", cards[0].TextContent);
        });
    }
}
