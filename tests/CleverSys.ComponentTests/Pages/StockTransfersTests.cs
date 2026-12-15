using Bunit;
using CleverSys.Application.Features.InventoryAdjustments;
using CleverSys.Application.Features.Lookups;
using CleverSys.Application.Features.StockTransfers;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class StockTransfersTests
{
    private static void BaseSetup(
        Mock<ISender> sender,
        LookupsDto? lookups = null,
        params AdjustmentCatalogItemDto[] catalog) =>
        sender
            .Returns<GetLookupsQuery, LookupsDto>(lookups ?? TestData.Lookups())
            .Returns<ListStockTransfersQuery, List<StockTransferListItemDto>>(
                new() { TestData.StockTransferLogItem() })
            .Returns<GetAdjustmentCatalogQuery, List<AdjustmentCatalogItemDto>>(catalog.ToList());

    private static LookupsDto TwoWarehouses() =>
        TestData.Lookups(warehouses: new()
        {
            TestData.Lookup("المخزن الرئيسي", "WH01"),
            TestData.Lookup("مخزن الفرع", "WH02")
        });

    [Fact]
    public async Task StockTransfers_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<LookupsDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Setup(m => m.Send(It.IsAny<GetLookupsQuery>(), It.IsAny<CancellationToken>()))
                 .Returns(gate.Task);
                s.Returns<ListStockTransfersQuery, List<StockTransferListItemDto>>(new());
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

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
    public void StockTransfers_InitialRender_LoadsCatalogAndLog()
    {
        var lookups = TestData.Lookups();
        var item = TestData.AdjustmentCatalogItem(code: "1001", name: "شامبو", available: 50m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => BaseSetup(s, lookups, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        Assert.Equal("1 صنف", cut.Find(".pos-bar .badge-info").TextContent);
        var cards = cut.FindAll(".pos-card");
        Assert.Single(cards);
        Assert.Contains("شامبو", cards[0].TextContent);

        sender.Verify(m => m.Send(It.Is<GetAdjustmentCatalogQuery>(q => q.WarehouseId == lookups.Warehouses[0].Id),
            It.IsAny<CancellationToken>()), Times.Once);
        sender.Verify(m => m.Send(It.IsAny<ListStockTransfersQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void StockTransfers_NoWarehouses_ShowsCatalogHint()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => BaseSetup(s, TestData.Lookups(warehouses: new())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        Assert.Equal("0 صنف", cut.Find(".pos-bar .badge-info").TextContent);
        Assert.Contains("اختر مخزن المصدر لعرض أصنافه المسجّلة فيه.", cut.Find(".empty-card").TextContent);
        Assert.Equal(0, cut.FindAll(".pos-card").Count);
        sender.Verify(m => m.Send(It.IsAny<GetAdjustmentCatalogQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void StockTransfers_Log_RendersRowsWithStatusBadgeAndActions()
    {
        var draft = TestData.StockTransferLogItem(number: "ST-7", status: StockTransferStatus.Draft, fromWarehouse: "المخزن الرئيسي", toWarehouse: "مخزن الفرع");
        var sent = TestData.StockTransferLogItem(number: "ST-8", status: StockTransferStatus.Sent);
        var done = TestData.StockTransferLogItem(number: "ST-9", status: StockTransferStatus.Received);
        var (ctx, _, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                BaseSetup(s, lookups: TestData.Lookups(warehouses: new()), catalog: Array.Empty<AdjustmentCatalogItemDto>());
                s.Returns<ListStockTransfersQuery, List<StockTransferListItemDto>>(new() { draft, sent, done });
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        var rows = cut.FindAll(".table tbody tr");
        Assert.Equal(3, rows.Count);
        Assert.Contains("ST-7", rows[0].TextContent);
        Assert.Contains("المخزن الرئيسي", rows[0].TextContent);
        Assert.Contains("مخزن الفرع", rows[0].TextContent);
        Assert.Contains("مسودة", rows[0].TextContent);
        Assert.Contains("badge-muted", rows[0].QuerySelector("span.badge")!.GetAttribute("class"));
        Assert.Contains("إرسال", rows[0].TextContent);
        Assert.Contains("إلغاء", rows[0].TextContent);

        Assert.Contains("مُرسل", rows[1].TextContent);
        Assert.Contains("badge-warning", rows[1].QuerySelector("span.badge")!.GetAttribute("class"));
        Assert.Contains("استلام", rows[1].TextContent);
        Assert.Contains("إلغاء", rows[1].TextContent);

        Assert.Contains("مستلم", rows[2].TextContent);
        Assert.Contains("badge-success", rows[2].QuerySelector("span.badge")!.GetAttribute("class"));
        Assert.DoesNotContain("إرسال", rows[2].TextContent);
        Assert.DoesNotContain("استلام", rows[2].TextContent);
    }

    [Fact]
    public void StockTransfers_AddCatalogItem_AddsTicketLine()
    {
        var item = TestData.AdjustmentCatalogItem(name: "شامبو", available: 50m);
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, catalog: item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        Assert.Contains("شامبو", cut.Find(".tl-name").TextContent);
        Assert.Contains("متاح: 50", cut.Find(".tl-unit").TextContent);
        Assert.Null(cut.Find(".btn-sale").GetAttribute("disabled"));
        sender.Verify(m => m.Send(It.IsAny<CreateStockTransferCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void StockTransfers_Create_WithoutSourceWarehouse_ShowsError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => BaseSetup(s, TestData.Lookups(warehouses: new())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Contains("اختر مخزن المصدر أولاً.", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreateStockTransferCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void StockTransfers_Create_WithoutDestinationWarehouse_ShowsError()
    {
        var lookups = TestData.SingleWarehouse();
        var item = TestData.AdjustmentCatalogItem(available: 50m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => BaseSetup(s, lookups, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Contains("اختر مخزن الوجهة أولاً.", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreateStockTransferCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void StockTransfers_Create_Success_SendsCommandAndClearsTicket()
    {
        var lookups = TwoWarehouses();
        var item = TestData.AdjustmentCatalogItem(available: 50m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                BaseSetup(s, lookups, item);
                s.Returns<CreateStockTransferCommand, StockTransferDto>(
                    TestData.StockTransferResult(fromWarehouseId: lookups.Warehouses[0].Id, toWarehouseId: lookups.Warehouses[1].Id));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("تم حفظ التحويل ST-100 كمسودة", cut.Find(".form-msg").TextContent));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-empty")));

        sender.Verify(m => m.Send(It.Is<CreateStockTransferCommand>(c =>
            c.FromWarehouseId == lookups.Warehouses[0].Id
            && c.ToWarehouseId == lookups.Warehouses[1].Id
            && c.Items.Count == 1
            && c.Items[0].ItemId == item.ItemId
            && c.Items[0].Quantity == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void StockTransfers_Create_Failure_ShowsServerErrorAndKeepsLines()
    {
        var lookups = TwoWarehouses();
        var item = TestData.AdjustmentCatalogItem(available: 50m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                BaseSetup(s, lookups, item);
                s.Fails<CreateStockTransferCommand, StockTransferDto>("الكمية المطلوبة تتجاوز المتاح.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("الكمية المطلوبة تتجاوز المتاح.", cut.Find(".alert-error").TextContent));
        Assert.NotNull(cut.Find(".ticket-line"));
    }

    [Fact]
    public void StockTransfers_ClientSideExceedsAvailable_ValidatesWithoutSending()
    {
        var item = TestData.AdjustmentCatalogItem(available: 2m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => BaseSetup(s, TwoWarehouses(), item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        cut.Find(".qty-input").Input("5");
        cut.WaitForAssertion(() => Assert.Equal("5", cut.Find(".qty-input").GetAttribute("value")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("إحدى الكميات تتجاوز المتاح", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreateStockTransferCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void StockTransfers_ShipDraft_SendsCommandAndRefreshesLog()
    {
        var draft = TestData.StockTransferLogItem(number: "ST-1", status: StockTransferStatus.Draft);
        var shipped = TestData.StockTransferLogItem(number: "ST-1", status: StockTransferStatus.Sent);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListStockTransfersQuery, List<StockTransferListItemDto>>(new() { draft });
                s.Returns<SendStockTransferCommand, StockTransferDto>(TestData.StockTransferResult(number: "ST-1", status: StockTransferStatus.Sent));
                s.Fails<GetLookupsQuery, LookupsDto>("none");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".table tbody tr")));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "إرسال").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("تم شحن التحويل", cut.Find(".form-msg").TextContent));

        sender.Verify(m => m.Send(It.Is<SendStockTransferCommand>(c => c.Id == draft.Id),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void StockTransfers_ReceiveSent_SendsCommand()
    {
        var sent = TestData.StockTransferLogItem(number: "ST-2", status: StockTransferStatus.Sent);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListStockTransfersQuery, List<StockTransferListItemDto>>(new() { sent });
                s.Returns<ReceiveStockTransferCommand, StockTransferDto>(TestData.StockTransferResult(number: "ST-2", status: StockTransferStatus.Received));
                s.Fails<GetLookupsQuery, LookupsDto>("none");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".table tbody tr")));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "استلام").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("تم استلام التحويل", cut.Find(".form-msg").TextContent));

        sender.Verify(m => m.Send(It.Is<ReceiveStockTransferCommand>(c => c.Id == sent.Id),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void StockTransfers_CancelDraft_SendsCommand()
    {
        var draft = TestData.StockTransferLogItem(number: "ST-3", status: StockTransferStatus.Draft);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListStockTransfersQuery, List<StockTransferListItemDto>>(new() { draft });
                s.Returns<CancelStockTransferCommand, StockTransferDto>(TestData.StockTransferResult(number: "ST-3", status: StockTransferStatus.Cancelled));
                s.Fails<GetLookupsQuery, LookupsDto>("none");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".table tbody tr")));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "إلغاء").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("تم إلغاء التحويل", cut.Find(".form-msg").TextContent));

        sender.Verify(m => m.Send(It.Is<CancelStockTransferCommand>(c => c.Id == draft.Id),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void StockTransfers_ReportLink_IsHiddenWithoutReportsPermission()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, TwoWarehouses()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        Assert.Empty(cut.FindAll("a[href='reports/stock-movements']"));
    }

    [Fact]
    public void StockTransfers_ActionFailure_ShowsServerError()
    {
        var draft = TestData.StockTransferLogItem(number: "ST-4", status: StockTransferStatus.Draft);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListStockTransfersQuery, List<StockTransferListItemDto>>(new() { draft });
                s.Fails<SendStockTransferCommand, StockTransferDto>("الكمية المتاحة غير كافية.");
                s.Fails<GetLookupsQuery, LookupsDto>("none");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.StockTransfers>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".table tbody tr")));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "إرسال").Click();
        cut.WaitForAssertion(() =>
            Assert.Contains("الكمية المتاحة غير كافية.", cut.Find(".alert-error").TextContent));
    }
}
