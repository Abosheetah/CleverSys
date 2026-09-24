using Bunit;
using CleverSys.App.Services;
using CleverSys.Application.Features.Auth;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class LoginTests
{
    [Fact]
    public void Login_ManualMode_HidesCredentialFieldsAndShowsLoginButton()
    {
        var (ctx, _, _) = ComponentTestFactory.Create();
        ctx.Navigation().NavigateTo("login?manual=1");
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        Assert.Empty(cut.FindAll("input"));
        Assert.DoesNotContain("اسم المستخدم", cut.Markup);
        Assert.DoesNotContain("كلمة المرور", cut.Markup);
        Assert.Contains("دخول", cut.Find(".login-card button").TextContent);
    }

    [Fact]
    public void Login_AutoMode_UsesDefaultAdminCredentialsAndNavigatesHome()
    {
        var session = new SessionDto(Guid.NewGuid(), "admin", "Admin", UserRole.Admin, (long)SystemPermission.All);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<LoginCommand, SessionDto>(session));

        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/", ctx.Navigation().Uri));
        sender.Verify(
            m => m.Send(It.Is<LoginCommand>(c =>
                c.Username == "admin" && c.Password == "123"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void Login_AutoMode_UsesSecurelyStoredPassword()
    {
        var session = new SessionDto(Guid.NewGuid(), "admin", "Admin", UserRole.Admin, (long)SystemPermission.All);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<LoginCommand, SessionDto>(session));
        var store = (ComponentTestFactory.FakeAdminCredentialStore)ctx.Services.GetRequiredService<IAdminCredentialStore>();
        store.Password = "custom-password";

        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/", ctx.Navigation().Uri));
        sender.Verify(
            m => m.Send(It.Is<LoginCommand>(c =>
                c.Username == "admin" && c.Password == "custom-password"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void Login_ManualRetry_ShowsFailureAndStaysOnPage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<LoginCommand, SessionDto>("اسم المستخدم أو كلمة المرور غير صحيحة."));
        ctx.Navigation().NavigateTo("login?manual=1");
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.Find(".login-card button").Click();

        cut.WaitForAssertion(() => Assert.Contains("اسم المستخدم أو كلمة المرور غير صحيحة.",
            cut.Find(".alert-error").TextContent));
        Assert.Equal("http://localhost/login?manual=1", ctx.Navigation().Uri);
        sender.Verify(m => m.Send(It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Login_ManualRetry_ShowsPendingState()
    {
        var delayGate = new TaskCompletionSource<Result<SessionDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()))
                          .Returns(delayGate.Task));
        ctx.Navigation().NavigateTo("login?manual=1");
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.Find(".login-card button").Click();
        cut.WaitForAssertion(() => Assert.Contains("جارٍ تسجيل الدخول تلقائيًا", cut.Markup));

        delayGate.SetResult(Result<SessionDto>.Success(new SessionDto(
            Guid.NewGuid(), "admin", "Admin", UserRole.Admin, (long)SystemPermission.All)));
        cut.WaitForAssertion(() => Assert.Equal("http://localhost/", ctx.Navigation().Uri));
    }

    [Fact]
    public void Login_AlreadyAuthenticated_NavigatesToHome()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            user: u => u.AuthenticateAs());

        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();
        Assert.Equal("http://localhost/", ctx.Navigation().Uri);
        sender.Verify(m => m.Send(It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
