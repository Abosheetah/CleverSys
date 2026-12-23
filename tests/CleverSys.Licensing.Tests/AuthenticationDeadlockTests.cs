using CleverSys.Application.Abstractions;
using CleverSys.Application.Common.Behaviors;
using CleverSys.Application.Features.Auth;
using CleverSys.Application.Features.Licensing;
using CleverSys.Application.Features.Sales;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Persistence.Repositories;
using CleverSys.Infrastructure.Services;
using CleverSys.Infrastructure.Services.Licensing;
using CleverSys.Licensing.Tests.Support;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Licensing.Tests;

/// <summary>
/// جهاز جديد غير مفعّل (أو نسخة انتهت تجربتها): البرنامج لا يعمل إلا بعد إدخال كود التفعيل،
/// وكود التفعيل لا يُدخَل إلا من شاشة الترخيص، والشاشة لا تُفتح إلا لو قدر المستخدم
/// يعيّن كلمة السر ويسجّل الدخول. أي حلقة مقفولة في هذه السلسلة تعني جهازاً لا يمكن تفعيله.
///
/// الاختبارات هنا تشغّل البوابة الحقيقية (PermissionBehavior + LicenseGate) مع المعالجات
/// الحقيقية على قاعدة في الذاكرة، فتُثبت أن السلسلة كاملة تعمل على جهاز غير مفعّل.
/// </summary>
public sealed class AuthenticationDeadlockTests
{
    /// <summary>مستخدم غير مسجّل دخول — نفس حالة شاشة الدخول: بلا دور وبلا صلاحيات.</summary>
    private sealed class AnonymousUser : ICurrentUser
    {
        public Guid? UserId => null;
        public string? Username => null;
        public UserRole? Role => null;
        public long PermissionFlags => 0;
        public bool IsAuthenticated => false;

        public bool HasPermission(SystemPermission permission) => false;

        public void SetSession(Guid? userId, string? username, UserRole? role = null, long permissionFlags = 0)
        {
        }

        public void Clear()
        {
        }
    }

    /// <summary>مستخدم مسجّل دخول بكل الصلاحيات — لاختبار بوابة الترخيص وحدها.</summary>
    private sealed class AuthorizedUser : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public string? Username => AuthDefaults.AdminUsername;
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

    /// <summary>جهاز واحد جديد: قاعدة في الذاكرة، بوابة ترخيص حقيقية، وحساب مدير بلا كلمة سر.</summary>
    private sealed class UnactivatedDevice : IDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly string _directory;

        public UnactivatedDevice()
        {
            _directory = Path.Combine(Path.GetTempPath(), "cleversys-auth-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);

            Clock = new FakeClock(new DateTime(2026, 12, 21, 18, 0, 0, DateTimeKind.Utc));
            Device = new FakeDeviceIdentity("DEV-FRESH-01");

            var services = new ServiceCollection();
            var databaseName = Guid.NewGuid().ToString("N");
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(databaseName));
            services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddSingleton<IClock>(Clock);
            services.AddSingleton<IDeviceIdentity>(Device);
            services.AddSingleton<ITrialLedgerStore>(new FileTrialLedgerStore(Path.Combine(_directory, "trial.state")));
            services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
            services.AddScoped<SessionCurrentUser>();
            services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<SessionCurrentUser>());
            services.AddSingleton<LicenseGate>();
            services.AddSingleton<ILicenseGate>(sp => sp.GetRequiredService<LicenseGate>());
            services.AddScoped<GetLicenseQueryHandler>();
            services.AddScoped<SetInitialAdminPasswordCommandHandler>();
            services.AddScoped<ChangeAdminPasswordCommandHandler>();
            services.AddScoped<LoginCommandHandler>();

            _provider = services.BuildServiceProvider();
            Gate = _provider.GetRequiredService<LicenseGate>();

