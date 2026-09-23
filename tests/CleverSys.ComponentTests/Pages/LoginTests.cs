using Bunit;
using CleverSys.Application.Features.Auth;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class LoginTests
{
    [Fact]
    public void Login_InitialRender_ShowsEmptyFormAndEnabledLoginButton()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        Assert.Equal(2, cut.FindAll("input.form-control").Count);
        Assert.Equal("images/cleversys-logo.png", cut.Find("img.logo-lg").GetAttribute("src"));
        var button = cut.Find("button.btn");
        Assert.Contains("btn-primary", button.GetAttribute("class"));
        Assert.Null(button.GetAttribute("disabled"));
        Assert.Contains("admin / admin123", cut.Markup);
    }

    [Fact]
    public void Login_SuccessfulLogin_SendsCommandAndNavigatesHome()
    {
        var session = new SessionDto(Guid.NewGuid(), "admin", "Admin", UserRole.Admin, (long)SystemPermission.All);
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Returns<LoginCommand, SessionDto>(session));
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.Find(".field input").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "admin" });
        cut.Find("input[type=password]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "admin123" });
        cut.Find("button.btn").Click();

        sender.Verify(
            m => m.Send(It.Is<LoginCommand>(c => c.Username == "admin" && c.Password == "admin123"),
                It.IsAny<CancellationToken>()),
            Times.Once);
        Assert.Equal("http://localhost/", nav.Uri);
    }

    [Fact]
    public void Login_FailedLogin_ShowsServerErrorAndStaysOnPage()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Fails<LoginCommand, SessionDto>("اسم المستخدم أو كلمة المرور غير صحيحة."));
        var nav = ctx.Navigation();
        var initialUri = nav.Uri;
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.Find(".field input").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "admin" });
        cut.Find("input[type=password]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "wrong" });
        cut.Find("button.btn").Click();

        Assert.Contains("اسم المستخدم أو كلمة المرور غير صحيحة.", cut.Find(".alert-error").TextContent);
        Assert.Equal(initialUri, nav.Uri);
    }

    [Fact]
    public void Login_PressingEnter_TriggersLogin()
    {
        var session = new SessionDto(Guid.NewGuid(), "admin", "Admin", UserRole.Admin, (long)SystemPermission.All);
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Returns<LoginCommand, SessionDto>(session));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.Find(".field input").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "admin" });
        cut.Find("input[type=password]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "admin123" });
        cut.Find("input[type=password]")
           .KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        sender.Verify(
            m => m.Send(It.Is<LoginCommand>(c => c.Username == "admin" && c.Password == "admin123"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void Login_BusyWhileSubmitting_ShowsPendingTextAndDisablesButton()
    {
        var delayGate = new TaskCompletionSource<Result<SessionDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()))
                          .Returns(delayGate.Task));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();
        cut.Find(".field input").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "admin" });
        cut.Find("input[type=password]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "admin123" });

        cut.Find("button.btn").Click();
        cut.WaitForAssertion(() => Assert.Contains("جارٍ الدخول…", cut.Find("button.btn").TextContent));
        Assert.NotNull(cut.Find("button.btn").GetAttribute("disabled"));

        delayGate.SetResult(Result<SessionDto>.Success(new SessionDto(Guid.NewGuid(), "admin", "Admin", UserRole.Admin, (long)SystemPermission.All)));
        cut.WaitForAssertion(() => Assert.Null(cut.Find("button.btn").GetAttribute("disabled")));
    }

    [Fact]
    public void Login_AlreadyAuthenticated_NavigatesToHome()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            user: u => u.AuthenticateAs());

        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();
        Assert.Equal("http://localhost/", ctx.Navigation().Uri);
    }
}