using CleverSys.Application.Abstractions;
using CleverSys.Application.Common.Behaviors;
using CleverSys.Application.Features.Licensing;
using CleverSys.Application.Features.Printing;
using CleverSys.Domain.Enums;
using CleverSys.Licensing.Tests.Support;
using CleverSys.Application.Features.Sales;
using CleverSys.Shared;
using MediatR;

namespace CleverSys.Licensing.Tests;

/// <summary>
/// بعد انتهاء التجربة: البرنامج يعمل للقراءة والطباعة فقط.
/// القراءة (الاستعلامات) لا تمر بالبوابة أصلاً، والطباعة وتفعيل الترخيص لهما استثناء صريح،
/// وكل أمر كتابة آخر يُرفض برسالة تشرح السبب.
/// </summary>
public sealed class ReadOnlyModeTests
{
    private sealed class FakeUser : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public string? Username => "tester";
        public UserRole? Role => UserRole.Admin;
        public long PermissionFlags => long.MaxValue;
        public bool IsAuthenticated => true;

        public bool HasPermission(SystemPermission permission) => true;

        public void SetSession(Guid? userId, string? username, UserRole? role = null, long permissionFlags = 0)
        {
        }

        public void Clear()
        {
        }
    }

    private static async Task<LicenseTestHarness> ExpiredTrialAsync(LicenseTestEnv env)
    {
        var device = env.CreateHarness();
        await device.ActivateAsync(device.SignTrial(await device.RequestCodeAsync()));
        device.Clock.Advance(TimeSpan.FromDays(11));
        await device.RefreshAsync();
        return device;
    }

    private static Task<Result> RunAsync<TRequest>(TRequest request, ILicenseGate gate)
        where TRequest : IRequest<Result>
    {
        var behavior = new PermissionBehavior<TRequest, Result>(new FakeUser(), gate);
        return behavior.Handle(request, _ => Task.FromResult(new Result()), CancellationToken.None);
    }

    private static Task<Result<PrintJobDto>> RunPrintAsync(ILicenseGate gate)
    {
        var behavior = new PermissionBehavior<EnqueuePrintJobCommand, Result<PrintJobDto>>(new FakeUser(), gate);
        var request = new EnqueuePrintJobCommand(ReceiptDocumentType.SaleReceipt, Guid.NewGuid());
        return behavior.Handle(request, _ => Task.FromResult(new Result<PrintJobDto>()), CancellationToken.None);
    }

    [Fact]
    public async Task ExpiredTrial_BlocksAWriteCommand_WithAReadOnlyReason()
    {
        using var env = new LicenseTestEnv();
        using var device = await ExpiredTrialAsync(env);

        var result = await RunAsync(new ProbeSaleCommand("بيع"), device.Gate);

        Assert.False(result.IsSuccess);
        Assert.Contains("انتهت فترة التجربة", result.Error);
        Assert.Contains("للقراءة والطباعة", result.Error);
    }

    [Fact]
    public async Task ExpiredTrial_StillAllowsPrinting()
    {
        using var env = new LicenseTestEnv();
        using var device = await ExpiredTrialAsync(env);

        var result = await RunPrintAsync(device.Gate);

        Assert.True(result.IsSuccess, result.Error);
    }

    [Fact]
    public async Task ExpiredTrial_StillAllowsActivatingTheLicense()
    {
        using var env = new LicenseTestEnv();
        using var device = await ExpiredTrialAsync(env);

        var behavior = new PermissionBehavior<ActivateLicenseCommand, Result<LicenseStatusDto>>(
            new FakeUser(),
            device.Gate);
        var result = await behavior.Handle(
            new ActivateLicenseCommand("code"),
            _ => Task.FromResult(new Result<LicenseStatusDto>()),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error);
    }

    [Fact]
    public void PrintAndActivationCommands_AreMarkedLicenseExempt()
    {
        var exempt = new[]
        {
            typeof(EnqueuePrintJobCommand),
            typeof(ReprintPrintJobCommand),
            typeof(RetryPrintJobCommand),
            typeof(EnqueueBarcodePrintCommand),
            typeof(BulkEnqueueBarcodePrintCommand),
            typeof(ActivateLicenseCommand),
        };

        foreach (var command in exempt)
        {
            Assert.True(
                command.IsDefined(typeof(LicenseExemptAttribute), inherit: false),
                $"الأمر {command.Name} لازم يكون مستثنى من بوابة الترخيص.");
        }
    }
}
