using AngleSharp.Dom;
using Bunit;
using CleverSys.Application.Features.Auth;
using CleverSys.Application.Features.BaseData;
using CleverSys.Application.Features.Lookups;
using CleverSys.Domain.Enums;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class SettingsTests
{
    /// <summary>
    /// كارت الإعدادات بالعنوان مش بالترتيب: صفحة الإعدادات بتزيد كروت مع كل ميزة جديدة،
    /// والاعتماد على رقم الكارت كان بيخلّي الاختبار يضغط على زرار كارت تاني.
    /// </summary>
    private static IElement Card(IRenderedComponent<CleverSys.App.Components.Pages.Settings> cut, string title) =>
        cut.FindAll(".form-row-card").First(card => card.QuerySelector(".row-title")?.TextContent.Trim() == title);

    /// <summary>
    /// كل إدخال بيتاخد من الشجرة الحالية قبل ما يتحفّز مباشرة: بعد أول @bind الصفحة بتعيد الرسم،
    /// والعنصر القديم بيبقى بدون معالج أحداث (UnknownEventHandlerIdException).
    /// </summary>
    private static Task TypeInto(IRenderedComponent<CleverSys.App.Components.Pages.Settings> cut, string card, int inputIndex, string value) =>
        cut.InvokeAsync(() => Card(cut, card).QuerySelectorAll("input")[inputIndex]
            .TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = value }));

    private static Task ChooseParent(IRenderedComponent<CleverSys.App.Components.Pages.Settings> cut, string card, string value) =>
        cut.InvokeAsync(() => Card(cut, card).QuerySelector("select")!.Change(value));

    private static Task ClickPrimary(IRenderedComponent<CleverSys.App.Components.Pages.Settings> cut, string card) =>
        cut.InvokeAsync(() => Card(cut, card).QuerySelector(".form-actions .btn-primary")!.Click());

    [Fact]
    public async Task Settings_Loading_ShowsWaitingCard()
    {
        var baseData = TestData.BaseData();
        var gate = new TaskCompletionSource<Result<ListBaseDataListDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListBaseDataQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        Assert.Contains("لو رجاءً…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<ListBaseDataListDto>.Success(baseData));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Equal(10, cut.FindAll(".form-row-card").Count);
    }

    [Fact]
    public void Settings_RendersAllSections_WithCountsAndLists()
    {
        var baseData = TestData.BaseData(
            categories: new() { TestData.Category(name: "مواد غذائية", code: "C01") },
            brands: new() { TestData.Lookup("نستله", "BR01") },
            units: new() { TestData.Lookup("قطعة", null) },
            warehouses: new() { TestData.Lookup("المخزن الرئيسي", "WH01") },
            expenseTypes: new() { TestData.ExpenseType(name: "إيجار") },
            areas: new() { TestData.Lookup("الجيزة", "AR01") });
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(baseData));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        cut.WaitForAssertion(() => Assert.Equal(10, cut.FindAll(".form-row-card").Count));

        var categories = Card(cut, "التصنيفات").TextContent;
        Assert.Contains("1 تصنيف", categories);
        Assert.Contains("مواد غذائية", categories);

        var brands = Card(cut, "العلامات التجارية").TextContent;
        Assert.Contains("1 علامة", brands);
        Assert.Contains("نستله", brands);

        Assert.Contains("1 وحدة", Card(cut, "وحدات القياس").TextContent);

        var warehouses = Card(cut, "المخازن").TextContent;
        Assert.Contains("1 مخزن", warehouses);
        Assert.Contains("المخزن الرئيسي", warehouses);

        var expenseTypes = Card(cut, "أنواع المصروفات").TextContent;
        Assert.Contains("1 نوع", expenseTypes);
        Assert.Contains("إيجار", expenseTypes);

        var areas = Card(cut, "المناطق").TextContent;
        Assert.Contains("1 منطقة", areas);
        Assert.Contains("الجيزة", areas);
    }

    [Fact]
    public async Task Settings_AddCategoryWithParent_SendsCommandShowsSuccessAndReloads()
    {
        var root = TestData.Category(name: "أصناف عامة", code: "GEN");
        var baseData = TestData.BaseData(categories: new() { root });
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(baseData)
                         .Returns<CreateCategoryCommand, Guid>(Guid.NewGuid()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        cut.WaitForAssertion(() => Assert.Equal(10, cut.FindAll(".form-row-card").Count));

        await TypeInto(cut, "التصنيفات", 0, "C101");
        await TypeInto(cut, "التصنيفات", 1, "منظفات");
        await ChooseParent(cut, "التصنيفات", root.Id.ToString());
        await ClickPrimary(cut, "التصنيفات");

        cut.WaitForAssertion(() => Assert.Contains("تمت إضافة التصنيف بنجاح.",
            Card(cut, "التصنيفات").QuerySelector(".form-msg.text-ok")!.TextContent));

        sender.Verify(m => m.Send(It.Is<CreateCategoryCommand>(c =>
            c.Code == "C101" && c.Name == "منظفات" && c.ParentId == root.Id), It.IsAny<CancellationToken>()), Times.Once);
        sender.Verify(m => m.Send(It.Is<ListBaseDataQuery>(_ => true), It.IsAny<CancellationToken>()), Times.AtLeast(2));
    }

    [Fact]
    public async Task Settings_AddWarehouseFailure_ShowsServerError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(TestData.BaseData())
                         .Fails<CreateWarehouseCommand, Guid>("كود المخزن مطلوب."));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        cut.WaitForAssertion(() => Assert.Equal(10, cut.FindAll(".form-row-card").Count));

        await TypeInto(cut, "المخازن", 0, string.Empty);
        await TypeInto(cut, "المخازن", 1, "مخزن تجريبي");
        await ClickPrimary(cut, "المخازن");

        cut.WaitForAssertion(() => Assert.Contains("كود المخزن مطلوب.",
            Card(cut, "المخازن").QuerySelector(".form-msg.text-danger")!.TextContent));
    }

    [Fact]
    public void Settings_EmptyBaseData_RendersZeroCounts()
    {
        var empty = TestData.BaseData(
            categories: new List<CategoryItemDto>(),
            brands: new List<LookupOptionDto>(),
            units: new List<LookupOptionDto>(),
            warehouses: new List<LookupOptionDto>(),
            expenseTypes: new List<ExpenseTypeOptionDto>(),
            areas: new List<LookupOptionDto>());
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(empty));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        cut.WaitForAssertion(() => Assert.Equal(10, cut.FindAll(".form-row-card").Count));

        Assert.Contains("0 تصنيف", Card(cut, "التصنيفات").TextContent);
        Assert.Contains("0 علامة", Card(cut, "العلامات التجارية").TextContent);
        Assert.Contains("0 وحدة", Card(cut, "وحدات القياس").TextContent);
        Assert.Contains("0 مخزن", Card(cut, "المخازن").TextContent);
        Assert.Contains("0 نوع", Card(cut, "أنواع المصروفات").TextContent);
        Assert.Contains("0 منطقة", Card(cut, "المناطق").TextContent);
    }

    [Fact]
    public void Settings_Admin_CanChangeOwnPassword()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(TestData.BaseData())
                         .Setup(m => m.Send(It.IsAny<ChangeAdminPasswordCommand>(), It.IsAny<CancellationToken>()))
                         .ReturnsAsync(Result.Success()),
            user: u => u.AuthenticateAs(role: UserRole.Admin));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        // الأدمن بيشوف كارت كلمة المرور زيادة على العشرة العاديين.
        cut.WaitForAssertion(() => Assert.Equal(11, cut.FindAll(".form-row-card").Count));
        cut.FindAll(".admin-password-card input[type=password]")[0].Input("123");
        cut.FindAll(".admin-password-card input[type=password]")[1].Input("new-password");
        cut.FindAll(".admin-password-card input[type=password]")[2].Input("new-password");
        cut.Find(".admin-password-card button").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم تغيير كلمة مرور الأدمن بنجاح.", cut.Markup));
        sender.Verify(m => m.Send(It.Is<ChangeAdminPasswordCommand>(c =>
            c.CurrentPassword == "123" && c.NewPassword == "new-password"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Settings_NonAdmin_DoesNotSeeAdminPasswordCard()
    {
        var (ctx, _, user) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(TestData.BaseData()),
            user: u => u.AuthenticateAs(role: UserRole.Manager));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        cut.WaitForAssertion(() => Assert.Equal(10, cut.FindAll(".form-row-card").Count));
        Assert.Empty(cut.FindAll(".admin-password-card"));
    }
}
