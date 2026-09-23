using Bunit;
using CleverSys.ComponentTests.Support;

namespace CleverSys.ComponentTests.Pages;

public class NotFoundTests
{
    [Fact]
    public void NotFound_Render_ShowsHeadingAndMessage()
    {
        var (ctx, _, _) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.NotFound>();

        Assert.Equal("Not Found", cut.Find("h3").TextContent);
        Assert.Contains("Sorry, the content you are looking for does not exist.", cut.Markup);
    }
}