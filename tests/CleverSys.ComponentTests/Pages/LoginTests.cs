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
    public void Login_InitialRender_ShowsCredentialFieldsWithoutDefaultHint()
    {
        var (ctx, _, _) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        Assert.Equal(2, cut.FindAll("input.form-control").Count);
        Assert.Equal("images/cleversys-logo.png", cut.Find("img.logo-lg").GetAttribute("src"));
        Assert.Contains("اسم المستخدم", cut.Markup);
        Assert.Contains("كلمة المرور", cut.Markup);
        Assert.DoesNotContain("المسؤول الافتراضي", cut.Markup);
        Assert.DoesNotContain("admin / 123", cut.Markup);
    }

    [Fact]
    public void Login_SuccessfulLogin_SendsAdmin123AndNavigatesHome()
    {
        var session = new SessionDto(Guid.NewGuid(), "admin", "Admin", UserRole.Admin, (long)SystemPermission.All);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<LoginCommand, SessionDto>(session));
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.Find(".field input").Input("admin");
        cut.Find("input[type=password]").Input("123");
        cut.Find("button.btn").Click();

        sender.Verify(
            m => m.Send(It.Is<LoginCommand>(c => c.Username == "admin" && c.Password == "123"),
                It.IsAny<CancellationToken>()),
            Times.Once);
        Assert.Equal("http://localhost/", nav.Uri);
    }

    [Fact]
    public void Login_FailedLogin_ShowsServerErrorAndStaysOnPage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<LoginCommand, SessionDto>("اسم المستخدم أو كلمة المرور غير صحيحة."));
        var nav = ctx.Navigation();
        var initialUri = nav.Uri;
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.Find(".field input").Input("admin");
        cut.Find("input[type=password]").Input("wrong");
        cut.Find("button.btn").Click();

        Assert.Contains("اسم المستخدم أو كلمة المرور غير صحيحة.", cut.Find(".alert-error").TextContent);
        Assert.Equal(initialUri, nav.Uri);
    }

    [Fact]
    public void Login_PressingEnter_TriggersLogin()
    {
        var session = new SessionDto(Guid.NewGuid(), "admin", "Admin", UserRole.Admin, (long)SystemPermission.All);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<LoginCommand, SessionDto>(session));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.Find(".field input").Input("admin");
        cut.Find("input[type=password]").Input("123");
        cut.Find("input[type=password]")
           .KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        sender.Verify(
            m => m.Send(It.Is<LoginCommand>(c => c.Username == "admin" && c.Password == "123"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Login_BusyWhileSubmitting_ShowsPendingTextAndDisablesButton()
    {
        var delayGate = new TaskCompletionSource<Result<SessionDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()))
                          .Returns(delayGate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Login>();

        cut.Find(".field input").Input("admin");
        cut.Find("input[type=password]").Input("123");

        // الضغط بيرجّع بعد أول await في الهاندلر (busy=true اتحدد قبلها)، والرسم بيتحجز في طابور الـ dispatcher.
        // بنفرّغ الطابور بنفسه بدل ما نستنى بالوقت — الفحص مش معتمد على توقيت الجهاز.
        var click = cut.Find("button.btn").ClickAsync();
        await cut.InvokeAsync(() => Task.CompletedTask);

        Assert.Contains("جارٍ الدخول…", cut.Find("button.btn").TextContent);
        Assert.NotNull(cut.Find("button.btn").GetAttribute("disabled"));

        delayGate.SetResult(Result<SessionDto>.Success(new SessionDto(Guid.NewGuid(), "admin", "Admin", UserRole.Admin, (long)SystemPermission.All)));

        // بنستنى انتهاء الهاندلر نفسه (مش polling بمهلة زمنية)، مع حاجز يمنع تعليق الاختبار لو البيئة ما شغّلتش الاستكمال.
        var finished = await Task.WhenAny(click, Task.Delay(TimeSpan.FromSeconds(30)));
        Assert.True(ReferenceEquals(finished, click), "الهاندلر ما خلصش خلال 30 ثانية — استكمال الـ dispatcher مش بيشتغل في البيئة دي.");

        await cut.InvokeAsync(() => Task.CompletedTask);
        Assert.Null(cut.Find("button.btn").GetAttribute("disabled"));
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

