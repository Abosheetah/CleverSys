using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Licensing;
using CleverSys.Domain.Entities;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Persistence.Repositories;
using CleverSys.Infrastructure.Services.Licensing;
using CleverSys.Shared;
using CleverSys.Shared.Licensing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Licensing.Tests.Support;

/// <summary>ساعة قابلة للضبط — نحرّكها بدل تغيير ساعة الجهاز في الاختبارات.</summary>
public sealed class FakeClock : IClock
{
    public FakeClock(DateTime utcNow) => UtcNow = utcNow;

    public DateTime UtcNow { get; set; }

    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);

    public void Set(DateTime utcNow) => UtcNow = utcNow;
}

public sealed class FakeDeviceIdentity(string deviceId) : IDeviceIdentity
{
    public string DeviceId { get; set; } = deviceId;
}

/// <summary>
/// بيئة الاختبار: قاعدة بيانات في الذاكرة + ملف سجل تجربة حقيقي في مجلد مؤقت + مفاتيح توقيع اختبارية.
/// تُستخدم لبناء أكثر من «جهاز» على نفس القاعدة ونفس السجل (اختبار نقل النسخة لجهاز آخر).
/// </summary>
public sealed class LicenseTestEnv : IDisposable
{
    private readonly InMemoryDatabaseRoot _root = new();
    private readonly string _tempDirectory =
        Path.Combine(Path.GetTempPath(), "cleversys-license-tests", Guid.NewGuid().ToString("N"));

    public LicenseTestEnv()
    {
        Keys = LicenseRsa.GenerateKeyPairPem();
        LedgerPath = Path.Combine(_tempDirectory, "trial.state");
    }

    public string DatabaseName { get; } = Guid.NewGuid().ToString("N");

    public string LedgerPath { get; }

    public (string PrivatePem, string PublicPem) Keys { get; }

    public static readonly DateTime DefaultStart = new(2026, 12, 19, 8, 0, 0, DateTimeKind.Utc);

    public LicenseTestHarness CreateHarness(string deviceId = "DEV-TEST-A", DateTime? now = null)
        => new(this, deviceId, now ?? DefaultStart, _root);

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
            // ملف مؤقت متبقٍ لا يفشل الاختبار.
        }
    }
}

/// <summary>جهاز واحد يعمل على قاعدة الاختبار: بوابته، ساعته، وسجل تجربته.</summary>
public sealed class LicenseTestHarness : IDisposable
{
    private readonly ServiceProvider _provider;

    public LicenseTestHarness(LicenseTestEnv env, string deviceId, DateTime now, InMemoryDatabaseRoot root)
    {
        Clock = new FakeClock(now);
        Device = new FakeDeviceIdentity(deviceId);
        LedgerStore = new FileTrialLedgerStore(env.LedgerPath);
        Keys = env.Keys;

        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(env.DatabaseName, root));
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IClock>(Clock);
        services.AddSingleton<IDeviceIdentity>(Device);
        services.AddSingleton<ITrialLedgerStore>(LedgerStore);
        services.AddSingleton<LicenseGate>();
        services.AddSingleton<ILicenseGate>(sp => sp.GetRequiredService<LicenseGate>());
        services.AddSingleton<ILicenseStateRefresher>(sp => sp.GetRequiredService<LicenseGate>());
        services.AddScoped<ILicenseVerifier>(_ => new TestLicenseVerifier(Keys.PublicPem));
        services.AddScoped<GetLicenseQueryHandler>();
        services.AddScoped<ActivateLicenseCommandHandler>();

        _provider = services.BuildServiceProvider();

        Gate = _provider.GetRequiredService<LicenseGate>();
    }

    public FakeClock Clock { get; }

    public FakeDeviceIdentity Device { get; }

    public FileTrialLedgerStore LedgerStore { get; }

    public LicenseGate Gate { get; }

    public (string PrivatePem, string PublicPem) Keys { get; }

    public TrialLedger? Ledger => LedgerStore.Load();

    public async Task<LicenseStatusDto> GetStatusAsync()
    {
        using var scope = _provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<GetLicenseQueryHandler>();
        var result = await handler.Handle(new GetLicenseQuery(), CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    public async Task<Result<LicenseStatusDto>> ActivateAsync(string activationCode)
    {
        using var scope = _provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ActivateLicenseCommandHandler>();
        return await handler.Handle(new ActivateLicenseCommand(activationCode), CancellationToken.None);
    }

    /// <summary>كود طلب هذه القاعدة (يُنشئ صف الترخيص عند أول قراءة).</summary>
    public async Task<string> RequestCodeAsync() => (await GetStatusAsync()).RequestCode;

    public string SignTrial(string requestCode, int days = 10, string? deviceId = null, string serial = "CSL-TRY-0001")
        => LicenseRsa.SignTrialActivationCode(
            serial,
            "مؤسسة الهدى",
            requestCode,
            deviceId ?? Device.DeviceId,
            days,
            Keys.PrivatePem);

    public string SignPerpetual(string requestCode, string serial = "CSL-0001")
        => LicenseRsa.SignActivationCode(serial, "مؤسسة الهدى", requestCode, Keys.PrivatePem);

    /// <summary>يعيد تقييم الترخيص كما يفعل البرنامج عند الإقلاع وبشكل دوري.</summary>
    public Task RefreshAsync() => Gate.RefreshAsync(CancellationToken.None);

    public bool AllowsWrite(out string? error) => Gate.AllowsWrite(out error);

    /// <summary>ينفّذ تعديلاً مباشراً على صف الترخيص (لمحاكاة استرجاع نسخة احتياطية أو عبث).</summary>
    public async Task EditLicenseAsync(Func<License, AppDbContext, Task> edit)
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var license = await db.Set<License>().FirstAsync();
        await edit(license, db);
        await db.SaveChangesAsync();
    }

    public void Dispose() => _provider.Dispose();
}

/// <summary>يتحقق بالمفتاح العام الاختباري بدل المفتاح المضمَّن في النسخة.</summary>
public sealed class TestLicenseVerifier(string publicKeyPem) : ILicenseVerifier
{
    public bool TryVerify(string activationCode, out LicenseClaim claim)
        => LicenseRsa.TryVerifyActivationCode(activationCode, publicKeyPem, out claim);
}
