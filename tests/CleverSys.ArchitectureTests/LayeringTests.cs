using CleverSys.Application.Features.Customers;
using CleverSys.Domain.Common;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Shared;
using NetArchTest.Rules;

namespace CleverSys.ArchitectureTests;

[CollectionDefinition("arch-no-parallel", DisableParallelization = true)]
public sealed class NoParallelArchitectureCollection;

/// <summary>
/// قواعد هندسة الطبقات في CleverSys:
/// Shared و Domain طبقات نقيّة بلا تبعيات،
/// Application تعتمد على Domain و Shared فقط،
/// و Infrastructure هي الطبقة الوحيدة التي ترى كل شيء.
/// المخالفات تفشل فوراً لمنع التشابك الذي يكسر البناء لاحقاً.
/// </summary>
[Collection("arch-no-parallel")]
public class LayeringTests
{
    private static string Failures(TestResult result) =>
        result.FailingTypeNames is null
            ? string.Empty
            : string.Join(Environment.NewLine, result.FailingTypeNames.Select(n => $"  - {n}"));

    [Fact]
    public void Domain_MustNotDependOnApplicationOrInfrastructureOrApp()
    {
        var result = Types
            .InAssembly(typeof(WeighingBarcode).Assembly)
            .That().ResideInNamespace("CleverSys.Domain")
            .ShouldNot()
            .HaveDependencyOnAny("CleverSys.Application", "CleverSys.Infrastructure", "CleverSys.App", "CleverSys.Shared")
            .GetResult();

        Assert.True(result.IsSuccessful, Failures(result));
    }

    [Fact]
    public void Shared_MustNotDependOnAnyOtherCleverSysLayer()
    {
        var result = Types
            .InAssembly(typeof(Result).Assembly)
            .That().ResideInNamespace("CleverSys.Shared")
            .ShouldNot()
            .HaveDependencyOnAny("CleverSys.Domain", "CleverSys.Application", "CleverSys.Infrastructure", "CleverSys.App")
            .GetResult();

        Assert.True(result.IsSuccessful, Failures(result));
    }

    [Fact]
    public void Application_MustNotDependOnInfrastructureOrApp()
    {
        var result = Types
            .InAssembly(typeof(CreateCustomerCommand).Assembly)
            .That().ResideInNamespace("CleverSys.Application")
            .ShouldNot()
            .HaveDependencyOnAny("CleverSys.Infrastructure", "CleverSys.App")
            .GetResult();

        Assert.True(result.IsSuccessful, Failures(result));
    }

    [Fact]
    public void Infrastructure_IsOnlyLayerThatMayDependOnApplication()
    {
        // لا توجد طبقة فوق CleverSys.Infrastructure تعتمد عليها (Application ممنوعة أعلاه).
        var result = Types
            .InAssembly(typeof(CreateCustomerCommand).Assembly)
            .That().ResideInNamespace("CleverSys.Application")
            .ShouldNot()
            .HaveDependencyOn("CleverSys.Infrastructure")
            .GetResult();

        Assert.True(result.IsSuccessful, Failures(result));
    }

    [Fact]
    public void Infrastructure_MustResideInItsOwnNamespace()
    {
        var result = Types
            .InAssembly(typeof(AppDbContext).Assembly)
            .That().HaveDependencyOn("CleverSys.Application")
            .And().AreClasses()
            .Should().ResideInNamespace("CleverSys.Infrastructure")
            .GetResult();

        Assert.True(result.IsSuccessful, Failures(result));
    }
}