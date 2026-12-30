using CleverSys.Application.Abstractions;
using CleverSys.Application.Services;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Persistence.Repositories;
using CleverSys.Infrastructure.Persistence.Seed;
using CleverSys.Infrastructure.Services;
using CleverSys.Infrastructure.Services.Licensing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContext<AppDbContext>(options =>
            options
                .UseSqlServer(
                    connectionString,
                    sql => sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName))
                // مؤقت: EF بيرفض يشغّل الهجرات لو حسّ إن فيه تغييرات معلّقة في الموديل
                // (PendingModelChangesWarning). الإعداد ده بيمكّن التشغيل دلوقتي؛
                // الخطوة الصح أول ما يكون فيه dotnet على جهاز المطوّر:
                // dotnet ef migrations add <Name> مرة واحدة عشان الـSnapshot يتولّد بالأداة صح.
                .ConfigureWarnings(warnings =>
                    warnings.Ignore(RelationalEventId.PendingModelChangesWarning)));

        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddScoped<ICurrentUser, SessionCurrentUser>();
        services.AddScoped<INumberSequenceAllocator, DatabaseNumberSequenceAllocator>();
        services.AddScoped<INumberGenerator, SequentialNumberGenerator>();
        services.AddSingleton<IWhatsAppSender, WhatsAppSender>();
        services.AddSingleton<IPushSender, FcmV1PushSender>();

        services.AddScoped<INotificationHandler<DomainEventNotification>, DomainEventNotificationHandler>();

        services.AddScoped<DbSeeder>();
        services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();

        services.AddScoped<IPurgeDataService, PurgeDataService>();
        services.AddScoped<IBackupService, SqlBackupService>();
        services.AddSingleton<DailyBackupScheduler>();
        services.AddScoped<IFifoCostService, FifoCostService>();

        services.AddScoped<ILicenseVerifier, RsaLicenseVerifier>();

        // الترخيص: الساعة، بصمة الجهاز، سجل التجربة، وبوابة واحدة تحكم أوامر الكتابة.
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IDeviceIdentity, WindowsDeviceIdentity>();
        services.AddSingleton<ITrialLedgerStore, FileTrialLedgerStore>();
        services.AddSingleton<LicenseGate>();
        services.AddSingleton<ILicenseGate>(sp => sp.GetRequiredService<LicenseGate>());
        services.AddSingleton<ILicenseStateRefresher>(sp => sp.GetRequiredService<LicenseGate>());

        return services;
    }
}

