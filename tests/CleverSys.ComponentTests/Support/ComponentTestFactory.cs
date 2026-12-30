using Bunit;
using Bunit.TestDoubles;
using CleverSys.Api.Hosting;
using CleverSys.App.Services;
using CleverSys.App.Services.BarcodeScanning;
using CleverSys.App.Services.Printing;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Accounts;
using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.CustomerLedgerModule;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Notifications;
using CleverSys.Application.Features.Periods;
using CleverSys.Application.Features.Reports;
using CleverSys.Application.Features.Shifts;
using CleverSys.Application.Features.SupplierLedgerModule;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace CleverSys.ComponentTests.Support;

public static class SenderSetup
{
    public static Mock<ISender> Returns<TRequest, TResponse>(this Mock<ISender> sender, TResponse value)
        where TRequest : class, IRequest<Result<TResponse>>
    {
        sender.Setup(m => m.Send(It.IsAny<TRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(Result<TResponse>.Success(value));
        return sender;
    }

    public static Mock<ISender> Fails<TRequest, TResponse>(this Mock<ISender> sender, string error)
        where TRequest : class, IRequest<Result<TResponse>>
    {
        sender.Setup(m => m.Send(It.IsAny<TRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(Result<TResponse>.Failure(error));
        return sender;
    }
}

public static class ComponentTestFactory
{
    /// <summary>
    /// Creates a bUnit context pre-wired with a mocked MediatR ISender and mocked ICurrentUser.
    /// </summary>
    public static (BunitContext ctx, Mock<ISender> Sender, Mock<ICurrentUser> User) Create(
        Action<Mock<ISender>>? sender = null,
        Action<Mock<ICurrentUser>>? user = null,
        IInstalledPrinterProvider? installedPrinters = null)
    {
        // رَナー الـCI بطيء في أول رسم (صفحة الإعدادات فيها ٩ أقسام)، والمهلة الافتراضية
        // في bUnit ثانية واحدة → الاختبار بيفشل timeout مش بسبب الكود.
        BunitContext.DefaultWaitTimeout = TimeSpan.FromSeconds(20);
        var ctx = new BunitContext();

        var senderMock = new Mock<ISender>(MockBehavior.Loose);
        var userMock = new Mock<ICurrentUser>(MockBehavior.Loose);

        userMock.SetupGet(x => x.IsAuthenticated).Returns(false);
        userMock.SetupGet(x => x.UserId).Returns((Guid?)null);
        userMock.SetupGet(x => x.Username).Returns((string?)null);
        userMock.SetupGet(x => x.Role).Returns((UserRole?)null);
        userMock.SetupGet(x => x.PermissionFlags).Returns(0);

        // إعداد افتراضي يمنع NRE من ISender اللين — تُستبدل لاحقًا بأي Setup مخصص في الاختبار.
        senderMock.Setup(m => m.Send(It.IsAny<GetNotificationsQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<NotificationsResult>.Success(new NotificationsResult(new List<NotificationDto>(), 0)));
        senderMock.Setup(m => m.Send(It.IsAny<GetInventoryByWarehouseQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<InventoryByWarehouseDto>.Success(TestData.Inventory()));
        senderMock.Setup(m => m.Send(It.IsAny<ListAccountsQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<List<AccountListItemDto>>.Success(new List<AccountListItemDto>()));
        senderMock.Setup(m => m.Send(It.IsAny<GetFinanceDefaultsQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<FinanceDefaultsDto>.Success(new FinanceDefaultsDto(null, null, null, null, null, null, null, null, null, null, null)));
        senderMock.Setup(m => m.Send(It.IsAny<GetNotificationSettingsQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<NotificationSettingDto>.Success(TestData.NotificationSettings()));
        senderMock.Setup(m => m.Send(It.IsAny<GetAccountingPeriodQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<AccountingPeriodDto>.Success(new AccountingPeriodDto(null)));
        senderMock.Setup(m => m.Send(It.IsAny<GetDashboardQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<DashboardDto>.Success(new DashboardDto(
                      0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, new List<TopSellerDto>())));
        // شاشة طباعة الملصق بتسأل على الصنف عشان تبني قائمة باركوداته.
        senderMock.Setup(m => m.Send(It.IsAny<GetItemQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<ItemDto>.Success(TestData.Item()));
        senderMock.Setup(m => m.Send(It.IsAny<GetOpenShiftQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<ShiftDto?>.Success(null));
        senderMock.Setup(m => m.Send(It.IsAny<GetOpenInvoicesQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<IReadOnlyList<OpenInvoiceDto>>.Success(new List<OpenInvoiceDto>()));
        senderMock.Setup(m => m.Send(It.IsAny<GetCustomerBalanceQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(Result<CustomerBalanceDto>.Success(new CustomerBalanceDto(Guid.Empty, "", 0m, 0m)));

        sender?.Invoke(senderMock);
        user?.Invoke(userMock);

        ctx.Services.AddSingleton<ISender>(senderMock.Object);
        ctx.Services.AddSingleton<ICurrentUser>(userMock.Object);
        ctx.Services.AddSingleton<INotificationEvents>(new NotificationEvents());
        ctx.Services.AddSingleton<IInventoryPdfExporter, FakeInventoryPdfExporter>();
        ctx.Services.AddSingleton<ICustomerStatementPdfExporter, FakeCustomerStatementPdfExporter>();
        ctx.Services.AddSingleton<ISupplierStatementPdfExporter, FakeSupplierStatementPdfExporter>();
        ctx.Services.AddSingleton<IPdfFileSaver, FakePdfFileSaver>();
        ctx.Services.AddSingleton<IBarcodeScannerService>(new FakeBarcodeScannerService());
        ctx.Services.AddSingleton<IReceiptPreviewService>(new FakeReceiptPreviewService());
        ctx.Services.AddSingleton<IInstalledPrinterProvider>(installedPrinters ?? new FakeInstalledPrinterProvider());
        // بوابة الترخيص: صفحات البرنامج بتحقنها، والاختبارات بتشتغل على نسخة مفتوحة للكتابة.
        ctx.Services.AddSingleton<ILicenseGate>(new FakeLicenseGate());
        // صفحة الإعدادات بتحقن خدمة الموبايل (لعرض العنوان وتشغيل السيرفر) — بنسجّل نسخة
        // مش متشغّلة، الصفحة بتقرا حالتها بس.
        ctx.Services.AddSingleton<MobileApiServer>(new MobileApiServer());
        // شاشة «خدمة الموبايل»: إعدادات مؤقتة + أوامر ويندوز وهمية (مفيش مهمة مجدولة حقيقية في الاختبار).
        var serviceSettingsPath = Path.Combine(
            Path.GetTempPath(),
            "cleversys-component-tests",
            Guid.NewGuid().ToString("N"),
            "mobile-service.json");
        ctx.Services.AddSingleton(new CleverSys.Api.Hosting.MobileServiceSettingsStore(serviceSettingsPath));
        ctx.Services.AddSingleton<CleverSys.Api.Hosting.IMobileServiceCommands>(new FakeMobileServiceCommands());
        ctx.Services.AddSingleton(sp => new CleverSys.Api.Hosting.MobileServiceController(
            sp.GetRequiredService<MobileApiServer>(),
            sp.GetRequiredService<CleverSys.Api.Hosting.IMobileServiceCommands>(),
            sp.GetRequiredService<CleverSys.Api.Hosting.MobileServiceSettingsStore>()));

        return (ctx, senderMock, userMock);
    }

    public static BunitNavigationManager Navigation(this BunitContext ctx) =>
        ctx.Services.GetRequiredService<BunitNavigationManager>();

    public static FakeBarcodeScannerService BarcodeScanner(this BunitContext ctx) =>
        (FakeBarcodeScannerService)ctx.Services.GetRequiredService<IBarcodeScannerService>();

    public static void AuthenticateAs(
        this Mock<ICurrentUser> user,
        Guid? userId = null,
        string username = "admin",
        UserRole role = UserRole.Admin,
        SystemPermission permissions = SystemPermission.None)
    {
        var id = userId ?? Guid.NewGuid();
        var flags = role == UserRole.Admin ? (long)SystemPermission.All : (long)permissions;

        user.SetupGet(x => x.IsAuthenticated).Returns(true);
        user.SetupGet(x => x.UserId).Returns(id);
        user.SetupGet(x => x.Username).Returns(username);
        user.SetupGet(x => x.Role).Returns(role);
        user.SetupGet(x => x.PermissionFlags).Returns(flags);
    }

    private sealed class FakeMobileServiceCommands : CleverSys.Api.Hosting.IMobileServiceCommands
    {
        public Task<bool> HealthRespondsAsync(int port, CancellationToken ct = default) => Task.FromResult(false);

        public bool IsPortBusy(int port) => false;

        public CleverSys.Api.Hosting.WindowsTaskState QueryTask() => CleverSys.Api.Hosting.WindowsTaskState.NotRegistered;

        public void RegisterTask(string apiExePath, string workingDirectory, int port) => throw new InvalidOperationException("مفيش مهمة مجدولة في الاختبار.");

        public void UnregisterTask() => throw new InvalidOperationException("مفيش مهمة مجدولة في الاختبار.");

        public void StartTask() => throw new InvalidOperationException("مفيش مهمة مجدولة في الاختبار.");

        public void StopTask() => throw new InvalidOperationException("مفيش مهمة مجدولة في الاختبار.");
    }

    private sealed class FakeInventoryPdfExporter : IInventoryPdfExporter
    {
        public byte[] BuildPdf(InventoryByWarehouseDto data) => [];
    }

    private sealed class FakeCustomerStatementPdfExporter : ICustomerStatementPdfExporter
    {
        public byte[] BuildPdf(CustomerLedgerDto ledger, CompanyProfileDto profile, DateTime fromDate, DateTime toDate) => [];
    }

    private sealed class FakeSupplierStatementPdfExporter : ISupplierStatementPdfExporter
    {
        public byte[] BuildPdf(SupplierLedgerDto ledger, CompanyProfileDto profile, DateTime fromDate, DateTime toDate) => [];
    }

    private sealed class FakePdfFileSaver : IPdfFileSaver
    {
        public Task<string> SaveAsync(string fileName, byte[] content) =>
            Task.FromResult($@"C:\Temp\{fileName}");

        public Task OpenAsync(string path) => Task.CompletedTask;
    }

    private sealed class FakeReceiptPreviewService : IReceiptPreviewService
    {
        public Task<Result<ReceiptPreview>> BuildAsync(
            ReceiptDocumentType documentType,
            Guid documentId,
            bool isReprint,
            CancellationToken ct = default) =>
            Task.FromResult(Result<ReceiptPreview>.Success(new ReceiptPreview(
                "SALE-100",
                "إيصال حراري 58 مم",
                false,
                "معاينة تجريبية للإيصال",
                null,
                1,
                isReprint)));
    }
}


/// <summary>بوابة ترخيص مفتوحة للاختبارات: الكتابة مسموحة دايمًا، ومفيش رسالة رفض.</summary>
internal sealed class FakeLicenseGate : ILicenseGate
{
    public bool AllowsWrite(out string? error)
    {
        error = null;
        return true;
    }
}
