using Bunit;
using CleverSys.Application.Features.Lookups;
using CleverSys.Application.Features.Suppliers;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class SupplierNewTests
{
    private static void WithLookups(Mock<ISender> sender) =>
        sender.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());

    [Fact]
    public void SupplierNew_SaveSuccess_SendsCommandAndNavigatesToList()
    {
        var currencyId = TestData.Lookups().Currencies[0].Id;
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                WithLookups(s);
                s.Returns<CreateSupplierCommand, SupplierDto>(TestData.SupplierDto());
            });
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.SupplierNew>();

        cut.Find("input[placeholder=\"مثال: S001\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "S001" });
        cut.Find("input[placeholder=\"مثال: شركة النور\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "الهدى التجارية" });
        cut.Find("input[placeholder=\"مثال: أحمد\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "مؤسسة الهدى" });
        cut.Find("input[placeholder=\"مثال: 01000000000\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "0201234567" });
        cut.FindAll("select.form-control")[1].Change(currencyId.ToString());
        cut.Find(".form-actions button").Click();

        sender.Verify(m => m.Send(It.Is<CreateSupplierCommand>(c =>
                c.Code == "S001"
                && c.CompanyName == "الهدى التجارية"
                && c.Name == "مؤسسة الهدى"
                && c.SupplierType == SupplierType.Local
                && c.Contact!.Mobile == "0201234567"
                && c.CurrencyId == currencyId),
            It.IsAny<CancellationToken>()), Times.Once);

        Assert.Equal("http://localhost/suppliers", nav.Uri);
    }

    [Fact]
    public void SupplierNew_MissingRequiredFields_ShowsValidationErrorAndSendsNothing()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.SupplierNew>();

        cut.Find("input[placeholder=\"مثال: أحمد\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "أحمد" });
        cut.Find(".form-actions button").Click();

        Assert.Contains("الكود واسم الشركة والاسم مطلوبون.", cut.Find(".form-msg.text-danger").TextContent);
        sender.Verify(m => m.Send(It.IsAny<CreateSupplierCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void SupplierNew_SaveFailure_ShowsServerErrorAndStaysOnPage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                WithLookups(s);
                s.Fails<CreateSupplierCommand, SupplierDto>("كود المورد مسجّل مسبقاً.");
            });
        var nav = ctx.Navigation();
        var initial = nav.Uri;
        using var cut = ctx.Render<CleverSys.App.Components.Pages.SupplierNew>();

        cut.Find("input[placeholder=\"مثال: S001\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "S001" });
        cut.Find("input[placeholder=\"مثال: شركة النور\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "الهدى التجارية" });
        cut.Find("input[placeholder=\"مثال: أحمد\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "مؤسسة الهدى" });
        cut.Find(".form-actions button").Click();

        Assert.Contains("كود المورد مسجّل مسبقاً.", cut.Find(".form-msg.text-danger").TextContent);
        Assert.Equal(initial, nav.Uri);
    }

    [Fact]
    public async Task SupplierNew_SaveWhileBusy_ShowsSavingState()
    {
        var gate = new TaskCompletionSource<Result<SupplierDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                WithLookups(s);
                s.Setup(m => m.Send(It.IsAny<CreateSupplierCommand>(), It.IsAny<CancellationToken>())).Returns(gate.Task);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.SupplierNew>();

        cut.Find("input[placeholder=\"مثال: S001\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "S001" });
        cut.Find("input[placeholder=\"مثال: شركة النور\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "الهدى التجارية" });
        cut.Find("input[placeholder=\"مثال: أحمد\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "مؤسسة الهدى" });
        cut.Find(".form-actions button").Click();

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Equal("جارٍ الحفظ…", cut.Find(".form-actions button").TextContent);
        Assert.NotNull(cut.Find(".form-actions button").GetAttribute("disabled"));

        gate.SetResult(Result<SupplierDto>.Success(TestData.SupplierDto()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Null(cut.Find(".form-actions button").GetAttribute("disabled"));
    }
}
