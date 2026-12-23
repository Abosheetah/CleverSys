using System.Net;
using System.Net.Sockets;
using CleverSys.Api.Hosting;

namespace CleverSys.Api.Tests;

/// <summary>
/// الخدمة جوّه البرنامج: بتفتح المنفذ عند الطلب، بترد على المسار الجذري، بتتقفل عند الإيقاف،
/// وبترجّع رسالة عربية واضحة لو المنفذ مشغول. الاختبار بيسمع على 127.0.0.1 مش 0.0.0.0
/// عشان ما يفتحش منفذ على الشبكة وقت الاختبارات.
/// </summary>
public sealed class MobileApiServerTests : IDisposable
{
    private readonly string _dataDir = Path.Combine(Path.GetTempPath(), "cleversys-api-tests", Guid.NewGuid().ToString("N"));

    public MobileApiServerTests()
    {
        Directory.CreateDirectory(_dataDir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dataDir, recursive: true);
        }
        catch (IOException)
        {
            // ملف مقفول من عملية الاختبار نفسها — مش مشكلة.
        }
    }

    private ApiHostOptions LoopbackOptions() => new()
    {
        BindAddress = "127.0.0.1",
        ConnectionString = @"Server=localhost;Database=CleverSys;Trusted_Connection=True;TrustServerCertificate=True",
        ContentRootPath = _dataDir,
        SigningKeyFile = Path.Combine(_dataDir, "api-signing.key"),
        IdempotencyFile = Path.Combine(_dataDir, "api-idempotency.json"),
    };

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    [Fact]
    public async Task Starts_serves_the_api_and_stops_again()
    {
        var port = FreePort();
        await using var server = new MobileApiServer(LoopbackOptions());

        var start = await server.StartAsync(port);
        Assert.True(start.Started, start.Error);
        Assert.True(server.IsRunning);

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var response = await http.GetAsync($"http://127.0.0.1:{port}/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("CleverSys API", await response.Content.ReadAsStringAsync());

        await server.StopAsync();
        Assert.False(server.IsRunning);

        await Assert.ThrowsAnyAsync<Exception>(() => http.GetAsync($"http://127.0.0.1:{port}/"));
    }

    [Fact]
    public async Task Second_start_does_not_open_another_port()
    {
        var port = FreePort();
        await using var server = new MobileApiServer(LoopbackOptions());

        Assert.True((await server.StartAsync(port)).Started);
        var again = await server.StartAsync(port);

        Assert.True(again.Started);
        Assert.Equal(port, server.Port);

        await server.StopAsync();
    }

    [Fact]
    public async Task Reports_a_busy_port_with_a_clear_message()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        try
        {
            await using var server = new MobileApiServer(LoopbackOptions());
            var result = await server.StartAsync(port);

            Assert.False(result.Started);
            Assert.False(server.IsRunning);
            Assert.NotNull(result.Error);
            Assert.Contains(port.ToString(), result.Error);
        }
        finally
        {
            listener.Stop();
        }
    }
}
