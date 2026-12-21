using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Licensing;
using CleverSys.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CleverSys.Infrastructure.Services.Licensing;

/// <summary>
/// بوابة الترخيص الفعلية: تقرأ حالة الترخيص مرة عند الإقلاع وبعد كل تفعيل وبشكل دوري،
/// ثم تجيب على كل أمر كتابة من الذاكرة (بلا استعلام قاعدة بيانات لكل عملية بيع).
///
/// التقييم نفسه في <see cref="LicenseEvaluator"/> حتى تكون الشاشة والبوابة على نفس القواعد.
/// </summary>
public sealed class LicenseGate : ILicenseGate, ILicenseStateRefresher
{
    /// <summary>أقل مدة بين كتابتين لآخر وقت شوهد فيه البرنامج — لا نكتب في القاعدة مع كل فحص.</summary>
    private static readonly TimeSpan WatermarkSaveInterval = TimeSpan.FromMinutes(30);

    private readonly IServiceScopeFactory _scopes;
    private readonly IClock _clock;
    private readonly IDeviceIdentity _device;
    private readonly ITrialLedgerStore _ledgerStore;
    private readonly ILogger<LicenseGate>? _logger;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);

    private License? _license;
    private TrialLedger? _ledger;
    private bool _evaluated;

    public LicenseGate(
        IServiceScopeFactory scopes,
        IClock clock,
        IDeviceIdentity device,
        ITrialLedgerStore ledgerStore,
        ILogger<LicenseGate>? logger = null)
    {
        _scopes = scopes;
        _clock = clock;
        _device = device;
        _ledgerStore = ledgerStore;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool AllowsWrite(out string? error)
    {
        // قبل أول تقييم (إقلاع لم تنتهِ تهيئته بعد) لا نمنع العمل: قاعدة بيانات غير مهيأة
        // تعني أن البرنامج لا يعمل أصلاً، وليست سبباً لإغلاقه في وجه العميل.
        if (!_evaluated)
        {
            error = null;
            return true;
        }

        var state = LicenseEvaluator.Evaluate(_license, _ledger, _clock.UtcNow, _device.DeviceId);
        if (state.IsUsable)
        {
            error = null;
            return true;
        }

        error = state.BlockReason;
        return false;
    }

    /// <summary>الحالة الحالية كما تحسبها البوابة (بعد آخر تقييم).</summary>
    public LicenseState CurrentState =>
        LicenseEvaluator.Evaluate(_license, _ledger, _clock.UtcNow, _device.DeviceId);

    /// <inheritdoc />
    public async Task RefreshAsync(CancellationToken ct = default)
    {
        await _refreshGate.WaitAsync(ct).ConfigureAwait(false);

        try
        {
            using var scope = _scopes.CreateScope();
            var licenses = scope.ServiceProvider.GetRequiredService<IRepository<License>>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var license = await licenses.GetAsync(l => !l.IsDeleted, ct).ConfigureAwait(false);
            var now = _clock.UtcNow;
            var deviceId = _device.DeviceId;

            var (ledger, rolledBack) = AdvanceLedger(now, deviceId);

            if (license is not null && await AdvanceWatermarkAsync(license, licenses, unitOfWork, now, rolledBack, ct)
                    .ConfigureAwait(false))
            {
                // لا شيء آخر مطلوب: الحفظ تم داخل الدالة.
            }

            _license = license;
            _ledger = ledger;
            _evaluated = true;
        }
        catch (Exception ex)
        {
            // نُبقي آخر حالة معروفة بدل تحويل خطأ عابر في القاعدة إلى قفل للبرنامج.
            _logger?.LogWarning(ex, "تعذر تحديث حالة الترخيص.");
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    /// <summary>يحدّث سجل التجربة: تقدّم آخر وقت، واكتشاف رجوع الساعة للخلف.</summary>
    private (TrialLedger Ledger, bool RolledBack) AdvanceLedger(DateTime now, string deviceId)
    {
        var existing = _ledgerStore.Load();

        if (existing is null || !string.Equals(existing.DeviceId, deviceId, StringComparison.Ordinal))
        {
            // أول تشغيل على هذا الجهاز (أو تغيّر الجهاز): سجل جديد يبدأ الآن.
            var fresh = new TrialLedger(deviceId, null, now, now, 0);
            _ledgerStore.Save(fresh);
            return (fresh, false);
        }

        var rolledBack = now < existing.LastSeenUtc - LicenseEvaluator.ClockRollbackTolerance;
        var rollbackCount = rolledBack ? existing.ClockRollbackCount + 1 : existing.ClockRollbackCount;
        var lastSeen = now > existing.LastSeenUtc ? now : existing.LastSeenUtc;

        if (!rolledBack && now <= existing.LastSeenUtc + WatermarkSaveInterval)
        {
            return (existing, false);
        }

        var updated = existing with { LastSeenUtc = lastSeen, ClockRollbackCount = rollbackCount };
        _ledgerStore.Save(updated);
        return (updated, rolledBack);
    }

    /// <summary>يقدّم الحاجز الزمني في القاعدة، ويسجّل محاولة رجوع الساعة عند اكتشافها.</summary>
    private static async Task<bool> AdvanceWatermarkAsync(
        License license,
        IRepository<License> licenses,
        IUnitOfWork unitOfWork,
        DateTime now,
        bool rolledBack,
        CancellationToken ct)
    {
        var due = license.LastSeenUtc is null
                  || now > license.LastSeenUtc.Value + WatermarkSaveInterval;

        if (!rolledBack && !due)
        {
            return false;
        }

        if (rolledBack)
        {
            license.NoteClockRollback();
        }

        license.NoteSeen(now);
        licenses.Update(license);
        await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
        return true;
    }
}
