using Bunit;
using CleverSys.Application.Features.BaseData;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class ItemsTests
{
    private static Mock<ISender> WithData(
        Mock<ISender> sender,
        IReadOnlyList<ItemListItemDto> items,
        IReadOnlyList<CategoryCoverDto>? categories = null)
    {
        sender.Returns<ListCategoriesQuery, IReadOnlyList<CategoryCoverDto>>(
            categories ?? new List<CategoryCoverDto>
            {
                TestData.CategoryCover("مواد غذائية", 2),
                TestData.CategoryCover("منظفات", 1),
            });
        sender.Returns<ListItemsQuery, PagedResult<ItemListItemDto>>(TestData.PageOf(items));
        return sender;
    }

    [Fact]
    public async Task Items_InitialLoading_ShowsLoadingState()
    {
        var gate = new TaskCompletionSource<Result<PagedResult<ItemListItemDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListCategoriesQuery, IReadOnlyList<CategoryCoverDto>>(new List<CategoryCoverDto>());
                s.Setup(m => m.Send(It.IsAny<ListItemsQuery>(), It.IsAny<CancellationToken>())).Returns(gate.Task);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-state").TextContent);

        // بنكمل العملية جوه الـ dispatcher وبنفرّغ طابور الرسم بنفسه — من غير أي انتظار بمهلة زمنية.
        await cut.InvokeAsync(() =>
        {
            gate.SetResult(Result<PagedResult<ItemListItemDto>>.Success(TestData.PageOf(new List<ItemListItemDto>())));
            return Task.CompletedTask;
        });

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find(".item-grid"));
    }

    [Fact]
    public void Items_LoadSuccess_RendersCategoryPanelAndItemCards()
    {
        var items = new List<ItemListItemDto>
        {
            TestData.ItemListItem(name: "شامبو", code: "1001"),
            TestData.ItemListItem(name: "صابون", code: "1002", belowDangerLevel: true),
        };
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, items));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();

        Assert.Equal(2, cut.FindAll(".data-card").Count);
        Assert.NotNull(cut.Find(".creator-card"));

        var names = cut.FindAll(".card-name").Select(e => e.TextContent).ToList();
        Assert.Equal(new[] { "شامبو", "صابون" }, names);
        Assert.Equal(new[] { "1001", "1002" }, cut.FindAll(".card-code").Select(e => e.TextContent).ToArray());
        Assert.Equal("20.00", cut.Find(".card-footer .price-badge").TextContent);

        var warns = cut.FindAll(".stock-warn");
        Assert.Single(warns);
        Assert.Equal("منخفض", warns[0].TextContent);

        Assert.Contains("2 عنصر", cut.Find(".work-count").TextContent);

        var catButtons = cut.FindAll("button.cat-item");
        Assert.Equal(3, catButtons.Count);
        Assert.Contains("كل الأصناف", catButtons[0].TextContent);
        Assert.Contains("مواد غذائية", catButtons[1].TextContent);
        Assert.Contains("منظفات", catButtons[2].TextContent);
    }

    [Fact]
    public void Items_EachCardHasEditLinkToItemId()
    {
        var item = TestData.ItemListItem(id: Guid.Parse("11111111-1111-1111-1111-111111111111"));
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new[] { item }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();

        var edit = cut.Find(".data-card .card-footer a.card-edit");
        Assert.Equal("items/11111111-1111-1111-1111-111111111111", edit.GetAttribute("href"));
        Assert.Equal("تعديل الصنف", edit.GetAttribute("title"));
    }

    [Fact]
    public void Items_EmptyItems_ShowsOnlyCreatorCard()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<ItemListItemDto>()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();

        Assert.Equal(0, cut.FindAll(".data-card").Count);
        Assert.NotNull(cut.Find(".creator-card"));
        Assert.Contains("0 عنصر", cut.Find(".work-count").TextContent);
    }

    [Fact]
    public void Items_SelectCategory_SendsCategoryIdAndMarksActive()
    {
        var cat = TestData.CategoryCover("مواد غذائية", 3);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => WithData(s, new List<ItemListItemDto> { TestData.ItemListItem() }, new List<CategoryCoverDto> { cat }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();

        cut.FindAll("button.cat-item")[1].Click();

        sender.Verify(
            m => m.Send(It.Is<ListItemsQuery>(q => q.CategoryId == cat.Id), It.IsAny<CancellationToken>()),
            Times.Once);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("button.cat-item.cat-active")));
        Assert.Contains("مواد غذائية", cut.Find("button.cat-item.cat-active").TextContent);
    }

    [Fact]
    public void Items_SearchEnter_SendsSearchTerm()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, new List<ItemListItemDto> { TestData.ItemListItem() }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();

        cut.Find("input.toolbar-search-input").Input("شامبو");
        cut.Find("input.toolbar-search-input")
           .KeyUp(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        sender.Verify(
            m => m.Send(It.Is<ListItemsQuery>(q => q.Search == "شامبو"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void Items_PrintLabel_OpensPreviewWithItemBarcode()
    {
        var itemId = Guid.NewGuid();
        var item = TestData.ItemListItem(id: itemId);
        var template = TestData.LabelTemplate();
        var preview = new BarcodePrintPreviewDto(
            itemId,
            "Item",
            item.PrimaryBarcode!,
            template,
            1,
            "data:image/svg+xml,%3Csvg%3E%3Crect/%3E%3C/svg%3E");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                WithData(s, new List<ItemListItemDto> { item });
                s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(new[] { template });
                s.Returns<GetBarcodePrintPreviewQuery, BarcodePrintPreviewDto>(preview);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();

        cut.Find(".card-print").Click();

        // رَナー الـCI بطيء في أول رسم؛ المهلة الافتراضية (ثانية) مش كفاية.
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".barcode-preview img")), TimeSpan.FromSeconds(15));
        var query = sender.Invocations
            .Select(i => i.Arguments[0])
            .OfType<GetBarcodePrintPreviewQuery>()
            .Single();
        Assert.Equal(itemId, query.EntityId);
        Assert.Equal("62910", query.BarcodeValue);
    }

    [Fact]
    public void Items_LoadFailure_ShowsErrorMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListCategoriesQuery, IReadOnlyList<CategoryCoverDto>>(new List<CategoryCoverDto>());
                s.Fails<ListItemsQuery, PagedResult<ItemListItemDto>>("فشل التحميل");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();

        Assert.Contains("فشل التحميل", cut.Find(".inline-msg.error").TextContent);
    }

    [Fact]
    public void Items_QueryThrows_ShowsGenericErrorMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListCategoriesQuery, IReadOnlyList<CategoryCoverDto>>(new List<CategoryCoverDto>());
                s.Setup(m => m.Send(It.IsAny<ListItemsQuery>(), It.IsAny<CancellationToken>()))
                 .ThrowsAsync(new InvalidOperationException("db down"));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Items>();

        Assert.Contains("حدث خطأ أثناء التحميل: db down", cut.Find(".inline-msg.error").TextContent);
    }
}
