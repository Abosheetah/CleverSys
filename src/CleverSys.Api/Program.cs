using System.Net;
using System.Text.Encodings.Web;
using CleverSys.Api.Contracts;
using CleverSys.Api.Endpoints;
using CleverSys.Api.Security;
using CleverSys.Application;
using CleverSys.Infrastructure;
using CleverSys.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// نفس اسم متغير البيئة اللي بيستخدمه برنامج سطح المكتب (CleverSys_Conn)
// عشان السيرفر يقرأ من نفس قاعدة البيانات بدون إعداد إضافي.
var connectionString = Environment.GetEnvironmentVariable("CleverSys_Conn");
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

// عشان العربي يطلع مقروء في استجابات الـ JSON (بدون \uXXXX)
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
});

// الربط الصريح بـ Kestrel بيتغلّب على أي إعداد تاني (launchSettings / ASPNETCORE_URLS / --urls)،
// عشان الخدمة تسمع على واجهة الشبكة فعلًا مش على localhost بس.
var bindAddress = builder.Configuration["CleverSysApi:BindAddress"];
var port = builder.Configuration.GetValue<int?>("CleverSysApi:Port") ?? 5080;

builder.WebHost.ConfigureKestrel(options =>
{
    if (!string.IsNullOrWhiteSpace(bindAddress) && IPAddress.TryParse(bindAddress, out var ip))
    {
        options.Listen(ip, port);
    }
    else
    {
        options.ListenAnyIP(port);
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
app.MapSaleEndpoints();

app.MapGet("/", () => Results.Ok(new { name = "CleverSys API", version = ApiInfo.Version }));

app.Run();

