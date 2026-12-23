using CleverSys.Application.Features.Licensing;
using CleverSys.Domain.Entities;
using CleverSys.Licensing.Tests.Support;

namespace CleverSys.Licensing.Tests;

/// <summary>
/// سيناريوهات التجربة العشرة أيام: البداية، يوم ٩، يوم ١٠، بعد الانتهاء،
/// رجوع ساعة الجهاز للخلف، ونقل النسخة إلى جهاز آخر.
/// </summary>
public sealed class TrialLicenseTests
{
    private static readonly DateTime Start = LicenseTestEnv.DefaultStart;

    [Fact]
    public async Task NewTrial_StartsTenDays_AndAllowsWriting()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();

        var requestCode = await device.RequestCodeAsync();
        var result = await device.ActivateAsync(device.SignTrial(requestCode));

        Assert.True(result.IsSuccess, result.Error);
        Assert.True(result.Value!.IsActive);
        Assert.True(result.Value.IsTrial);
        Assert.False(result.Value.IsReadOnly);
        Assert.Equal(10, result.Value.DaysRemaining);
        Assert.Equal(Start.AddDays(10), result.Value.TrialEndsAt);
        Assert.Equal(device.Device.DeviceId, result.Value.DeviceId);

        await device.RefreshAsync();
        Assert.True(device.AllowsWrite(out var error), error);
    }

    [Fact]
    public async Task Day9_TrialStillUsable_WithOneDayLeft()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();
        await device.ActivateAsync(device.SignTrial(await device.RequestCodeAsync()));

        device.Clock.Advance(TimeSpan.FromDays(9));
        await device.RefreshAsync();

        var status = await device.GetStatusAsync();
        Assert.True(status.IsActive);
        Assert.Equal(1, status.DaysRemaining);
        Assert.True(device.AllowsWrite(out var error), error);
    }

    [Fact]
    public async Task Day10_TrialEnds_AndBecomesReadOnly()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();
        await device.ActivateAsync(device.SignTrial(await device.RequestCodeAsync()));

        device.Clock.Advance(TimeSpan.FromDays(10));
        await device.RefreshAsync();

        var status = await device.GetStatusAsync();
        Assert.False(status.IsActive);
        Assert.True(status.IsReadOnly);
        Assert.Equal(0, status.DaysRemaining);
        Assert.Contains("انتهت فترة التجربة", status.ReadOnlyReason);

        Assert.False(device.AllowsWrite(out var error));
        Assert.Contains("انتهت فترة التجربة", error);
    }

    [Fact]
    public async Task Day15_AfterExpiry_StaysReadOnly()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();
        await device.ActivateAsync(device.SignTrial(await device.RequestCodeAsync()));

        device.Clock.Advance(TimeSpan.FromDays(15));
        await device.RefreshAsync();

        Assert.False(device.AllowsWrite(out _));
        Assert.True((await device.GetStatusAsync()).IsReadOnly);
    }

    [Fact]
    public async Task ClockRolledBack_BlocksWriting_AndRecordsTheAttempt()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();
        await device.ActivateAsync(device.SignTrial(await device.RequestCodeAsync()));

        // البرنامج عمل حتى اليوم الخامس، فسُجِّل آخر وقت شوهد فيه.
        device.Clock.Advance(TimeSpan.FromDays(5));
        await device.RefreshAsync();
        Assert.True(device.AllowsWrite(out _));

        // إرجاع الساعة إلى اليوم الثاني.
        device.Clock.Set(Start.AddDays(2));
        await device.RefreshAsync();

        Assert.False(device.AllowsWrite(out var error));
        Assert.Equal(LicenseEvaluator.ReasonClockRollback, error);
        Assert.True(device.Gate.CurrentState.ClockTampered);
        Assert.Equal(1, device.Ledger!.ClockRollbackCount);
    }

    [Fact]
    public async Task ClockRolledBack_DoesNotExtendTheTrial()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();
        await device.ActivateAsync(device.SignTrial(await device.RequestCodeAsync()));

        device.Clock.Advance(TimeSpan.FromDays(10));
        await device.RefreshAsync();
        Assert.False(device.AllowsWrite(out _));

        // إرجاع الساعة إلى اليوم الأول لا يعيد التجربة.
        device.Clock.Set(Start.AddDays(1));
        await device.RefreshAsync();

        Assert.False(device.AllowsWrite(out _));
        Assert.False((await device.GetStatusAsync()).IsActive);
    }

    [Fact]
    public async Task CorrectingTheClock_ResumesWorkWithoutReactivation()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();
        await device.ActivateAsync(device.SignTrial(await device.RequestCodeAsync()));

        device.Clock.Advance(TimeSpan.FromDays(5));
        await device.RefreshAsync();
        device.Clock.Set(Start.AddDays(2));
        await device.RefreshAsync();
        Assert.False(device.AllowsWrite(out _));

        // ضبط الساعة من جديد (بعد تصحيح تاريخ الجهاز) يعيد العمل وحدَه.
        device.Clock.Set(Start.AddDays(6));
        await device.RefreshAsync();

        Assert.True(device.AllowsWrite(out var error), error);
        Assert.True((await device.GetStatusAsync()).IsActive);
    }

    [Fact]
    public async Task TrialCodeIssuedForAnotherDevice_IsRejected()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness("DEV-TEST-A");

        var requestCode = await device.RequestCodeAsync();
        var codeForOtherDevice = device.SignTrial(requestCode, deviceId: "DEV-TEST-B");

        var result = await device.ActivateAsync(codeForOtherDevice);

        Assert.False(result.IsSuccess);
        Assert.Contains("جهاز آخر", result.Error);

        // الترخيص لم يُفعَّل، فيبقى البرنامج للقراءة والطباعة فقط.
        await device.RefreshAsync();
        Assert.False(device.AllowsWrite(out var error));
        Assert.Equal(LicenseEvaluator.ReasonNotActivated, error);
    }

    [Fact]
    public async Task LicenseCopiedToAnotherDevice_IsReadOnly()
    {
        using var env = new LicenseTestEnv();
        using var original = env.CreateHarness("DEV-TEST-A");
        await original.ActivateAsync(original.SignTrial(await original.RequestCodeAsync()));
        Assert.True(original.AllowsWrite(out _));

        // نفس القاعدة (نسخة منشورة/منقولة) على جهاز آخر.
        using var copy = env.CreateHarness("DEV-TEST-B");
        await copy.RefreshAsync();

        Assert.False(copy.AllowsWrite(out var error));
        Assert.Equal(LicenseEvaluator.ReasonOtherDevice, error);
        Assert.True((await copy.GetStatusAsync()).IsReadOnly);
    }

    [Fact]
    public async Task ReapplyingTheSameTrialCode_DoesNotRestartTheTrial()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();

        var code = device.SignTrial(await device.RequestCodeAsync());
        await device.ActivateAsync(code);

        device.Clock.Advance(TimeSpan.FromDays(12));
        var second = await device.ActivateAsync(code);

        Assert.True(second.IsSuccess, second.Error);
        Assert.False(second.Value!.IsActive);
        Assert.True(second.Value.IsReadOnly);
        Assert.Equal(Start.AddDays(10), second.Value.TrialEndsAt);
    }

    [Fact]
    public async Task TrialStartRecordedOutsideTheDatabase_IsHonoured_WhenTheRowIsTamperedWith()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();
        await device.ActivateAsync(device.SignTrial(await device.RequestCodeAsync()));

        device.Clock.Advance(TimeSpan.FromDays(15));

        // عبث بالقاعدة: بداية التجربة صُيّرت «الآن».
        await device.EditLicenseAsync((license, db) =>
        {
            db.Entry(license).Property(nameof(License.TrialStartedAt)).CurrentValue = device.Clock.UtcNow;
            db.Entry(license).Property(nameof(License.ActivatedAt)).CurrentValue = device.Clock.UtcNow;
            return Task.CompletedTask;
        });

        await device.RefreshAsync();

        var status = await device.GetStatusAsync();
        Assert.False(status.IsActive);
        Assert.Contains("انتهت فترة التجربة", status.ReadOnlyReason);
    }

    [Fact]
    public async Task UnactivatedCopy_IsReadOnly()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();

        await device.RequestCodeAsync();
        await device.RefreshAsync();

        Assert.False(device.AllowsWrite(out var error));
        Assert.Equal(LicenseEvaluator.ReasonNotActivated, error);
    }

    [Fact]
    public async Task PerpetualLicense_IgnoresClockRollback()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();
        await device.ActivateAsync(device.SignPerpetual(await device.RequestCodeAsync()));

        device.Clock.Advance(TimeSpan.FromDays(-30));
        await device.RefreshAsync();

        Assert.True(device.AllowsWrite(out var error), error);
        Assert.True((await device.GetStatusAsync()).IsActive);
    }

    [Fact]
    public async Task PerpetualActivation_AfterTheTrialEnds_RestoresFullUse()
    {
        using var env = new LicenseTestEnv();
        using var device = env.CreateHarness();

        var requestCode = await device.RequestCodeAsync();
        await device.ActivateAsync(device.SignTrial(requestCode));

        device.Clock.Advance(TimeSpan.FromDays(12));
        await device.RefreshAsync();
        Assert.False(device.AllowsWrite(out _));

        var result = await device.ActivateAsync(device.SignPerpetual(requestCode));

        Assert.True(result.IsSuccess, result.Error);
        Assert.True(result.Value!.IsActive);
        Assert.False(result.Value.IsTrial);
        Assert.True(device.AllowsWrite(out var error), error);
    }
}
