using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Shifts;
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
/// </summary>
[Collection("db")]
public sealed class ShiftCloseReasonTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, Guid userId, string username, UserRole role)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(userId, username, role, long.MaxValue);
    }

    [Fact]
    public async Task Close_WithDifference_WithoutReason_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, fixture.AdminUserId, "admin", UserRole.Admin);

        var opened = await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 100m));
        Assert.True(opened.IsSuccess, opened.Error);

        var closed = await sender.Send(new CloseShiftCommand(opened.Value!.Id, CountedCash: 90m));

        Assert.False(closed.IsSuccess);
        Assert.Contains("سبب", closed.Error);

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var shift = await db.CashierShifts.AsNoTracking().FirstAsync(s => s.Id == opened.Value.Id);
        Assert.Equal(ShiftStatus.Open, shift.Status);
    }

    [Fact]
    public async Task Close_WithDifference_AndReason_SavesReason()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, fixture.AdminUserId, "admin", UserRole.Admin);

        var opened = await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 100m));
        Assert.True(opened.IsSuccess, opened.Error);

        var closed = await sender.Send(new CloseShiftCommand(
            opened.Value!.Id,
            CountedCash: 90m,
            Notes: "إقفال آخر اليوم",
            DifferenceReason: "عجز ١٠ جنيه في الدرج"));

        Assert.True(closed.IsSuccess, closed.Error);
        Assert.Equal(-10m, closed.Value!.Difference);
        Assert.Equal("عجز ١٠ جنيه في الدرج", closed.Value.DifferenceReason);
    }

    [Fact]
    public async Task Manager_CanForceCloseAnotherUsersShift_AndItIsRecorded()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var cashier = await db.Users.AsNoTracking().FirstAsync(u => u.Id != fixture.AdminUserId);

        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);
        var opened = await sender.Send(new OpenShiftCommand(cashier.Id, OpeningBalance: 50m));
        Assert.True(opened.IsSuccess, opened.Error);

        ActAs(scope, fixture.AdminUserId, "admin", UserRole.Manager);
        var closed = await sender.Send(new CloseShiftCommand(opened.Value!.Id, CountedCash: 50m));

        Assert.True(closed.IsSuccess, closed.Error);
        Assert.Equal("admin", closed.Value!.ForceClosedBy);
    }
}
