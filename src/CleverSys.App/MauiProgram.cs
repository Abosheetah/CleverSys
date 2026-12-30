using System.Diagnostics;
using CleverSys.App.Services;
using CleverSys.Application.Abstractions;
using CleverSys.App.Services.BarcodeScanning;
using CleverSys.Application;
using CleverSys.Infrastructure;
using CleverSys.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.LifecycleEvents;

namespace CleverSys.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // تسجيل طبقات الحل عبر DI (نفس أسماء الأساليب في DependencyInjection لكل طبقة)
        builder.Services.AddApplication();

        var connectionString = Environment.GetEnvironmentVariable("CleverSys_Conn")
            ?? "Server=localhost\\SQLEXPRESS;Database=CleverSys;Trusted_Connection=True;TrustServerCertificate=True";
        builder.Services.AddInfrastructure(connectionString);

        // خدمة الموبايل (CleverSys.Api) بتشتغل جوّه البرنامج من شاشة الإعدادات:
        // نفس قاعدة البيانات، وملفاتها (مفتاح توقيع التوكن ومنع تكرار السندات) في مجلد
        // بيانات المستخدم لأن مجلد تثبيت البرنامج ممكن يكون للقراءة فقط.
        var apiDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CleverSys");
        try
        {
            Directory.CreateDirectory(apiDataFolder);
        }
        catch (Exception ex)
        {
            // فشل إنشاء المجلد مش سبب يمنع البرنامج من الإقلاع — الخدمة هتشتغل بملفاتها النسبية.
            Debug.WriteLine($"[CleverSys] تعذر تجهيز مجلد بيانات خدمة الموبايل: {ex.Message}");
            apiDataFolder = AppContext.BaseDirectory;
        }

        builder.Services.AddSingleton(_ => new CleverSys.Api.Hosting.MobileApiServer(
            new CleverSys.Api.Hosting.ApiHostOptions
            {
                BindAddress = "0.0.0.0",
                ConnectionString = connectionString,
                ContentRootPath = AppContext.BaseDirectory,
                SigningKeyFile = Path.Combine(apiDataFolder, "api-signing.key"),
                IdempotencyFile = Path.Combine(apiDataFolder, "api-idempotency.json"),
            }));

        // شاشة «خدمة الموبايل»: نفس الخدمة اللي فوق + التحكم في مهمة ويندوز + إعدادات المنفذ.
        builder.Services.AddSingleton<CleverSys.Api.Hosting.IMobileApiRuntime>(sp =>
            sp.GetRequiredService<CleverSys.Api.Hosting.MobileApiServer>());
        builder.Services.AddSingleton(_ => new CleverSys.Api.Hosting.MobileServiceSettingsStore(
            Path.Combine(apiDataFolder, "mobile-service.json")));
        builder.Services.AddSingleton<CleverSys.Api.Hosting.IMobileServiceCommands, CleverSys.Api.Hosting.WindowsMobileServiceCommands>();
        builder.Services.AddSingleton<CleverSys.Api.Hosting.MobileServiceController>();

        builder.Services.AddSingleton<INotificationEvents, NotificationEvents>();
        builder.Services.AddSingleton<IBarcodeScannerService, BarcodeScannerService>();
        builder.Services.AddSingleton<Services.IInventoryPdfExporter, Services.InventoryPdfExporter>();
        builder.Services.AddSingleton<Services.ICustomerStatementPdfExporter, Services.CustomerStatementPdfExporter>();
        builder.Services.AddSingleton<Services.ISupplierStatementPdfExporter, Services.SupplierStatementPdfExporter>();
        builder.Services.AddSingleton<Services.IPdfFileSaver, Services.PdfFileSaver>();
        builder.Services.AddSingleton<Services.IFolderPickerService, Services.FolderPickerService>();
        builder.Services.AddSingleton<Services.Printing.IReceiptRenderer, Services.Printing.ReceiptRenderer>();
        builder.Services.AddSingleton<Services.Printing.ILabelZplBuilder, Services.Printing.LabelZplBuilder>();
        builder.Services.AddSingleton<Services.Printing.ILabelTsplBuilder, Services.Printing.LabelTsplBuilder>();
        builder.Services.AddSingleton<Services.Printing.ILabelImageRenderer, Services.Printing.LabelImageRenderer>();
        builder.Services.AddSingleton<Services.Printing.IInstalledPrinterProvider, Services.Printing.WindowsInstalledPrinterProvider>();
        builder.Services.AddSingleton<Services.Printing.ILabelDisplayOptionsProvider, Services.Printing.ReceiptPrinterLabelDisplayOptions>();
        builder.Services.AddSingleton<Services.Printing.IBarcodeLabelPrinter, Services.Printing.BarcodeLabelPrinter>();
        builder.Services.AddSingleton<Services.Printing.IReceiptPrintWorker, Services.Printing.ReceiptPrintWorker>();
        builder.Services.AddScoped<Services.Printing.IReceiptPreviewService, Services.Printing.ReceiptPreviewService>();
        builder.Services.AddSingleton<Services.Printing.IEscPosReceiptEncoder, Services.Printing.EscPosReceiptEncoder>();
        builder.Services.AddSingleton<Services.Printing.IReceiptDriverPrinter, Services.Printing.ReceiptDriverPrinter>();
        builder.Services.AddSingleton<Services.Printing.IReceiptImageRenderer, Services.Printing.ReceiptImageRenderer>();
        builder.Services.AddSingleton<Services.Printing.IRawPrinterTransport, Services.Printing.WindowsRawPrinterTransport>();

        builder.Services.AddMauiBlazorWebView();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        // أيقونة النافذة وشريط المهام: نفس ملف أيقونة الـexe بالظبط (Resources\AppIcon\cleversys.ico)
        // عشان ميبقاش فيه أكتر من أيقونة واحدة في التطبيق. الملف بيتنسخ مع البناء عن طريق الـcsproj.
        builder.ConfigureLifecycleEvents(events =>
        {
            events.AddWindows(windows => windows.OnWindowCreated(window =>
            {
                var iconPath = Path.Combine(
                    AppContext.BaseDirectory, "Resources", "AppIcon", "cleversys.ico");
                if (!File.Exists(iconPath))
                {
                    return;
                }

                var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
                var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(handle);
                Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId).SetIcon(iconPath);
            }));
        });

        var app = builder.Build();

        // تطبيق الهجرات وبيانات الأساس دون تعطيل نافذة الإقلاع — على خيط خلفية
        // (فحص متزامن قبل فتح النافذة يعرّض التطبيق لتجمّد/جمود sync-over-async).
        // بعد التهيئة نقيّم الترخيص مرة، ثم نعيد التقييم دورياً (انظر RefreshLicensePeriodicallyAsync).
        _ = Task.Run(async () =>
        {
            await InitializeDatabaseAsync(app);
            await RefreshLicenseAsync(app);
        });

        _ = Task.Run(() => RefreshLicensePeriodicallyAsync(app));

        return app;
    }

    private static async Task InitializeDatabaseAsync(MauiApp app)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            await scope.ServiceProvider
                .GetRequiredService<IDatabaseInitializer>()
                .InitializeAsync()
                .ConfigureAwait(false);

            // بعد ما القاعدة تبقى جاهزة: نشغّل فحص النسخة الاحتياطية اليومية.
            app.Services.GetRequiredService<CleverSys.Infrastructure.Services.DailyBackupScheduler>().Start();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CleverSys] شاشة تهيئة قاعدة البيانات: {ex.Message}");

            // نسجّل السبب في نفس ملف اللوج اللي الواجهة بتستخدمه،
            // عشان يفضل موجود بعد ما البرنامج يتقفل.
            Services.Diagnostics.AppLog.Write("db-init", ex);

            // ونعرض للمستخدم سبب الفشل مرة واحدة بدل الشاشة العامة.
            await ShowDatabaseInitErrorAsync(ex).ConfigureAwait(false);
        }
    }

    /// <summary>الفاصل بين كل تقييم للترخيص — يحدّث آخر وقت شوهد فيه البرنامج ويوقف الكتابة عند انتهاء التجربة.</summary>
    private static readonly TimeSpan LicenseRefreshInterval = TimeSpan.FromMinutes(15);

    private static async Task RefreshLicenseAsync(MauiApp app)
    {
        try
        {
            await app.Services.GetRequiredService<ILicenseStateRefresher>().RefreshAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // خطأ في تقييم الترخيص لا يُسقط البرنامج — آخر حالة معروفة تبقى سارية.
            Debug.WriteLine($"[CleverSys] تعذر تحديث حالة الترخيص: {ex.Message}");
        }
    }

    private static async Task RefreshLicensePeriodicallyAsync(MauiApp app)
    {
        while (true)
        {
            await Task.Delay(LicenseRefreshInterval).ConfigureAwait(false);
            await RefreshLicenseAsync(app).ConfigureAwait(false);
        }
    }

    private static bool _dbInitErrorShown;

    private static async Task ShowDatabaseInitErrorAsync(Exception ex)
    {
        if (_dbInitErrorShown)
        {
            return;
        }

        _dbInitErrorShown = true;

        try
        {
            // التهيئة بتجري على خيط خلفية وقت الإقلاع، فممكن النافذة
            // تكون لسه ما اتفتحتش — بنستناها شوية قبل ما نستسلم.
            var page = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page;
            for (var attempt = 0; attempt < 20 && page is null; attempt++)
            {
                await Task.Delay(500).ConfigureAwait(false);
                page = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Page;
            }

            if (page is null)
            {
                return;
            }

            var logPath = Path.Combine(Path.GetTempPath(), "cleverapp.err.log");
            var message = $"التطبيق مش قادر يجهّز قاعدة البيانات.\n\n{ex.Message}\n\nالتفاصيل في: {logPath}";

            await MainThread.InvokeOnMainThreadAsync(() =>
                page.DisplayAlert("تعذر تهيئة قاعدة البيانات", message, "حسناً")).ConfigureAwait(false);
        }
        catch (Exception alertEx)
        {
            // فشل عرض الرسالة مش المفروض يعطّل الإقلاع، واللوج موجود في كل الأحوال.
            Debug.WriteLine($"[CleverSys] تعذر عرض رسالة خطأ التهيئة: {alertEx.Message}");
        }
    }
}