            // أول تشغيل: حساب المدير يُنشأ بلا كلمة سر (نفس ما يفعله DbSeeder).
            using var scope = _provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(User.Create(AuthDefaults.AdminUsername, "مدير النظام", passwordHash: null, UserRole.Admin));
            db.SaveChanges();
        }

        public FakeClock Clock { get; }

        public FakeDeviceIdentity Device { get; }

        public LicenseGate Gate { get; }

        /// <summary>يقيّم البوابة كما يفعل البرنامج عند الإقلاع — النسخة غير مفعّلة.</summary>
        public Task RefreshLicenseAsync() => Gate.RefreshAsync(CancellationToken.None);

        public async Task<LicenseStatusDto> GetLicenseStatusAsync()
        {
            using var scope = _provider.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<GetLicenseQueryHandler>()
                .Handle(new GetLicenseQuery(), CancellationToken.None);
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }

        public async Task<Result> SetInitialPasswordAsync(string password)
        {
            using var scope = _provider.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<SetInitialAdminPasswordCommandHandler>();
            var request = new SetInitialAdminPasswordCommand(password, password);
            var behavior = new PermissionBehavior<SetInitialAdminPasswordCommand, Result>(
                scope.ServiceProvider.GetRequiredService<ICurrentUser>(),
                Gate);

            return await behavior.Handle(
                request,
                _ => handler.Handle(request, CancellationToken.None),
                CancellationToken.None);
        }

        public async Task<Result<SessionDto>> LoginAsync(string username, string password)
        {
            using var scope = _provider.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<LoginCommandHandler>();
            var request = new LoginCommand(username, password);
            var behavior = new PermissionBehavior<LoginCommand, Result<SessionDto>>(
                scope.ServiceProvider.GetRequiredService<ICurrentUser>(),
                Gate);

            return await behavior.Handle(
                request,
                _ => handler.Handle(request, CancellationToken.None),
                CancellationToken.None);
        }

        /// <summary>دخول ثم تغيير كلمة السر في نفس الجلسة — كما يحدث من شاشة المستخدمين.</summary>
        public async Task<Result> ChangePasswordAfterLoginAsync(string currentPassword, string newPassword)
        {
            using var scope = _provider.CreateScope();
            var user = scope.ServiceProvider.GetRequiredService<ICurrentUser>();

            var loginHandler = scope.ServiceProvider.GetRequiredService<LoginCommandHandler>();
            var loginRequest = new LoginCommand(AuthDefaults.AdminUsername, currentPassword);
            var loginBehavior = new PermissionBehavior<LoginCommand, Result<SessionDto>>(user, Gate);
            var login = await loginBehavior.Handle(
                loginRequest,
                _ => loginHandler.Handle(loginRequest, CancellationToken.None),
                CancellationToken.None);
            Assert.True(login.IsSuccess, login.Error);

            var handler = scope.ServiceProvider.GetRequiredService<ChangeAdminPasswordCommandHandler>();
            var request = new ChangeAdminPasswordCommand(currentPassword, newPassword);
            var behavior = new PermissionBehavior<ChangeAdminPasswordCommand, Result>(user, Gate);

            return await behavior.Handle(
                request,
                _ => handler.Handle(request, CancellationToken.None),
                CancellationToken.None);
        }

        /// <summary>أي أمر كتابة عادي (بيع) — يمثل كل ما يجب أن يبقى مرفوضاً على نسخة غير مفعّلة.</summary>
        public Task<Result> TryWriteAsync()
        {
            // مستخدم مسجّل دخول وله كل الصلاحيات: لو رُفض الأمر فسببه بوابة الترخيص وحدها.
            var behavior = new PermissionBehavior<ProbeSaleCommand, Result>(new AuthorizedUser(), Gate);
            return behavior.Handle(
                new ProbeSaleCommand("بيع"),
                _ => Task.FromResult(new Result()),
                CancellationToken.None);
        }

        public void Dispose()
        {
            _provider.Dispose();
            try
            {
                if (Directory.Exists(_directory))
                {
                    Directory.Delete(_directory, recursive: true);
                }
            }
            catch (IOException)
            {
                // ملف مؤقت متبقٍ لا يفشل الاختبار.
            }
        }
    }

    [Fact]
    public async Task NonActivatedDevice_StillRefusesWriteCommands()
    {
        using var device = new UnactivatedDevice();
        await device.RefreshLicenseAsync();

        Assert.False(device.Gate.AllowsWrite(out var reason));
        Assert.Contains("للقراءة والطباعة", reason!);

        var result = await device.TryWriteAsync();

        Assert.False(result.IsSuccess);
        Assert.Contains("للقراءة والطباعة", result.Error);
    }

    [Fact]
    public async Task NonActivatedDevice_AllowsSettingTheFirstAdminPasswordAndLoggingIn()
    {
        using var device = new UnactivatedDevice();
        await device.RefreshLicenseAsync();

        // النسخة غير مفعّلة: الكتابة ممنوعة، لكن الدخول وتعيين أول كلمة سر لازم يشتغلوا.
        Assert.False(device.Gate.AllowsWrite(out _));

        var setPassword = await device.SetInitialPasswordAsync("Clever-2026");
        Assert.True(setPassword.IsSuccess, setPassword.Error);

        var login = await device.LoginAsync(AuthDefaults.AdminUsername, "Clever-2026");
        Assert.True(login.IsSuccess, login.Error);
        Assert.Equal(AuthDefaults.AdminUsername, login.Value!.Username);
        Assert.Equal(UserRole.Admin, login.Value.Role);
    }

    [Fact]
    public async Task NonActivatedDevice_AllowsChangingTheAdminPassword()
    {
        using var device = new UnactivatedDevice();
        await device.RefreshLicenseAsync();

        var setPassword = await device.SetInitialPasswordAsync("Clever-2026");
        Assert.True(setPassword.IsSuccess, setPassword.Error);

        var changed = await device.ChangePasswordAfterLoginAsync("Clever-2026", "Clever-2027");
        Assert.True(changed.IsSuccess, changed.Error);

        var loginWithOld = await device.LoginAsync(AuthDefaults.AdminUsername, "Clever-2026");
        Assert.False(loginWithOld.IsSuccess);

        var loginWithNew = await device.LoginAsync(AuthDefaults.AdminUsername, "Clever-2027");
        Assert.True(loginWithNew.IsSuccess, loginWithNew.Error);
    }

    [Fact]
    public async Task NonActivatedDevice_ShowsTheLicenseScreenDataBeforeLogin()
    {
        using var device = new UnactivatedDevice();
        await device.RefreshLicenseAsync();

        // شاشة الترخيص تعمل بسؤال قراءة: لا تمر ببوابة الأوامر ولا تحتاج جلسة.
        Assert.False(CommandPermissionMap.IsCommand(typeof(GetLicenseQuery)));

        var status = await device.GetLicenseStatusAsync();

        Assert.False(status.IsActive);
        Assert.True(status.IsReadOnly);
        Assert.False(string.IsNullOrWhiteSpace(status.RequestCode));
        Assert.Equal(device.Device.DeviceId, status.DeviceId);
        Assert.Equal(LicenseEvaluator.ReasonNotActivated, status.ReadOnlyReason);
    }

    [Fact]
    public void AuthenticationCommands_AreMarkedLicenseExempt()
    {
        var exempt = new[]
        {
            typeof(LoginCommand),
            typeof(SetInitialAdminPasswordCommand),
            typeof(ChangeAdminPasswordCommand),
        };

        foreach (var command in exempt)
        {
            Assert.True(
                command.IsDefined(typeof(LicenseExemptAttribute), inherit: false),
                $"الأمر {command.Name} لازم يكون مستثنى من بوابة الترخيص وإلا قفلت النسخة الباب على نفسها.");
        }
    }

    [Fact]
    public void FirstAdminPasswordCommand_DoesNotNeedAPermissionGate()
    {
        // يُنفَّذ قبل وجود أي جلسة: بوابة الصلاحيات ما كانتش هتلاقي مستخدماً يملك «المستخدمون».
        Assert.True(
            typeof(SetInitialAdminPasswordCommand).IsDefined(typeof(NoPermissionGateAttribute), inherit: false));
        Assert.Equal(GateDecisionKind.System, CommandPermissionMap.Resolve(typeof(SetInitialAdminPasswordCommand)).Kind);
        Assert.False(CommandPermissionMap.IsCommand(typeof(GetFirstRunStateQuery)));
    }
}
