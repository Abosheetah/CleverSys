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
    private const string MasterConn =
        "Server=localhost\\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=15";

    private const string DbName = "CleverSys_IntegrationTests";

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
            $"Server=localhost\\SQLEXPRESS;Database={DbName};Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=30";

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