using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using CleverSys.Api.Hosting;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Auth;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// E2E على الخدمة الحقيقية: بنشغّل نفس ApiHost اللي الموبايل بيكلمه على بورت محلي
/// وقاعدة مؤقتة، وبنمشي مسار المستخدم من HTTP لآخره
/// (دخول → بيانات → صلاحيات → إقفال جهاز).
/// </summary>
public sealed class ApiE2EFixture : IAsyncLifetime
{
    private const string DbPrefix = "CleverSys_ApiE2E_";

    private string? _server;
    private string? _dbName;
    private bool _created;
    private WebApplication? _app;
    private string? _keyFile;

    public HttpClient Client { get; private set; } = null!;
    public string AdminUsername => AuthDefaults.AdminUsername;
    public string AdminPassword { get; } = "e2e-Admin-Pass-1";
    public string CashierUsername { get; private set; } = string.Empty;
    public string CashierPin { get; } = "4321";

    private string MasterConn =>
        $"Server={_server};Database=master;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=15";

    public IServiceScope CreateScope() => _app!.Services.CreateScope();

    public async Task InitializeAsync()
    {
        _server = Environment.GetEnvironmentVariable("CLEVERSYS_TEST_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(_server))
        {
            _server = @"localhost\SQLEXPRESS";
        }

        _dbName = DbPrefix + Guid.NewGuid().ToString("N")[..8];

        using (var master = new SqlConnection(MasterConn))
        {
            await master.OpenAsync();
            using var create = new SqlCommand($"CREATE DATABASE [{_dbName}];", master);
            await create.ExecuteNonQueryAsync();
        }

        _created = true;

        var connectionString =
            $"Server={_server};Database={_dbName};Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=30";

        Environment.SetEnvironmentVariable("CleverSys_Conn", connectionString);

        _keyFile = Path.Combine(Path.GetTempPath(), $"cleversys-e2e-{Guid.NewGuid():N}.key");
        var port = FreePort();

        _app = ApiHost.Create(new[]
        {
            $"--CleverSysApi:Port={port}",
            "--CleverSysApi:BindAddress=127.0.0.1",
            $"--CleverSysApi:SigningKeyFile={_keyFile}",
            $"--CleverSysApi:IdempotencyFile={Path.Combine(Path.GetTempPath(), $"cleversys-e2e-{Guid.NewGuid():N}.json")}",
            "--CleverSysApi:TokenHours=1",
        });

        await _app.StartAsync();

        Client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };

        // بيانات النظام + كلمة سر للأدمن + كاشير من غير صلاحيات زيادة.
        using var scope = _app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var admin = await db.Users.FirstAsync(u => u.Username == AuthDefaults.AdminUsername);
        admin.SetPasswordHash(hasher.Hash(AdminPassword));

        var suffix = Guid.NewGuid().ToString("N")[..6];
        CashierUsername = $"cashier-{suffix}";
        db.Users.Add(User.Create(CashierUsername, "كاشير اختبار", hasher.Hash(CashierPin), UserRole.Cashier));
        await db.SaveChangesAsync();
    }

    public async Task<HttpClient> LoginAsync(string username, string password, string deviceId = "e2e-device")
    {
        var response = await Client.PostAsJsonAsync("/api/auth/login", new
        {
            username,
            password,
            deviceId,
            deviceName = "E2E runner",
            platform = "windows",
        });

        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var token = json.GetProperty("token").GetString();

        var client = new HttpClient { BaseAddress = Client.BaseAddress };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();

        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }

        if (_keyFile is not null && File.Exists(_keyFile))
        {
            File.Delete(_keyFile);
        }

        Environment.SetEnvironmentVariable("CleverSys_Conn", null);

        if (!_created || _server is null || _dbName is null)
        {
            return;
        }

        SqlConnection.ClearAllPools();

