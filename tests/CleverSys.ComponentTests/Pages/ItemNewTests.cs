using Bunit;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Lookups;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class ItemNewTests
{
    private static void WithLookups(Mock<ISender> sender) =>
        sender.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());

    private static void FillRequired(Bunit.IRenderedComponent<CleverSys.App.Components.Pages.ItemNew> cut, Guid baseUnitId)
    {
        cut.Find("#item-code").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "1001" });
        cut.Find("#item-name").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "شامبو" });
        cut.Find("#sell-price").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "25" });
        var baseUnit = cut.FindAll(".form-row-card")[1].QuerySelectorAll("select.form-control").First();
        baseUnit.Change(baseUnitId.ToString());
    }

    [Fact]
    public async Task ItemNew_InitialLoading_ShowsNoFormUntilLookupsLoad()
    {
        var gate = new TaskCompletionSource<Result<LookupsDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<GetLookupsQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        Assert.Equal(0, cut.FindAll(".form-row-card").Count);

        gate.SetResult(Result<LookupsDto>.Success(TestData.Lookups()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find(".form-row-card"));
    }

    [Fact]
    public void ItemNew_GateFailure_ShowsErrorAndNoForm()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetLookupsQuery, LookupsDto>("down"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        Assert.Contains("تعذّر تحميل بيانات القوائم. تأكد أن الخادم يعمل.", cut.Find(".inline-msg.error").TextContent);
        Assert.Equal(0, cut.FindAll(".form-row-card").Count);
    }

    [Fact]
    public void ItemNew_InitialRender_ShowsAllFiveSections()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        Assert.Equal(5, cut.FindAll(".form-row-card").Count);
        Assert.Contains("البيانات الأساسية", cut.Markup);
        Assert.Contains("الوحدة الأساسية", cut.Markup);
        Assert.Contains("الباركودات", cut.Markup);
        Assert.Contains("وحدات إضافية", cut.Markup);
        Assert.Contains("رصيد افتتاحي", cut.Markup);
        Assert.Contains("حفظ الصنف", cut.Find(".actions-row").TextContent);
    }

    [Fact]
    public void ItemNew_MissingCodeAndName_ShowsValidationErrorAndSendsNothing()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        cut.Find("#item-name").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "شامبو" });
        cut.Find(".actions-row button").Click();

        Assert.Contains("كود الصنف واسم الصنف مطلوبان.", cut.Find(".inline-msg.error").TextContent);
        sender.Verify(m => m.Send(It.IsAny<CreateItemCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ItemNew_MissingBaseUnit_ShowsValidationError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        cut.Find("#item-code").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "1001" });
        cut.Find("#item-name").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "شامبو" });
        cut.Find("#sell-price").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "25" });
        cut.Find(".actions-row button").Click();

        Assert.Contains("يجب اختيار الوحدة الأساسية.", cut.Find(".inline-msg.error").TextContent);
        sender.Verify(m => m.Send(It.IsAny<CreateItemCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ItemNew_NegativeSellPrice_ShowsValidationError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        cut.Find("#item-code").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "1001" });
        cut.Find("#item-name").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "شامبو" });
        cut.Find("#sell-price").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "-5" });
        cut.Find(".actions-row button").Click();

        Assert.Contains("سعر البيع لا يمكن أن يكون سالباً.", cut.Find(".inline-msg.error").TextContent);
        sender.Verify(m => m.Send(It.IsAny<CreateItemCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ItemNew_SaveSuccess_SendsCommandShowsSuccessAndClearsForm()
    {
        var unitId = TestData.Lookups().Units[0].Id;
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => { WithLookups(s); s.Returns<CreateItemCommand, ItemDto>(TestData.Item()); });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        FillRequired(cut, unitId);
        cut.Find(".actions-row button").Click();

        sender.Verify(
            m => m.Send(It.Is<CreateItemCommand>(c =>
                    c.Code == "1001"
                    && c.Name == "شامبو"
                    && c.Units.Count == 1
                    && c.Units[0].UnitOfMeasureId == unitId
                    && c.Units[0].ConversionFactor == 1
                    && c.Barcodes.Count == 0),
                It.IsAny<CancellationToken>()),
            Times.Once);

        cut.WaitForAssertion(() => Assert.Contains("تم حفظ الصنف بنجاح", cut.Find(".inline-msg.ok").TextContent));
        Assert.Equal(string.Empty, cut.Find("#item-code").GetAttribute("value"));
        Assert.Equal(string.Empty, cut.Find("#item-name").GetAttribute("value"));
    }

    [Fact]
    public void ItemNew_SaveFailure_ShowsServerError()
    {
        var unitId = TestData.Lookups().Units[0].Id;
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                WithLookups(s);
                s.Fails<CreateItemCommand, ItemDto>("كود الصنف مسجّل مسبقاً.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        FillRequired(cut, unitId);
        cut.Find(".actions-row button").Click();

        cut.WaitForAssertion(() => Assert.Contains("كود الصنف مسجّل مسبقاً.", cut.Find(".inline-msg.error").TextContent));
    }

    [Fact]
    public void ItemNew_AddExtraUnitAndStockRows_AddsSections()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        var unitsSection = cut.FindAll(".form-row-card")[3];
        var stocksSection = cut.FindAll(".form-row-card")[4];
        Assert.Equal(0, unitsSection.QuerySelectorAll("select").Length);
        Assert.Equal(0, stocksSection.QuerySelectorAll("select").Length);

        cut.Find("button[title=\"إضافة وحدة\"]").Click();
        cut.Find("button[title=\"إضافة رصيد\"]").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(1, cut.FindAll(".form-row-card")[3].QuerySelectorAll("select").Length);
            Assert.Equal(1, cut.FindAll(".form-row-card")[4].QuerySelectorAll("select").Length);
        });

        cut.FindAll(".form-row-card")[3].QuerySelectorAll("button[title=\"إزالة\"]").First().Click();

        cut.WaitForAssertion(() =>
            Assert.Equal(0, cut.FindAll(".form-row-card")[3].QuerySelectorAll("select").Length));
    }

    [Fact]
    public async Task ItemNew_SaveWhileBusy_ShowsSavingState()
    {
        var unitId = TestData.Lookups().Units[0].Id;
        var gate = new TaskCompletionSource<Result<ItemDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                WithLookups(s);
                s.Setup(m => m.Send(It.IsAny<CreateItemCommand>(), It.IsAny<CancellationToken>())).Returns(gate.Task);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        FillRequired(cut, unitId);
        cut.Find(".actions-row button").Click();

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Equal("جارِ الحفظ…", cut.Find(".actions-row button").TextContent);
        Assert.NotNull(cut.Find(".actions-row button").GetAttribute("disabled"));

        gate.SetResult(Result<ItemDto>.Success(TestData.Item()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Null(cut.Find(".actions-row button").GetAttribute("disabled"));
    }

    [Fact]
    public void ItemNew_SaveWithBarcodeGrid_SendsPrimaryVariantRows()
    {
        var unitId = TestData.Lookups().Units[0].Id;
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => { WithLookups(s); s.Returns<CreateItemCommand, ItemDto>(TestData.Item()); });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        FillRequired(cut, unitId);

        cut.Find("button[title=\"إضافة باركود\"]").Click();
        var section = () => cut.FindAll(".form-row-card")[2];
        section().QuerySelectorAll(".barcode-scan-input")[0].Input("6291001234567");
        section().QuerySelectorAll("input[data-ignore-barcode=\"true\"]")[0].Input("نكهة فراولة");
        section().QuerySelectorAll(".primary-toggle input")[0].TriggerEvent("onchange", new Microsoft.AspNetCore.Components.ChangeEventArgs());

        cut.Find(".actions-row button").Click();

        sender.Verify(
            m => m.Send(It.Is<CreateItemCommand>(c =>
                    c.Barcodes.Count == 1
                    && c.Barcodes[0].Barcode == "6291001234567"
                    && c.Barcodes[0].IsPrimary
                    && c.Barcodes[0].Description == "نكهة فراولة"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void ItemNew_PrimaryToggle_OnlyOnePrimaryBarcodeAtATime()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        cut.Find("button[title=\"إضافة باركود\"]").Click();
        cut.Find("button[title=\"إضافة باركود\"]").Click();

        var radios = cut.FindAll(".barcode-scan-input");
        var radios1 = cut.FindAll(".form-row-card")[2].QuerySelectorAll(".primary-toggle input");
        Assert.Equal(2, radios1.Count);

        radios1[0].TriggerEvent("onchange", new Microsoft.AspNetCore.Components.ChangeEventArgs());
        cut.WaitForAssertion(() =>
        {
            var first = cut.FindAll(".form-row-card")[2].QuerySelectorAll(".primary-toggle input");
            Assert.NotNull(first[0].GetAttribute("checked"));
            Assert.Null(first[1].GetAttribute("checked"));
        });

        cut.FindAll(".form-row-card")[2].QuerySelectorAll(".primary-toggle input")[1].TriggerEvent("onchange", new Microsoft.AspNetCore.Components.ChangeEventArgs());
        cut.WaitForAssertion(() =>
        {
            var second = cut.FindAll(".form-row-card")[2].QuerySelectorAll(".primary-toggle input");
            Assert.Null(second[0].GetAttribute("checked"));
            Assert.NotNull(second[1].GetAttribute("checked"));
        });
    }

    [Fact]
    public async Task ItemNew_ScanCapture_AddsFilledRowAndFreshEmptyRow()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();

        await ctx.BarcodeScanner().Raise("6291001234567");

        cut.WaitForAssertion(() =>
        {
            var rows = cut.FindAll(".barcode-scan-input");
            Assert.Equal(2, rows.Count);
            Assert.Equal("6291001234567", rows[0].GetAttribute("value"));
            Assert.Equal(string.Empty, rows[1].GetAttribute("value"));
        });
    }

    [Fact]
    public async Task ItemNew_ScanCapture_ContinuousScansFillRowByRow()
    {
        var (ctx, _, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemNew>();
        var scanner = ctx.BarcodeScanner();

        await cut.InvokeAsync(async () =>
        {
            await scanner.Raise("6291001234567");
            await scanner.Raise("6291007654321");
        });

        cut.WaitForAssertion(() =>
        {
            var rows = cut.FindAll(".barcode-scan-input");
            Assert.Equal(3, rows.Count);
            Assert.Equal("6291001234567", rows[0].GetAttribute("value"));
            Assert.Equal("6291007654321", rows[1].GetAttribute("value"));
            Assert.Equal(string.Empty, rows[2].GetAttribute("value"));
        });
    }
}
