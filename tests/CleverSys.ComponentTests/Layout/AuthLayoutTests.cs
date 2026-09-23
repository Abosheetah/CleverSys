using Bunit;
using CleverSys.ComponentTests.Support;
using Microsoft.AspNetCore.Components;

namespace CleverSys.ComponentTests.Layout;

public class AuthLayoutTests
{
    [Fact]
    public void AuthLayout_RendersBodyInsideAuthShell()
    {
        var (ctx, _, _) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Layout.AuthLayout>(
            b => b.Add(p => p.Body, new RenderFragment(builder => builder.AddMarkupContent(0, "<p>login-form</p>"))));

        Assert.NotNull(cut.Find(".auth-shell"));
        Assert.Equal("login-form", cut.Find(".auth-shell p").TextContent);
    }
}