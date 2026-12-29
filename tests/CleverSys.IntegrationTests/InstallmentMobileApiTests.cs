using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Installments;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// نقاط التقسيط اللي الموبايل بينادي عليها: قايمة الخطط، خطة واحدة، دفعة قسط، والأقساط المستحقة.
/// الاختبارات دي بتغطي سلوك الاستعلامات والأوامر نفسها اللي الـendpoints بتمررها.
/// </summary>
[Collection("db")]
public sealed class InstallmentMobileApiTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, string username, UserRole role)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(Guid.NewGuid(), username, role, long.MaxValue);
    }

    [Fact]
    public async Task ListPlans_ReturnsPagedResult_WithCounts()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, "installments-list", UserRole.Cashier);

        var result = await sender.Send(new ListInstallmentPlansQuery(
            IncludeCompleted: true, Search: "لا-يوجد-عميل-بالاسم-ده", Page: 1, PageSize: 10));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(1, result.Value!.Page);
        Assert.Equal(10, result.Value.PageSize);
        Assert.Empty(result.Value.Items);
    }

    [Fact]
    public async Task GetPlan_ForUnknownPlan_FailsCleanly()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, "installments-get", UserRole.Cashier);

        var result = await sender.Send(new GetInstallmentPlanQuery(PlanId: Guid.NewGuid()));

        Assert.False(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public async Task RecordPayment_ForUnknownPlan_FailsCleanly()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, "installments-pay", UserRole.Cashier);

        var result = await sender.Send(new RecordInstallmentPaymentCommand(
            Guid.NewGuid(), Sequence: 1, Amount: 100m, PaymentMethod.Cash, Notes: null));

        Assert.False(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public async Task RecordPayment_WithZeroAmount_IsRejectedByValidator()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, "installments-pay-zero", UserRole.Cashier);

        var result = await sender.Send(new RecordInstallmentPaymentCommand(
            Guid.NewGuid(), Sequence: 1, Amount: 0m, PaymentMethod.Cash, Notes: null));

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task DueReport_ForUpcomingWindow_Succeeds()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, "installments-due", UserRole.Manager);

        var from = DateTime.Today;
        var result = await sender.Send(new GetInstallmentDueReportQuery(from, from.AddDays(30)));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(result.Value!.Items.Count, result.Value.Count);
        Assert.True(result.Value.TotalDue >= 0m);
    }

    [Fact]
    public async Task DueReport_WithReversedRange_IsRejectedByValidator()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, "installments-due-bad", UserRole.Manager);

        var result = await sender.Send(new GetInstallmentDueReportQuery(
            DateTime.Today, DateTime.Today.AddDays(-1)));

        Assert.False(result.IsSuccess);
    }
}
