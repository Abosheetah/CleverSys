using Bunit;
using CleverSys.Application.Features.Customers;
using CleverSys.Application.Features.Lookups;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class CustomerNewTests
{
    private static void WithLookups(Mock<ISender> sender) =>
        sender.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());

    [Fact]
    public void CustomerNew_InitialLoad_PopulatesCurrencyAndAreaSelects()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CustomerNew>();

        var selects = cut.FindAll("select.form-control");
        Assert.Equal(3, selects.Count);

        var currencySelect = selects[1];
        Assert.Contains("جنيه مصري", currencySelect.TextContent);
        var areaSelect = selects[2];
        Assert.Contains("الجيزة", areaSelect.TextContent);
    }

    [Fact]
    public void CustomerNew_MissingRequiredFields_ShowsValidationErrorAndSendsNothing()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: WithLookups);
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CustomerNew>();

        cut.Find("input[placeholder=\"مثال: أحمد\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "أحمد" });
        cut.Find(".form-actions button").Click();

        Assert.Contains("الكود واسم الشركة والاسم مطلوبون.", cut.Find(".form-msg.text-danger").TextContent);
        sender.Verify(m => m.Send(It.IsAny<CreateCustomerCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void CustomerNew_SaveSuccess_SendsCommandAndNavigatesToList()
    {
        var currencyId = TestData.Lookups().Currencies[0].Id;
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                WithLookups(s);
                s.Returns<CreateCustomerCommand, CustomerDto>(TestData.CustomerDto());
            });
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CustomerNew>();

        cut.Find("input[placeholder=\"مثال: C001\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "C001" });
        cut.Find("input[placeholder=\"مثال: شركة النور\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "شركة النور" });
        cut.Find("input[placeholder=\"مثال: أحمد\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "أحمد" });
        cut.Find("input[placeholder=\"مثال: 01000000000\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "01000000000" });
        cut.FindAll("select.form-control")[1].Change(currencyId.ToString());
        cut.Find(".form-actions button").Click();

        sender.Verify(m => m.Send(It.Is<CreateCustomerCommand>(c =>
                c.Code == "C001"
                && c.CompanyName == "شركة النور"
                && c.Name == "أحمد"
                && c.CustomerType == CustomerType.Retail
                && c.Contact!.Mobile == "01000000000"
                && c.CurrencyId == currencyId),
            It.IsAny<CancellationToken>()), Times.Once);

        Assert.Equal("http://localhost/customers", nav.Uri);
    }

    [Fact]
    public void CustomerNew_SaveFailure_ShowsServerErrorAndStaysOnPage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                WithLookups(s);
                s.Fails<CreateCustomerCommand, CustomerDto>("كود العميل مسجّل مسبقاً.");
            });
        var nav = ctx.Navigation();
        var initial = nav.Uri;
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CustomerNew>();

        cut.Find("input[placeholder=\"مثال: C001\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "C001" });
        cut.Find("input[placeholder=\"مثال: شركة النور\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "شركة النور" });
        cut.Find("input[placeholder=\"مثال: أحمد\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "أحمد" });
        cut.Find(".form-actions button").Click();

        Assert.Contains("كود العميل مسجّل مسبقاً.", cut.Find(".form-msg.text-danger").TextContent);
        Assert.Equal(initial, nav.Uri);
    }

    [Fact]
    public async Task CustomerNew_SaveWhileBusy_ShowsSavingState()
    {
        var gate = new TaskCompletionSource<Result<CustomerDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                WithLookups(s);
                s.Setup(m => m.Send(It.IsAny<CreateCustomerCommand>(), It.IsAny<CancellationToken>())).Returns(gate.Task);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.CustomerNew>();

        cut.Find("input[placeholder=\"مثال: C001\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "C001" });
        cut.Find("input[placeholder=\"مثال: شركة النور\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "شركة النور" });
        cut.Find("input[placeholder=\"مثال: أحمد\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "أحمد" });
        cut.Find(".form-actions button").Click();

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Equal("جارٍ الحفظ…", cut.Find(".form-actions button").TextContent);
        Assert.NotNull(cut.Find(".form-actions button").GetAttribute("disabled"));

        gate.SetResult(Result<CustomerDto>.Success(TestData.CustomerDto()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Null(cut.Find(".form-actions button").GetAttribute("disabled"));
    }
}
