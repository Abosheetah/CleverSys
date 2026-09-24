using Bunit;
using CleverSys.Application.Features.Auth;
using CleverSys.App.Services;
using CleverSys.Application.Features.BaseData;
using CleverSys.Application.Features.Lookups;
using CleverSys.Domain.Enums;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.ComponentTests.Pages;

public class SettingsTests
{
    [Fact]
    public void Settings_Loading_ShowsWaitingCard()
    {
        var baseData = TestData.BaseData();
        var gate = new TaskCompletionSource<Result<ListBaseDataListDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListBaseDataQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        Assert.Contains("لو رجاءً…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<ListBaseDataListDto>.Success(baseData));
        cut.WaitForAssertion(() => Assert.Equal(9, cut.FindAll(".form-row-card").Count));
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

        cut.WaitForAssertion(() => Assert.Equal(9, cut.FindAll(".form-row-card").Count));

        var bodies = cut.FindAll(".form-row-card");
        Assert.Contains("1 تصنيف", bodies[0].TextContent);
        Assert.Contains("مواد غذائية", bodies[0].TextContent);
        Assert.Contains("1 علامة", bodies[1].TextContent);
        Assert.Contains("نستله", bodies[1].TextContent);
        Assert.Contains("1 وحدة", bodies[2].TextContent);
        Assert.Contains("1 مخزن", bodies[3].TextContent);
        Assert.Contains("المخزن الرئيسي", bodies[3].TextContent);
        Assert.Contains("1 نوع", bodies[4].TextContent);
        Assert.Contains("إيجار", bodies[4].TextContent);
        Assert.Contains("1 منطقة", bodies[8].TextContent);
        Assert.Contains("الجيزة", bodies[8].TextContent);
    }

    [Fact]
    public void Settings_AddCategoryWithParent_SendsCommandShowsSuccessAndReloads()
    {
        var root = TestData.Category(name: "أصناف عامة", code: "GEN");
        var baseData = TestData.BaseData(categories: new() { root });
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(baseData)
                         .Returns<CreateCategoryCommand, Guid>(Guid.NewGuid()));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        cut.WaitForAssertion(() => Assert.Equal(9, cut.FindAll(".form-row-card").Count));

        cut.FindAll(".form-row-card input")[0].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "C101" });
        cut.FindAll(".form-row-card input")[1].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "منظفات" });
        cut.FindAll(".form-row-card select")[0].Change(root.Id.ToString());
        cut.FindAll(".form-actions .btn-primary")[0].Click();

        cut.WaitForAssertion(() => Assert.Contains("تمت إضافة التصنيف بنجاح.",
            cut.FindAll(".form-row-card")[0].QuerySelector(".form-msg.text-ok")!.TextContent));

        sender.Verify(m => m.Send(It.Is<CreateCategoryCommand>(c =>
            c.Code == "C101" && c.Name == "منظفات" && c.ParentId == root.Id), It.IsAny<CancellationToken>()), Times.Once);
        sender.Verify(m => m.Send(It.Is<ListBaseDataQuery>(_ => true), It.IsAny<CancellationToken>()), Times.AtLeast(2));
    }

    [Fact]
    public void Settings_AddWarehouseFailure_ShowsServerError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(TestData.BaseData())
                         .Fails<CreateWarehouseCommand, Guid>("كود المخزن مطلوب."));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        cut.WaitForAssertion(() => Assert.Equal(9, cut.FindAll(".form-row-card").Count));

        cut.FindAll(".form-row-card input")[7].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "" });
        cut.FindAll(".form-row-card input")[8].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "مخزن تجريبي" });
        cut.FindAll(".form-actions .btn-primary")[3].Click();

        cut.WaitForAssertion(() => Assert.Contains("كود المخزن مطلوب.",
            cut.FindAll(".form-row-card")[3].QuerySelector(".form-msg.text-danger")!.TextContent));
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

        cut.WaitForAssertion(() => Assert.Equal(9, cut.FindAll(".form-row-card").Count));
        var bodies = cut.FindAll(".form-row-card");
        Assert.Contains("0 تصنيف", bodies[0].TextContent);
        Assert.Contains("0 علامة", bodies[1].TextContent);
        Assert.Contains("0 وحدة", bodies[2].TextContent);
        Assert.Contains("0 مخزن", bodies[3].TextContent);
        Assert.Contains("0 نوع", bodies[4].TextContent);
        Assert.Contains("0 منطقة", bodies[8].TextContent);
    }

    [Fact]
    public void Settings_Admin_CanChangeOwnPasswordAndStoresItForAutoLogin()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(TestData.BaseData())
                         .Setup(m => m.Send(It.IsAny<ChangeAdminPasswordCommand>(), It.IsAny<CancellationToken>()))
                         .ReturnsAsync(Result.Success()),
            user: u => u.AuthenticateAs(role: UserRole.Admin));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        cut.WaitForAssertion(() => Assert.Equal(10, cut.FindAll(".form-row-card").Count));
        cut.FindAll(".admin-password-card input[type=password]")[0].Input("123");
        cut.FindAll(".admin-password-card input[type=password]")[1].Input("new-password");
        cut.FindAll(".admin-password-card input[type=password]")[2].Input("new-password");
        cut.Find(".admin-password-card button").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم تغيير كلمة مرور الأدمن بنجاح.", cut.Markup));
        sender.Verify(m => m.Send(It.Is<ChangeAdminPasswordCommand>(c =>
            c.CurrentPassword == "123" && c.NewPassword == "new-password"), It.IsAny<CancellationToken>()), Times.Once);
        var store = (ComponentTestFactory.FakeAdminCredentialStore)ctx.Services.GetRequiredService<IAdminCredentialStore>();
        Assert.Equal("new-password", store.Password);
    }

    [Fact]
    public void Settings_NonAdmin_DoesNotSeeAdminPasswordCard()
    {
        var (ctx, _, user) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListBaseDataQuery, ListBaseDataListDto>(TestData.BaseData()),
            user: u => u.AuthenticateAs(role: UserRole.Manager));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Settings>();

        cut.WaitForAssertion(() => Assert.Equal(9, cut.FindAll(".form-row-card").Count));
        Assert.Empty(cut.FindAll(".admin-password-card"));
    }
}