        using var master = new SqlConnection(MasterConn);
        await master.OpenAsync();
        using var drop = new SqlCommand(
            $@"IF DB_ID('{_dbName}') IS NOT NULL
               BEGIN
                   ALTER DATABASE [{_dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                   DROP DATABASE [{_dbName}];
               END;",
            master);
        await drop.ExecuteNonQueryAsync();
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}

[CollectionDefinition("api-e2e")]
public sealed class ApiE2ECollection : ICollectionFixture<ApiE2EFixture>;

[Collection("api-e2e")]
public sealed class ApiEndToEndTests(ApiE2EFixture fixture)
{
    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_Returns401()
    {
        var response = await fixture.Client.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_ReturnsTokenAndSession_AndNoPasswordHash()
    {
        var response = await fixture.Client.PostAsJsonAsync("/api/auth/login", new
        {
            username = fixture.AdminUsername,
            password = fixture.AdminPassword,
            deviceId = "e2e-device-login",
            deviceName = "E2E runner",
            platform = "windows",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(fixture.AdminPassword, body);

        var json = JsonDocument.Parse(body).RootElement;
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("token").GetString()));
        Assert.NotEqual(Guid.Empty, json.GetProperty("sessionId").GetGuid());
    }

    [Fact]
    public async Task AuthorizedOwner_CanReadItemsAndDashboard()
    {
        using var client = await fixture.LoginAsync(fixture.AdminUsername, fixture.AdminPassword, "e2e-device-read");

        var items = await client.GetAsync("/api/sale/items?q=&limit=5");
        Assert.Equal(HttpStatusCode.OK, items.StatusCode);

        var dashboard = await client.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
    }

    [Fact]
    public async Task Cashier_OnManagerOnlyEndpoint_Gets403()
    {
        using var client = await fixture.LoginAsync(fixture.CashierUsername, fixture.CashierPin, "e2e-device-cashier");

        // قوائم اختيار السندات لصاحب المحل/المدير بس — الكاشير بياخد 403 برسالة عربية.
        var response = await client.GetAsync("/api/suppliers");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RevokedDevice_IsRejectedOnNextRequest()
    {
        using var client = await fixture.LoginAsync(fixture.AdminUsername, fixture.AdminPassword, "e2e-device-revoke");

        var before = await client.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        using (var scope = fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db.MobileSessions
                .Where(s => s.RevokedAtUtc == null && s.DeviceId == "e2e-device-revoke")
                .OrderByDescending(s => s.CreatedAt)
                .FirstAsync();
            session.Revoke("e2e");
            await db.SaveChangesAsync();
        }

        var after = await client.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task RevokedDevice_IsRejectedOnWriteEndpointsToo()
    {
        using var client = await fixture.LoginAsync(fixture.AdminUsername, fixture.AdminPassword, "e2e-device-revoke-write");

        using (var scope = fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var session = await db.MobileSessions
                .Where(s => s.RevokedAtUtc == null && s.DeviceId == "e2e-device-revoke-write")
                .OrderByDescending(s => s.CreatedAt)
                .FirstAsync();
            session.Revoke("e2e");
            await db.SaveChangesAsync();
        }

        // نقاط الكتابة مرفوضة برضه بعد إلغاء الجهاز — مش القراءة بس.
        var write = await client.PostAsJsonAsync("/api/expenses", new
        {
            expenseTypeId = Guid.NewGuid(),
            amount = 100m,
            description = "محاولة بعد الإلغاء",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, write.StatusCode);
    }

    [Fact]
    public async Task SettingsAndAuthResponses_NeverLeakSecrets()
    {
        using var client = await fixture.LoginAsync(fixture.AdminUsername, fixture.AdminPassword, "e2e-device-secrets");

        foreach (var path in new[] { "/api/sessions", "/api/dashboard", "/api/expenses/types" })
        {
            var response = await client.GetAsync(path);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                continue;
            }

            var body = (await response.Content.ReadAsStringAsync()).ToLowerInvariant();

            Assert.DoesNotContain("passwordhash", body);
            Assert.DoesNotContain("password_hash", body);
            Assert.DoesNotContain("secret", body);
            Assert.DoesNotContain("apikey", body);
            Assert.DoesNotContain("api_key", body);
            Assert.DoesNotContain("bearer ", body);
        }
    }
}
