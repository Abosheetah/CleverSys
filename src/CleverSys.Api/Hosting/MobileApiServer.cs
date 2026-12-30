using System.Net.Sockets;
using Microsoft.AspNetCore.Connections;

namespace CleverSys.Api.Hosting;

/// <summary>نتيجة محاولة تشغيل الخدمة — الخطأ نص عربي جاهز للعرض في الشاشة.</summary>
public sealed record MobileServerStartResult(bool Started, string? Error);

/// <summary>
/// خدمة الموبايل وهي شغالة جوه برنامج سطح المكتب نفسه (Kestrel داخل العملية).
/// ليه جوّه البرنامج مش عملية تانية؟ عشان مفيش نافذة سوداء يسيبتها مفتوحة، والسيرفر بيقفل
/// مع البرنامج تلقائيًا، وبيقرأ نفس قاعدة البيانات اللي البرنامج شغال عليها.
/// مفيش تشغيل تلقائي: المنفذ بيتفتح بس لما صاحب المحل يدوس «تشغيل السيرفر».
/// </summary>
public sealed class MobileApiServer : IMobileApiRuntime, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ApiHostOptions _options;

    private WebApplication? _app;
    private int _port = MobileAddressResolver.DefaultPort;

    public MobileApiServer()
        : this(new ApiHostOptions())
    {
    }

    public MobileApiServer(ApiHostOptions options)
    {
        _options = options ?? new ApiHostOptions();
    }

    /// <summary>هل الخدمة شغالة دلوقتي؟</summary>
    public bool IsRunning => _app is not null;

    /// <summary>المنفذ اللي الخدمة بتسمع عليه (5080 افتراضيًا).</summary>
    public int Port => _port;

    /// <summary>تشغيل الخدمة. لو شغالة بالفعل بيرجع نجاح بدون فتح منفذ تاني.</summary>
    public async Task<MobileServerStartResult> StartAsync(int port = MobileAddressResolver.DefaultPort, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_app is not null)
            {
                return new MobileServerStartResult(true, null);
            }

            var app = ApiHost.Create(
                Array.Empty<string>(),
                _options with
                {
                    Port = port,
                    // الخدمة لازم تسمع على واجهة الشبكة (Tailscale أو الواي فاي) مش على localhost بس.
                    BindAddress = string.IsNullOrWhiteSpace(_options.BindAddress) ? "0.0.0.0" : _options.BindAddress,
                });

            try
            {
                await app.StartAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await SafeDisposeAsync(app).ConfigureAwait(false);
                return new MobileServerStartResult(false, DescribeStartFailure(ex, port));
            }

            _app = app;
            _port = port;
            return new MobileServerStartResult(true, null);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>إيقاف الخدمة وقفل المنفذ. آمن لو كانت متوقفة أصلًا.</summary>
    public async Task StopAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var app = _app;
            _app = null;

            if (app is null)
            {
                return;
            }

            try
            {
                await app.StopAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // إيقاف بطيء مش سبب يمنع قفل المنفذ — التخلص من التطبيق تحته بيقفله.
            }

            await SafeDisposeAsync(app).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _gate.Dispose();
    }

    private static async Task SafeDisposeAsync(WebApplication app)
    {
        try
        {
            await app.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // التخلص من مضيف فاشل مش المفروض يرمي في وش الشاشة.
        }
    }

    private static string DescribeStartFailure(Exception ex, int port)
    {
        if (IsAddressInUse(ex))
        {
            return $"المنفذ {port} مشغول: يا إما الخدمة شغالة بالفعل في نافذة تانية (run-api.bat)، يا إما برنامج تاني واخد المنفذ. اقفله وجرّب تاني.";
        }

        return $"تعذر تشغيل السيرفر: {ex.Message}";
    }

    private static bool IsAddressInUse(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is AddressInUseException)
            {
                return true;
            }

            if (current is SocketException socket && socket.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                return true;
            }

            if (current.Message.Contains("address already in use", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
