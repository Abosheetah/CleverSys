using Bunit;
using CleverSys.App.Components.Pages;
using CleverSys.Application.Features.Licensing;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class LicensePageTests
{
    private static LicenseStatusDto ActiveStatus() =>
        new(true, "REQ-ACTIVE-123", "perpetual", "مؤسسة الهدى", "CSL-0001", DateTime.UtcNow);

    private static LicenseStatusDto InactiveStatus() =>
        new(false, "REQ-NEW-456", "perpetual", null, null, null);

    private static void WithLicense(Mock<ISender> sender, LicenseStatusDto status)
    {
        sender.Returns<GetLicenseQuery, LicenseStatusDto>(status);
    }

    private static IRenderedComponent<License> Render(BunitContext ctx, Mock<ISender> sender, LicenseStatusDto status)
    {
        WithLicense(sender, status);
        return ctx.Render<License>();
    }

    [Fact]
    public void ActiveLicense_ShowsCompanySerialAndDates()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        using var cut = Render(ctx, sender, ActiveStatus());

        Assert.Contains("النسخة مفعّلة", cut.Markup);
        Assert.Contains("مؤسسة الهدى", cut.Markup);
        Assert.Contains("CSL-0001", cut.Markup);
        Assert.Contains("دائم (Perpetual)", cut.Markup);
    }

    [Fact]
    public void InactiveLicense_ShowsRequestCode_AndActivationForm()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        using var cut = Render(ctx, sender, InactiveStatus());

        Assert.Contains("النسخة غير مفعّلة", cut.Markup);
        Assert.Contains("REQ-NEW-456", cut.Markup);
        Assert.Contains("كود التفعيل", cut.Markup);
    }

    [Fact]
    public void Activate_OnSuccess_TransitionsToActiveCard()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        using var cut = Render(ctx, sender, InactiveStatus());

        cut.Find("textarea").Input("valid-code");
        sender.Setup(m => m.Send(It.IsAny<ActivateLicenseCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<LicenseStatusDto>.Success(ActiveStatus()));

        cut.Find("button.btn-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("النسخة مفعّلة", cut.Markup));
        Assert.DoesNotContain("REQ-NEW-456", cut.Markup);
        Assert.Contains("مؤسسة الهدى", cut.Markup);
    }

    [Fact]
    public void Activate_OnInvalidCode_ShowsErrorAndKeepsForm()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        using var cut = Render(ctx, sender, InactiveStatus());

        cut.Find("textarea").Input("invalid-code");
        sender.Setup(m => m.Send(It.IsAny<ActivateLicenseCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<LicenseStatusDto>.Failure("كود التفعيل غير صالح أو توقيعه غير مطابق لنسخة البرنامج."));

        cut.Find("button.btn-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("كود التفعيل غير صالح", cut.Markup));
        Assert.Contains("REQ-NEW-456", cut.Markup);
    }

    [Fact]
    public void Activate_WrongRequestCode_ShowsBindingError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        using var cut = Render(ctx, sender, InactiveStatus());

        cut.Find("textarea").Input("conflicting-code");
        sender.Setup(m => m.Send(It.IsAny<ActivateLicenseCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<LicenseStatusDto>.Failure(
                "كود التفعيل يخص قاعدة بيانات مختلفة (كود الطلب غير مطابق)."));

        cut.Find("button.btn-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("كود التفعيل يخص قاعدة بيانات مختلفة", cut.Markup));
    }
}