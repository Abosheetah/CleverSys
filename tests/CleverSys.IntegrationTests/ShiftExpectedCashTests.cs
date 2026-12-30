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
/// «المتوقع» في الوردية لازم يكون رقم الوردية نفسها (افتتاحي + حركتها)،
/// مش رصيد الخزنة الكلي. قبل الإصلاح كان رصيد حساب النقدية، فورديتين بافتتاحي
/// مختلف كانوا بيطلعوا نفس المتوقع، والموظف ما كانش يقدر يطابق ورديته.
/// </summary>
[Collection("db")]
public sealed class ShiftExpectedCashTests(TestFixture fixture)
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
    public async Task Expected_IsShiftScoped_SoTwoShiftsWithDifferentOpeningDiffer()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // ورديتين مفتوحتين في نفس اللحظة، بافتتاحي مختلف — النظام بيسمح بكده (وردية لكل مستخدم).
        var cashierA = await NewUserAsync(scope, "shift-exp-a");
        ActAs(scope, cashierA.Id, cashierA.Username, UserRole.Cashier);
        var openedA = await sender.Send(new OpenShiftCommand(cashierA.Id, OpeningBalance: 100m));
        Assert.True(openedA.IsSuccess, openedA.Error);

        var cashierB = await NewUserAsync(scope, "shift-exp-b");
        ActAs(scope, cashierB.Id, cashierB.Username, UserRole.Cashier);
        var openedB = await sender.Send(new OpenShiftCommand(cashierB.Id, OpeningBalance: 250m));
        Assert.True(openedB.IsSuccess, openedB.Error);

        // إقفال الوردية الأولى بمعدود مطابق لافتتاحيها.
        ActAs(scope, cashierA.Id, cashierA.Username, UserRole.Cashier);
        var closedA = await sender.Send(new CloseShiftCommand(openedA.Value!.Id, CountedCash: 100m));

        Assert.True(closedA.IsSuccess, closedA.Error);

        // المتوقع = رقم الوردية (100)، مش رصيد الخزنة الكلي اللي كان بيطلع نفس الرقم للاتنين.
        Assert.Equal(100m, closedA.Value!.ExpectedCash);
        Assert.Equal(0m, closedA.Value.Difference);

        // والوردية التانية لسه مفتوحة ومتوقعها مختلف — دليل إن الحساب مش رصيد حساب مشترك.
        ActAs(scope, cashierB.Id, cashierB.Username, UserRole.Cashier);
        var handoverB = await sender.Send(new GetShiftHandoverQuery(openedB.Value!.Id));
        Assert.True(handoverB.IsSuccess, handoverB.Error);
        Assert.Equal(250m, handoverB.Value!.ExpectedCash);
    }
}
