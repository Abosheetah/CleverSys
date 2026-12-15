using CleverSys.Application;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Entities;
using CleverSys.Infrastructure;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

public sealed class TestFixture : IAsyncLifetime
{
    // سيرفر الاختبار: افتراضياً SQL Express المحلي على جهاز المطوّر، وبيتغيّر في CI
    // عن طريق متغير البيئة CLEVERSYS_TEST_SQL_SERVER (مثلاً (localdb)\MSSQLLocalDB).
    private static readonly string ServerName = ResolveServerName();

    private static string ResolveServerName()
    {
        var configured = Environment.GetEnvironmentVariable("CLEVERSYS_TEST_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            return @"localhost\SQLEXPRESS";
        }

        // حماية: الاختبارات بتنشئ وتمسح قاعدة ثابتة الاسم، فممنوع تتوجه لسيرفر بعيد.
        // مسموح بس LocalDB أو سيرفر محلي على نفس الجهاز.
        var normalized = configured.Trim();
        var isLocal =
            normalized.Contains("(localdb)", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith(@".\", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("(local)", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals(".", StringComparison.OrdinalIgnoreCase);

        if (!isLocal)
        {
            throw new InvalidOperationException(
                "CLEVERSYS_TEST_SQL_SERVER لازم يكون LocalDB أو سيرفر محلي — الاختبارات بتنشئ وتمسح قاعدة بيانات.");
        }

        return normalized;
    }

    private static string MasterConn =>
        $"Server={ServerName};Database=master;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=15";

    private const string DefaultDbName = "CleverSys_IntegrationTests";
    private const string CiDbNamePrefix = "CleverSys_IntegrationTests_CI_";

    // في وضع CI لازم اسم قاعدة فريد بالبادئة دي — عشان الاختبارات ما تمسحش قاعدة مطوّر.
    private static readonly bool IsCiMode =
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CLEVERSYS_TEST_SQL_SERVER"));

    private static readonly string DbName = ResolveDbName();

    private static string ResolveDbName()
    {
        var configured = Environment.GetEnvironmentVariable("CLEVERSYS_TEST_DB_NAME");
        if (!IsCiMode)
        {
            return DefaultDbName;
        }

        var name = (configured ?? string.Empty).Trim();
        if (!name.StartsWith(CiDbNamePrefix, StringComparison.Ordinal) || name.Length <= CiDbNamePrefix.Length)
        {
            throw new InvalidOperationException(
                $"اسم قاعدة الاختبار في CI لازم يبدأ بـ {CiDbNamePrefix} — الاختبارات بتنشئ القاعدة وتمسحها.");
        }

        foreach (var ch in name)
        {
            if (!char.IsLetterOrDigit(ch) && ch != '_')
            {
                throw new InvalidOperationException("اسم قاعدة الاختبار لازم يكون حروف وأرقام وشرطة سفلية بس.");
            }
        }

        return name;
    }

    public ServiceProvider Services { get; private set; } = null!;
    public string ConnectionString { get; private set; } = null!;
    public Guid AdminUserId { get; private set; }

    public async Task InitializeAsync()
    {
        using (var master = new SqlConnection(MasterConn))
        {
            await master.OpenAsync();
            using var drop = new SqlCommand(
                $@"
IF DB_ID('{DbName}') IS NOT NULL
BEGIN
    ALTER DATABASE [{DbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [{DbName}];
END;",
                master);
            await drop.ExecuteNonQueryAsync();
        }

        ConnectionString =
            $"Server={ServerName};Database={DbName};Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=30";

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(ConnectionString);
        Services = services.BuildServiceProvider();

        using (var scope = Services.CreateScope())
        {
            var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
            await initializer.InitializeAsync();

            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var admin = await context.Users.FirstAsync(u => u.Username == "admin");
            AdminUserId = admin.Id;
        }
    }

    public async Task DisposeAsync()
    {
        await Services.DisposeAsync();

        using var master = new SqlConnection(MasterConn);
        await master.OpenAsync();
        using var cmd = new SqlCommand(
            $@"
IF DB_ID('{DbName}') IS NOT NULL
BEGIN
    ALTER DATABASE [{DbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [{DbName}];
END;",
            master);
        await cmd.ExecuteNonQueryAsync();
    }

    public IServiceScope CreateScope()
    {
        var scope = Services.CreateScope();
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<CleverSys.Application.Abstractions.ICurrentUser>();
        session.SetSession(AdminUserId, "admin", CleverSys.Domain.Enums.UserRole.Admin, long.MaxValue);
        return scope;
    }

    /// <summary>يفتح وردية للأدمن إن لم تكن مفتوحة بالفعل (يتحمل تشغيل الاختبارات بتتابع على قاعدة بيانات مشتركة).</summary>
    public async Task EnsureShiftOpenAsync(IServiceScope scope)
    {
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var open = await sender.Send(new GetOpenShiftQuery(AdminUserId));
        if (open.IsSuccess && open.Value is null)
        {
            await sender.Send(new OpenShiftCommand(AdminUserId, OpeningBalance: 0m));
        }
    }
}

[CollectionDefinition("db")]
public sealed class DbCollection : ICollectionFixture<TestFixture>;
