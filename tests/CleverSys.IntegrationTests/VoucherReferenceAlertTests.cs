using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Notifications;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// تنبيه تعدّي الحدود المرجعية للسند: السند نفسه مش بيترفض — بس بيتسجّل إشعار
/// من نوع VoucherOverReference للمالك والمدير.
/// </summary>
[Collection("db")]
public sealed class VoucherReferenceAlertTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, string username)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(Guid.NewGuid(), username, UserRole.Manager, long.MaxValue);
    }

    private static async Task SetLimitsAsync(
        IServiceScope scope,
        bool enabled,
        decimal perVoucher,
        decimal perEmployee,
        decimal perBranch)
    {
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var result = await sender.Send(new UpdateVoucherReferenceLimitsCommand(
            enabled, perVoucher, perEmployee, perBranch));
        Assert.True(result.IsSuccess, result.Error);
    }

    [Fact]
    public async Task VoucherAbovePerVoucherReference_WritesNotification_AndIsNotBlocked()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var username = ("voucher-alert-" + Guid.NewGuid().ToString("N"))[..20];
        ActAs(scope, username);
        await SetLimitsAsync(scope, enabled: true, perVoucher: 2000m, perEmployee: 0m, perBranch: 0m);

        var number = ("RCV-" + Guid.NewGuid().ToString("N"))[..12];
        var result = await sender.Send(new CheckVoucherReferenceLimitsCommand(
            Amount: 2500m, Kind: "receipt", VoucherNumber: number));

        Assert.True(result.IsSuccess, result.Error);
        var message = Assert.Single(result.Value!);
        Assert.Contains("الحد المرجعي للسند", message);

        var saved = await db.Notifications.AsNoTracking()
            .Where(n => n.Kind == NotificationKind.VoucherOverReference && n.Message == message)
            .FirstOrDefaultAsync();

        Assert.NotNull(saved);
        Assert.False(saved!.IsRead);
    }

    [Fact]
    public async Task VoucherWithinReferences_WritesNothing()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var username = ("voucher-ok-" + Guid.NewGuid().ToString("N"))[..20];
        ActAs(scope, username);
        await SetLimitsAsync(scope, enabled: true, perVoucher: 50000m, perEmployee: 0m, perBranch: 0m);

        var result = await sender.Send(new CheckVoucherReferenceLimitsCommand(
            Amount: 100m, Kind: "receipt", VoucherNumber: "RCV-OK"));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Empty(result.Value!);
    }

    [Fact]
    public async Task AlertsDisabled_MeansNoNotification()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var username = ("voucher-off-" + Guid.NewGuid().ToString("N"))[..20];
        ActAs(scope, username);
        await SetLimitsAsync(scope, enabled: false, perVoucher: 1m, perEmployee: 1m, perBranch: 1m);

        var result = await sender.Send(new CheckVoucherReferenceLimitsCommand(
            Amount: 5000m, Kind: "payment", VoucherNumber: "PAY-OFF"));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Empty(result.Value!);

        // نرجّع التنبيه شغّال بالحدود المتفق عليها للاختبارات التانية اللي بتشترك في نفس القاعدة.
        await SetLimitsAsync(scope, enabled: true, perVoucher: 2000m, perEmployee: 1000m, perBranch: 10000m);
    }

    [Fact]
    public async Task LimitsDefaults_MatchAgreedReferences()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, "voucher-defaults");

        var result = await sender.Send(new GetVoucherReferenceLimitsQuery());

        Assert.True(result.IsSuccess, result.Error);
        Assert.True(result.Value!.AlertEnabled);
        Assert.Equal(2000m, result.Value.PerVoucher);
        Assert.Equal(1000m, result.Value.PerEmployeeDaily);
        Assert.Equal(10000m, result.Value.PerBranchDaily);
    }
}
