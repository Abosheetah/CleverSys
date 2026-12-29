using System.Reflection;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Application.Features.Accounts;
using CleverSys.Application.Features.Periods;
using CleverSys.Domain.Entities;

namespace CleverSys.CostFlow.Tests;

/// <summary>
/// حراسة معمارية لفترة الإقفال المحاسبية: مكان واحد فقط يقرأ إعداد الفترة ويقرر السماح بالترحيل،
/// وكل قيد (يدوي أو آلي) يمر عبر IPostingService.
/// </summary>
public sealed class AccountingPeriodGuardArchitectureTests
{
    private static readonly Assembly ApplicationAssembly = typeof(PostingService).Assembly;

    /// <summary>الأنواع المسموح لها بقراءة إعداد الفترة: الحارس نفسه وشاشة إعدادات الفترة.</summary>
    private static readonly HashSet<Type> AllowedPeriodReaders =
    [
        typeof(AccountingPeriodGuard),
        typeof(GetAccountingPeriodQueryHandler),
        typeof(UpdateAccountingPeriodCommandHandler),
    ];

    private static IEnumerable<Type> ConcreteClasses()
        => ApplicationAssembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false });

    private static bool ReadsPeriodSetting(Type type)
        => type.GetConstructors()
            .Any(ctor => ctor.GetParameters()
                .Any(p => p.ParameterType == typeof(IRepository<AccountingPeriodSetting>)));

    [Fact]
    public void PeriodSettingIsReadOnlyByTheGuardAndTheSettingsFeature()
    {
        var readers = ConcreteClasses().Where(ReadsPeriodSetting).ToList();

        Assert.NotEmpty(readers);

        var unexpected = readers
            .Where(t => !AllowedPeriodReaders.Contains(t))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(
            unexpected.Count == 0,
            "قراءة إعداد الفترة المحاسبية خارج الحارس الموحّد: " + string.Join(", ", unexpected));
    }

    [Fact]
    public void PostingServiceUsesTheGuardAndNotTheSettingDirectly()
    {
        var ctor = Assert.Single(typeof(PostingService).GetConstructors());
        var parameterTypes = ctor.GetParameters().Select(p => p.ParameterType).ToList();

        Assert.Contains(typeof(IAccountingPeriodGuard), parameterTypes);
        Assert.DoesNotContain(typeof(IRepository<AccountingPeriodSetting>), parameterTypes);
    }

    [Fact]
    public void ManualEntryHandlerGoesThroughThePostingService()
    {
        var ctor = Assert.Single(typeof(CreateJournalEntryCommandHandler).GetConstructors());
        var parameterTypes = ctor.GetParameters().Select(p => p.ParameterType).ToList();

        Assert.Contains(typeof(IPostingService), parameterTypes);
        Assert.DoesNotContain(typeof(IRepository<AccountingPeriodSetting>), parameterTypes);
    }

    [Fact]
    public void SalesNotePostingServiceDelegatesThePeriodCheck()
    {
        var ctor = Assert.Single(typeof(CleverSys.Application.Features.SalesNotes.SalesNotePostingService).GetConstructors());
        var parameterTypes = ctor.GetParameters().Select(p => p.ParameterType).ToList();

        Assert.Contains(typeof(IAccountingPeriodGuard), parameterTypes);
        Assert.DoesNotContain(typeof(IRepository<AccountingPeriodSetting>), parameterTypes);
    }

    [Fact]
    public void TheGuardHasExactlyOneImplementation()
    {
        var implementations = ConcreteClasses()
            .Where(t => typeof(IAccountingPeriodGuard).IsAssignableFrom(t))
            .ToList();

        var implementation = Assert.Single(implementations);
        Assert.Equal(typeof(AccountingPeriodGuard), implementation);
    }
}
