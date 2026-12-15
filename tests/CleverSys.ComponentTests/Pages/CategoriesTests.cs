using Bunit;
using CleverSys.Application.Features.BaseData;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class CategoriesTests
{
    private static (CategoryItemDto main, CategoryItemDto sub) SampleTree()
    {
        var main = TestData.Category(name: "مواد غذائية", code: "C01");
        var sub = TestData.Category(name: "ألبان", code: "C02", parentId: main.Id);
        return (main, sub);
    }

    [Fact]
    public async Task Categories_InitialLoading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<ListBaseDataListDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListBaseDataQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Categories>();

        Assert.Contains("لو رجاءً…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<ListBaseDataListDto>.Success(TestData.BaseData()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find(".mini-grid"));
    }

    [Fact]
    public void Categories_LoadSuccess_ShowsMainAndSubCategories()
    {
        var (main, sub) = SampleTree();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(
                TestData.BaseData(categories: new() { main, sub })));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Categories>();

        var mini = cut.FindAll(".mini-item");
        Assert.Single(mini);

        var miniTitle = mini[0].QuerySelector(".mini-title")!.TextContent;
        Assert.Contains("مواد غذائية", miniTitle);
        Assert.Contains("C01", miniTitle);

        var subTitle = mini[0].QuerySelector(".mini-sub")!.TextContent;
        Assert.Contains("ألبان", subTitle);
        Assert.Contains("C02", subTitle);

        Assert.Contains("2 تصنيف", cut.FindAll(".row-head .row-desc")[1].TextContent);
    }

    [Fact]
    public void Categories_EmptyCategories_ShowsEmptyMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(
                TestData.BaseData(categories: new())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Categories>();

        Assert.Contains("لا توجد تصنيفات بعد — أضف تصنيفًا رئيسيًا أولاً.", cut.Find(".empty-card").TextContent);
        Assert.Equal(0, cut.FindAll(".mini-item").Count);
    }

    [Fact]
    public void Categories_LoadFailure_ShowsAlertError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListBaseDataQuery, ListBaseDataListDto>("فشل تحميل القوائم"));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Categories>();

        Assert.Contains("فشل تحميل القوائم", cut.Find(".alert-error").TextContent);
    }

    [Fact]
    public void Categories_AddMainCategory_SendsCommandAndReloads()
    {
        var (main, sub) = SampleTree();
        var baseData = TestData.BaseData(categories: new() { main, sub });
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListBaseDataQuery, ListBaseDataListDto>(baseData);
                s.Returns<CreateCategoryCommand, Guid>(Guid.NewGuid());
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Categories>();

        cut.Find("input[placeholder=\"مثال: C001\"]").Input("C10");
        cut.Find("input[placeholder=\"مثال: مواد غذائية\"]").Input("مشروبات");
        cut.Find(".form-actions button").Click();

        sender.Verify(
            m => m.Send(It.Is<CreateCategoryCommand>(c => c.Code == "C10" && c.Name == "مشروبات" && c.ParentId == null),
                It.IsAny<CancellationToken>()),
            Times.Once);
        Assert.Contains("تمت إضافة التصنيف بنجاح.", cut.Find(".form-msg.text-ok").TextContent);
        sender.Verify(m => m.Send(It.IsAny<ListBaseDataQuery>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        Assert.Equal(string.Empty, cut.Find("input[placeholder=\"مثال: C001\"]").GetAttribute("value"));
        Assert.Equal(string.Empty, cut.Find("input[placeholder=\"مثال: مواد غذائية\"]").GetAttribute("value"));
    }

    [Fact]
    public void Categories_AddSubCategory_SendsParentId()
    {
        var (main, sub) = SampleTree();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListBaseDataQuery, ListBaseDataListDto>(TestData.BaseData(categories: new() { main, sub }));
                s.Returns<CreateCategoryCommand, Guid>(Guid.NewGuid());
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Categories>();

        cut.Find("input[placeholder=\"مثال: C001\"]").Input("C03");
        cut.Find("input[placeholder=\"مثال: مواد غذائية\"]").Input("جبن");
        cut.Find("select.form-control").Change(main.Id.ToString());
        cut.Find(".form-actions button").Click();

        sender.Verify(
            m => m.Send(It.Is<CreateCategoryCommand>(c => c.Code == "C03" && c.Name == "جبن" && c.ParentId == main.Id),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void Categories_AddFailure_ShowsDangerMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListBaseDataQuery, ListBaseDataListDto>(TestData.BaseData());
                s.Fails<CreateCategoryCommand, Guid>("كود التصنيف «C01» مسجّل مسبقاً.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Categories>();

        cut.Find("input[placeholder=\"مثال: C001\"]").Input("C01");
        cut.Find("input[placeholder=\"مثال: مواد غذائية\"]").Input("موجود");
        cut.Find(".form-actions button").Click();

        Assert.Contains("كود التصنيف «C01» مسجّل مسبقاً.", cut.Find(".form-msg.text-danger").TextContent);
    }

    [Fact]
    public async Task Categories_AddWhileBusy_DisablesButtonAndShowsProgress()
    {
        var gate = new TaskCompletionSource<Result<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListBaseDataQuery, ListBaseDataListDto>(TestData.BaseData());
                s.Setup(m => m.Send(It.IsAny<CreateCategoryCommand>(), It.IsAny<CancellationToken>()))
                 .Returns(gate.Task);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Categories>();

        cut.Find("input[placeholder=\"مثال: C001\"]").Input("C10");
        cut.Find("input[placeholder=\"مثال: مواد غذائية\"]").Input("مشروبات");
        cut.Find(".form-actions button").Click();

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Equal("…", cut.Find(".form-actions button").TextContent);
        Assert.NotNull(cut.Find(".form-actions button").GetAttribute("disabled"));

        gate.SetResult(Result<Guid>.Success(Guid.NewGuid()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Contains("تمت إضافة التصنيف بنجاح.", cut.Markup);
        Assert.Null(cut.Find(".form-actions button").GetAttribute("disabled"));
    }
}
