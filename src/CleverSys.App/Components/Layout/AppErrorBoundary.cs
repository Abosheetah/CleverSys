using Microsoft.AspNetCore.Components.Web;

namespace CleverSys.App.Components.Layout;

public sealed class AppErrorBoundary : ErrorBoundary
{
    protected override Task OnErrorAsync(Exception exception)
    {
        CleverSys.App.Services.Diagnostics.AppLog.Write("render", exception);
        return base.OnErrorAsync(exception);
    }
}