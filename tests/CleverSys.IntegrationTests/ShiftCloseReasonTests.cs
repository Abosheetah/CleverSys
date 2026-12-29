using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// إقفال الوردية عبر الأوامر: الفرق بدون سبب مرفوض، والسبب بيتحفظ،
/// وصاحب المحل/المدير يقفل وردية موظف تاني وبيتسجل مين قفلها.
/// كل اختبار بيعمل مستخدم خاص بيه عشان ما يتصادمش مع ورديات مفتوحة في القاعدة المشتركة.
/// </summary>
[Collection("db")]
public sealed class ShiftCloseReasonTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, Guid userId, string username, UserRole role)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(userId, username, role, long.MaxValue);
    }

    private static async Task<User> NewUserAsync(IServiceScope scope, string prefix, UserRole role = UserRole.Cashier)
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var user = User.Create($"{prefix}-{suffix}", $"{prefix} {suffix}", passwordHash: null, role: role);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task Close_WithDifference_WithoutReason_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var cashier = await NewUserAsync(scope, "shift-noreason");
        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);

        var opened = await sender.Send(new OpenShiftCommand(cashier.Id, OpeningBalance: 100m));
        Assert.True(opened.IsSuccess, opened.Error);

        var closed = await sender.Send(new CloseShiftCommand(opened.Value!.Id, CountedCash: 90m));

        Assert.False(closed.IsSuccess);
        Assert.Contains("سبب", closed.Error);

        var shift = await db.CashierShifts.AsNoTracking().FirstAsync(s => s.Id == opened.Value.Id);
        Assert.Equal(ShiftStatus.Open, shift.Status);
    }

    [Fact]
    public async Task Close_WithDifference_AndReason_SavesReason()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var cashier = await NewUserAsync(scope, "shift-reason");
        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);

        var opened = await sender.Send(new OpenShiftCommand(cashier.Id, OpeningBalance: 100m));
        Assert.True(opened.IsSuccess, opened.Error);

        var closed = await sender.Send(new CloseShiftCommand(
            opened.Value!.Id,
            CountedCash: 90m,
            Notes: "إقفال آخر اليوم",
            DifferenceReason: "عجز ١٠ جنيه في الدرج"));

        Assert.True(closed.IsSuccess, closed.Error);
        Assert.Equal("عجز ١٠ جنيه في الدرج", closed.Value!.DifferenceReason);
        // الفرق = المعدود − المتوقع، والمتوقع بيشمل حركة الخزنة العامة فمش رقم ثابت.
        Assert.Equal(closed.Value.CountedCash - closed.Value.ExpectedCash, closed.Value.Difference);
    }

    [Fact]
    public async Task Manager_CanForceCloseAnotherUsersShift_AndItIsRecorded()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var cashier = await NewUserAsync(scope, "shift-cashier");
        var manager = await NewUserAsync(scope, "shift-manager", UserRole.Manager);

        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);
        var opened = await sender.Send(new OpenShiftCommand(cashier.Id, OpeningBalance: 50m));
        Assert.True(opened.IsSuccess, opened.Error);

        ActAs(scope, manager.Id, manager.Username, UserRole.Manager);
        var closed = await sender.Send(new CloseShiftCommand(
            opened.Value!.Id,
            CountedCash: 50m,
            DifferenceReason: "إقفال إجباري من المدير"));

        Assert.True(closed.IsSuccess, closed.Error);
        Assert.Equal(manager.Username, closed.Value!.ForceClosedBy);
    }

    [Fact]
    public async Task Cashier_CannotCloseAnotherUsersShift()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var owner = await NewUserAsync(scope, "shift-owner");
        var other = await NewUserAsync(scope, "shift-other");

        ActAs(scope, owner.Id, owner.Username, UserRole.Cashier);
        var opened = await sender.Send(new OpenShiftCommand(owner.Id, OpeningBalance: 20m));
        Assert.True(opened.IsSuccess, opened.Error);

        ActAs(scope, other.Id, other.Username, UserRole.Cashier);
        var closed = await sender.Send(new CloseShiftCommand(opened.Value!.Id, CountedCash: 20m));

        Assert.False(closed.IsSuccess);
        Assert.Contains("موظف تاني", closed.Error);
    }
}
