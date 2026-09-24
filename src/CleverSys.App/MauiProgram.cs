using System.Diagnostics;
using CleverSys.App.Services;
using CleverSys.App.Services.BarcodeScanning;
using CleverSys.Application;
using CleverSys.Infrastructure;
using CleverSys.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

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

        builder.Services.AddSingleton<INotificationEvents, NotificationEvents>();
        builder.Services.AddSingleton<IBarcodeScannerService, BarcodeScannerService>();
        builder.Services.AddSingleton<Services.IInventoryPdfExporter, Services.InventoryPdfExporter>();
        builder.Services.AddSingleton<Services.ICustomerStatementPdfExporter, Services.CustomerStatementPdfExporter>();
        builder.Services.AddSingleton<Services.ISupplierStatementPdfExporter, Services.SupplierStatementPdfExporter>();
        builder.Services.AddSingleton<Services.IPdfFileSaver, Services.PdfFileSaver>();
        builder.Services.AddSingleton<Services.Printing.IReceiptRenderer, Services.Printing.ReceiptRenderer>();
        builder.Services.AddSingleton<Services.Printing.ILabelZplBuilder, Services.Printing.LabelZplBuilder>();
        builder.Services.AddSingleton<Services.Printing.IReceiptPrintWorker, Services.Printing.ReceiptPrintWorker>();
        builder.Services.AddSingleton<IAdminCredentialStore, SecureAdminCredentialStore>();
        builder.Services.AddScoped<Services.Printing.IReceiptPreviewService, Services.Printing.ReceiptPreviewService>();

        builder.Services.AddMauiBlazorWebView();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

        // تطبيق الهجرات وبيانات الأساس دون تعطيل نافذة الإقلاع — على خيط خلفية
        // (فحص متزامن قبل فتح النافذة يعرّض التطبيق لتجمّد/جمود sync-over-async).
        _ = Task.Run(async () => await InitializeDatabaseAsync(app));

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
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CleverSys] شاشة تهيئة قاعدة البيانات: {ex.Message}");
        }
    }
}
