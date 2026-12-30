using System.Globalization;
using System.Net;
using System.Text.Encodings.Web;
using CleverSys.Api.Contracts;
using CleverSys.Api.Endpoints;
using CleverSys.Api.Security;
using CleverSys.Application;
using CleverSys.Infrastructure;
using CleverSys.Infrastructure.Persistence;

namespace CleverSys.Api.Hosting;

/// <summary>
/// إعدادات مضيف الخدمة. كلها اختيارية: من غيرها الخدمة بتشتغل زي ما كانت (appsettings.json / متغيرات البيئة).
/// برنامج سطح المكتب بيبعت اللي محتاجه صراحة (منفذ، قاعدة البيانات، مكان ملفات المفتاح والتكرار)
/// عشان الخدمة اللي جوّاه تشتغل بنفس قاعدة بيانات البرنامج ومكان كتابة مسموح له.
/// </summary>
public sealed record ApiHostOptions
{
    /// <summary>منفذ الاستماع — بيتغلّب على appsettings.json.</summary>
    public int? Port { get; init; }

    /// <summary>عنوان الاستماع (0.0.0.0 يعني كل واجهات الشبكة) — بيتغلّب على appsettings.json.</summary>
    public string? BindAddress { get; init; }

    /// <summary>سلسلة اتصال قاعدة البيانات. لو فاضية بنقرأ CleverSys_Conn ثم appsettings ثم الافتراضي.</summary>
    public string? ConnectionString { get; init; }

    /// <summary>جذر المحتوى (مكان appsettings.json والملفات النسبية). الافتراضي: مجلد التطبيق.</summary>
    public string? ContentRootPath { get; init; }

    /// <summary>مسار ملف مفتاح توقيع التوكن — لازم يكون مكان قابل للكتابة.</summary>
    public string? SigningKeyFile { get; init; }

    /// <summary>مسار ملف منع تكرار السندات — لازم يكون مكان قابل للكتابة.</summary>
    public string? IdempotencyFile { get; init; }
}

/// <summary>
/// مُنشئ خدمة الموبايل (CleverSys.Api) كمكوّن واحد مشترك بين:
/// - التشغيل من سطر الأوامر (run-api.bat / dotnet run) من Program.cs،
/// - التشغيل من داخل برنامج سطح المكتب عبر <see cref="MobileApiServer"/>.
/// مفيش منطق جديد هنا: نفس التسجيلات ونفس نقاط النهاية اللي كانت في Program.cs.
/// </summary>
public static class ApiHost
{
    /// <summary>المنفذ الافتراضي لو مفيش إعداد في أي مكان.</summary>
    public const int DefaultPort = 5080;

    public static WebApplication Create(string[] args, ApiHostOptions? options = null)
    {
        options ??= new ApiHostOptions();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = options.ContentRootPath ?? AppContext.BaseDirectory,
        });

        // التجاوزات بتتضاف بعد appsettings.json، فآخر قيمة هي اللي تكسب.
        var overrides = new Dictionary<string, string?>();
        if (options.Port is > 0 and <= 65535)
        {
            overrides["CleverSysApi:Port"] = options.Port.Value.ToString(CultureInfo.InvariantCulture);
        }

        if (!string.IsNullOrWhiteSpace(options.BindAddress))
        {
            overrides["CleverSysApi:BindAddress"] = options.BindAddress;
        }

        if (!string.IsNullOrWhiteSpace(options.SigningKeyFile))
        {
            overrides["CleverSysApi:SigningKeyFile"] = options.SigningKeyFile;
        }

        if (!string.IsNullOrWhiteSpace(options.IdempotencyFile))
        {
            overrides["CleverSysApi:IdempotencyFile"] = options.IdempotencyFile;
        }

        if (overrides.Count > 0)
        {
            builder.Configuration.AddInMemoryCollection(overrides);
        }

        // نفس اسم متغير البيئة اللي بيستخدمه برنامج سطح المكتب (CleverSys_Conn)
        // عشان السيرفر يقرأ من نفس قاعدة البيانات بدون إعداد إضافي.
        var connectionString = options.ConnectionString;
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = Environment.GetEnvironmentVariable("CleverSys_Conn");
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = builder.Configuration.GetConnectionString("CleverSys");
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = @"Server=localhost\SQLEXPRESS;Database=CleverSys;Trusted_Connection=True;TrustServerCertificate=True";
        }

        builder.Services.AddApplication();
        builder.Services.AddInfrastructure(connectionString);

        builder.Services.AddSingleton<ApiTokenService>();
        builder.Services.AddSingleton<LoginThrottle>();
        builder.Services.AddSingleton<IdempotencyStore>();
        builder.Services.AddSingleton<CleverSys.Api.Storage.ReceiptImageStore>();

        // عشان العربي يطلع مقروء في استجابات الـ JSON (بدون \uXXXX)
        builder.Services.ConfigureHttpJsonOptions(json =>
        {
            json.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
        });

        // الربط الصريح بـ Kestrel بيتغلّب على أي إعداد تاني (launchSettings / ASPNETCORE_URLS / --urls)،
        // عشان الخدمة تسمع على واجهة الشبكة فعلًا مش على localhost بس.
        var bindAddress = builder.Configuration["CleverSysApi:BindAddress"];
        var port = builder.Configuration.GetValue<int?>("CleverSysApi:Port") ?? DefaultPort;

        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            if (!string.IsNullOrWhiteSpace(bindAddress) && IPAddress.TryParse(bindAddress, out var ip))
            {
                kestrel.Listen(ip, port);
            }
            else
            {
                kestrel.ListenAnyIP(port);
            }
        });

        var app = builder.Build();

        // أي خطأ غير متوقع (قاعدة البيانات واقفة مثلاً) يرجع رسالة JSON واضحة
        // بدل صفحة HTML — التطبيق على الموبايل مش هيفهم غير JSON.
        app.Use(async (context, next) =>
        {
            try
            {
                await next();
            }
            catch (Exception ex)
            {
                app.Logger.LogError(ex, "api-error {Path}", context.Request.Path);
                if (!context.Response.HasStarted)
                {
                    context.Response.Clear();
                    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                    await context.Response.WriteAsJsonAsync(new ApiError(
                        "تعذر تنفيذ الطلب على جهاز المحل. اتأكد إن برنامج كليفر شغال وقاعدة البيانات متاحة.",
                        ex.Message));
                }
            }
        });

        app.MapHealthEndpoints();
        app.MapAuthEndpoints();
        app.MapDataEndpoints();
        app.MapShiftEndpoints();
        app.MapVoucherEndpoints();
        app.MapSupplierEndpoints();
        app.MapSessionEndpoints();
        app.MapSaleEndpoints();
        app.MapSaleLiveEndpoints();
        app.MapStockEndpoints();
        app.MapExpiryEndpoints();
        app.MapStocktakeEndpoints();
        app.MapPurchaseEndpoints();
        app.MapNotificationEndpoints();
        app.MapDeviceEndpoints();
        app.MapExpenseEndpoints();
        app.MapInstallmentEndpoints();
        app.MapItemEditingEndpoints();

        app.MapGet("/", () => Results.Ok(new { name = "CleverSys API", version = ApiInfo.Version }));

        return app;
    }
}
