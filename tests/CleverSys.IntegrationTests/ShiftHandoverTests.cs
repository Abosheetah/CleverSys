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
/// مستند تسليم الوردية: بيجمع الفواتير والمصاريف والتحصيلات والمتوقع والمعدود والفرق،
/// وبيشتغل للوردية المفتوحة والمقفولة.
/// </summary>
[Collection("db")]
public sealed class ShiftHandoverTests(TestFixture fixture)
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
    public async Task Handover_ForOpenShift_ReturnsShiftNumbersAndZeroTotals()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var cashier = await NewUserAsync(scope, "handover-open");
        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);

        var opened = await sender.Send(new OpenShiftCommand(cashier.Id, OpeningBalance: 75m));
        Assert.True(opened.IsSuccess, opened.Error);

        var handover = await sender.Send(new GetShiftHandoverQuery(opened.Value!.Id));

        Assert.True(handover.IsSuccess, handover.Error);
        var dto = handover.Value!;
        Assert.Equal(cashier.Id, dto.UserId);
        Assert.Equal(ShiftStatus.Open, dto.Status);
        Assert.Equal(75m, dto.OpeningBalance);
        Assert.Null(dto.CountedCash);
        Assert.Equal(0, dto.SalesCount);
        Assert.Equal(0m, dto.SalesTotal);
        Assert.NotNull(dto.CashierName);
    }

    [Fact]
    public async Task Handover_ForClosedShift_ShowsCountedDifferenceAndReason()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var cashier = await NewUserAsync(scope, "handover-closed");
        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);

        var opened = await sender.Send(new OpenShiftCommand(cashier.Id, OpeningBalance: 100m));
        Assert.True(opened.IsSuccess, opened.Error);

        var closed = await sender.Send(new CloseShiftCommand(
            opened.Value!.Id,
            CountedCash: 60m,
            DifferenceReason: "عجز ٤٠ جنيه"));
        Assert.True(closed.IsSuccess, closed.Error);

        var handover = await sender.Send(new GetShiftHandoverQuery(opened.Value.Id));

        Assert.True(handover.IsSuccess, handover.Error);
        var dto = handover.Value!;
        Assert.Equal(ShiftStatus.Closed, dto.Status);
        Assert.Equal(60m, dto.CountedCash);
        Assert.Equal("عجز ٤٠ جنيه", dto.DifferenceReason);
        Assert.NotNull(dto.ClosedAt);
        Assert.Equal(dto.CountedCash - dto.ExpectedCash, dto.Difference);
    }

    [Fact]
    public async Task Handover_ForUnknownShift_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var handover = await sender.Send(new GetShiftHandoverQuery(Guid.NewGuid()));

        Assert.False(handover.IsSuccess);
        Assert.Contains("غير موجودة", handover.Error);
    }
}
