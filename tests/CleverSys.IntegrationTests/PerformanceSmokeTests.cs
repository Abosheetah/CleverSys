using System.Diagnostics;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Installments;
using CleverSys.Application.Features.Treasury;
using CleverSys.Application.Features.Suppliers;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// فحوصات أداء بعتبات واسعة: الهدف إن العملية متبقاش بطيئة بشكل فاضح على قاعدة فيها بيانات،
/// مش قياس أرقام دقيقة. العتبات واسعة عشان ما تفشلش على أجهزة الـCI البطيئة.
/// </summary>
[Collection("db")]
public sealed class PerformanceSmokeTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, UserRole role)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(Guid.NewGuid(), "perf-runner", role, long.MaxValue);
    }

    private static async Task<TimeSpan> MeasureAsync(Func<Task> action)
    {
        var watch = Stopwatch.StartNew();
        await action();
        watch.Stop();
        return watch.Elapsed;
    }

    [Fact]
    public async Task ListInstallmentPlans_IsFastEnough()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, UserRole.Manager);

        var elapsed = await MeasureAsync(async () =>
        {
            var result = await sender.Send(new ListInstallmentPlansQuery(IncludeCompleted: true, PageSize: 100));
            Assert.True(result.IsSuccess, result.Error);
        });

        Assert.True(elapsed < TimeSpan.FromSeconds(10), $"قايمة خطط التقسيط خدت {elapsed.TotalSeconds:N1} ثانية.");
    }

    [Fact]
    public async Task InstallmentDueReport_IsFastEnough()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, UserRole.Manager);

        var elapsed = await MeasureAsync(async () =>
        {
            var result = await sender.Send(
                new GetInstallmentDueReportQuery(DateTime.Today, DateTime.Today.AddDays(90)));
            Assert.True(result.IsSuccess, result.Error);
        });

        Assert.True(elapsed < TimeSpan.FromSeconds(10), $"تقرير الأقساط المستحقة خد {elapsed.TotalSeconds:N1} ثانية.");
    }

    [Fact]
    public async Task SupplierBalances_IsFastEnough()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, UserRole.Manager);

        var elapsed = await MeasureAsync(async () =>
        {
            var result = await sender.Send(new ListSuppliersQuery(null, 1, 100));
            Assert.True(result.IsSuccess, result.Error);
        });

        Assert.True(elapsed < TimeSpan.FromSeconds(10), $"قايمة أرصدة الموردين خدت {elapsed.TotalSeconds:N1} ثانية.");
    }

    [Fact]
    public async Task TreasuryReport_IsFastEnough()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, UserRole.Manager);

        var elapsed = await MeasureAsync(async () =>
        {
            var result = await sender.Send(
                new GetTreasuryReportQuery(null, DateTime.Today.AddDays(-30), DateTime.Today));
            Assert.True(result.IsSuccess, result.Error);
        });

        Assert.True(elapsed < TimeSpan.FromSeconds(10), $"تقرير الخزنة خد {elapsed.TotalSeconds:N1} ثانية.");
    }
}
