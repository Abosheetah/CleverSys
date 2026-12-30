using Bunit;
using CleverSys.ComponentTests.Support;

namespace CleverSys.ComponentTests.Pages;

/// <summary>
/// شاشة «خدمة الموبايل»: لازم تعرض الحالة، وزرار التشغيل والإيقاف، وحقل المنفذ،
/// وخيار التشغيل مع ويندوز، وعناوين الشبكة — من غير ما ترمي استثناء.
/// </summary>
public class MobileServiceSettingsTests
{
    [Fact]
    public void MobileServiceSettings_RendersStatusAndAllControls()
    {
        var (ctx, _, _) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.MobileServiceSettings>();

        cut.WaitForAssertion(() => Assert.Contains("خدمة الموبايل", cut.Markup));

        // الحالة: واقفة (مفيش خدمة شغالة في الاختبار) وسببها مكتوب.
        cut.WaitForAssertion(() => Assert.Equal("واقفة", cut.Find(".badge-danger").TextContent.Trim()));

        var buttons = cut.FindAll("button").Select(button => button.TextContent.Trim()).ToList();
        Assert.Contains("تشغيل", buttons);
        Assert.Contains("إيقاف", buttons);
        Assert.Contains("حفظ المنفذ", buttons);
        Assert.Contains("تشغيل مع ويندوز", buttons);

        var portInput = cut.Find("input[type='number']");
        Assert.NotNull(portInput);
    }

    [Fact]
    public void MobileServiceSettings_SaysWhyTheServiceIsStopped()
    {
        var (ctx, _, _) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.MobileServiceSettings>();

        cut.WaitForAssertion(() => Assert.Contains("الخدمة واقفة", cut.Markup));
    }
}
