using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// تنبيه الوردية المنسية: الوردية بتفضل مفتوحة (مفيش إقفال تلقائي)، والبينات بترجع
/// لصاحب المحل/المدير بعد حد الساعات بس.
/// </summary>
[Collection("db")]
public sealed class ShiftStaleAlertTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, Guid userId, string username, UserRole role)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(userId, username, role, long.MaxValue);
    }

    private static async Task<User> NewUserAsync(IServiceScope scope, string prefix)
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var user = User.Create($"{prefix}-{suffix}", $"{prefix} {suffix}", passwordHash: null, role: UserRole.Cashier);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task StaleShift_OpenForMoreThanThreshold_IsReported()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var cashier = await NewUserAsync(scope, "stale-yes");
        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);

        var opened = await sender.Send(new OpenShiftCommand(
            cashier.Id, OpeningBalance: 40m, OpenedAt: DateTime.Now.AddHours(-20)));
        Assert.True(opened.IsSuccess, opened.Error);

        var stale = await sender.Send(new ListStaleShiftsQuery(14));

        Assert.True(stale.IsSuccess, stale.Error);
        var row = Assert.Single(stale.Value!, s => s.ShiftId == opened.Value!.Id);
        Assert.Equal(cashier.Id, row.UserId);
        Assert.True(row.HoursOpen >= 19.5, $"HoursOpen = {row.HoursOpen}");
    }

    [Fact]
    public async Task FreshShift_IsNotReported()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var cashier = await NewUserAsync(scope, "stale-no");
        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);

        var opened = await sender.Send(new OpenShiftCommand(cashier.Id, OpeningBalance: 10m));
        Assert.True(opened.IsSuccess, opened.Error);

        var stale = await sender.Send(new ListStaleShiftsQuery(14));

        Assert.True(stale.IsSuccess, stale.Error);
        Assert.DoesNotContain(stale.Value!, s => s.ShiftId == opened.Value!.Id);
    }

    [Fact]
    public async Task ClosedShift_IsNeverReported()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var cashier = await NewUserAsync(scope, "stale-closed");
        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);

        var opened = await sender.Send(new OpenShiftCommand(
            cashier.Id, OpeningBalance: 0m, OpenedAt: DateTime.Now.AddHours(-30)));
        Assert.True(opened.IsSuccess, opened.Error);

        // المتوقع في الدرج = رصيد الخزنة الكلي، فبنكتب سبب الفرق عشان الإقفال يعدّي.
        var closed = await sender.Send(new CloseShiftCommand(
            opened.Value!.Id, CountedCash: 0m, Notes: "إقفال", DifferenceReason: "فرق تجريبي للاختبار"));
        Assert.True(closed.IsSuccess, closed.Error);

        var stale = await sender.Send(new ListStaleShiftsQuery(14));

        Assert.True(stale.IsSuccess, stale.Error);
        Assert.DoesNotContain(stale.Value!, s => s.ShiftId == opened.Value!.Id);
    }

    [Fact]
    public async Task ThresholdOfZero_FallsBackToFourteenHours()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var cashier = await NewUserAsync(scope, "stale-zero");
        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);

        var opened = await sender.Send(new OpenShiftCommand(cashier.Id, OpeningBalance: 0m));
        Assert.True(opened.IsSuccess, opened.Error);

        var stale = await sender.Send(new ListStaleShiftsQuery(0));

        Assert.True(stale.IsSuccess, stale.Error);
        Assert.DoesNotContain(stale.Value!, s => s.ShiftId == opened.Value!.Id);
    }
}
