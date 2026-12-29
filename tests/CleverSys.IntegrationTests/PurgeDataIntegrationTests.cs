using CleverSys.Application;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Purchases;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// كامنسفير: قاعدة بيانات مخصصة لاختبار المسح الكامل (قاعدة منفصلة حتى لا تُمس
/// قاعدة الاختبارات المشتركة "db" التي تملأها باقي الحزم ببياناتها).
/// </summary>
public sealed class PurgeDbFixture : IAsyncLifetime
{
    // بادئة إجبارية: أي اسم قاعدة مش بيبدأ بالبادئة دي بيترفض قبل أي اتصال،
    // عشان الاختبارات دي بتمسح كل بيانات القاعدة اللي بتشتغل عليها.
    private const string PurgeDbPrefix = "CleverSys_PurgeTests";

    private const string DefaultServer = @"localhost\SQLEXPRESS";

    // رمز المسح لم يبق ثابتاً في الشيفرة: الاختبار يضبطه في البيئة قبل التنفيذ.
    public const string PurgePin = "purge-test-pin-only";

    // اسم القاعدة بيتولّد جوه الاختبار لكل تشغيل (مش ثابت ومش من البيئة)،
    // والفحص مقفول: ممنوع نلمس أي قاعدة موجودة قبل كده.
    private string? _server;
    private string? _dbName;
    private bool _created;

    private string MasterConn =>
        $"Server={_server};Database=master;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=15";

    public ServiceProvider Services { get; private set; } = null!;
    public string ConnectionString { get; private set; } = null!;
    public Guid AdminUserId { get; private set; }

    public async Task InitializeAsync()
    {
        Environment.SetEnvironmentVariable(IPurgeDataService.PurgePinEnvironmentVariable, PurgePin);

        _server = ResolveServer();
        _dbName = ResolveDbName();

        using (var master = new SqlConnection(MasterConn))
        {
            await master.OpenAsync();
            using var exists = new SqlCommand(
                $"SELECT CASE WHEN DB_ID('{_dbName}') IS NULL THEN 0 ELSE 1 END;",
                master);
            var present = Convert.ToInt32(await exists.ExecuteScalarAsync() ?? 0);
            if (present != 0)
            {
                throw new InvalidOperationException(
                    $"قاعدة بالاسم {_dbName} موجودة بالفعل — الاختبار بيعمل قاعدة جديدة بس ومش بيمسح قاعدة موجودة. شغّل تاني وهيتولّد اسم جديد.");
            }
        }

        ConnectionString =
            $"Server={_server};Database={_dbName};Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=30";

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(ConnectionString);
        Services = services.BuildServiceProvider();

        using var scope = Services.CreateScope();
        var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
        await initializer.InitializeAsync();

        // من هنا بس مسموح نمسح: القاعدة دي اللي التشغيل الحالي عملها.
        _created = true;

        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var admin = await context.Users.FirstAsync(u => u.Username == "admin");
        AdminUserId = admin.Id;
    }

    public async Task DisposeAsync()
    {
        if (Services is not null)
        {
            await Services.DisposeAsync();
        }

        // بنمسح القاعدة اللي احنا عملناها بس؛ لو الفحص فشل أو القاعدة كانت موجودة أصلاً، مفيش أي لمس.
        if (!_created || _server is null || _dbName is null)
        {
            return;
        }

        using var master = new SqlConnection(MasterConn);
        await master.OpenAsync();
        using var cmd = new SqlCommand(
            $@"
IF DB_ID('{_dbName}') IS NOT NULL
BEGIN
    ALTER DATABASE [{_dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [{_dbName}];
END;",
            master);
        await cmd.ExecuteNonQueryAsync();
    }

    // سيرفر الاختبار: افتراضياً SQL Express المحلي، وبيتغيّر في CI عن طريق
    // CLEVERSYS_TEST_SQL_SERVER (مثلاً (localdb)\MSSQLLocalDB).
    // فحص مقفول: أي سيرفر مش محلي بيترفض، لأن الاختبارات دي بتعمل قاعدة وتمسحها.
    private static string ResolveServer()
    {
        var configured = Environment.GetEnvironmentVariable("CLEVERSYS_TEST_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            return DefaultServer;
        }

        var normalized = configured.Trim();
        var isLocal =
            normalized.Contains("(localdb)", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith(@".\", StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith("(local)", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals(".", StringComparison.OrdinalIgnoreCase);

        if (isLocal)
        {
            return normalized;
        }

        throw new InvalidOperationException(
            "اختبارات المسح بتعمل قاعدة وتمسحها، فمسموح بس LocalDB أو سيرفر محلي على نفس الجهاز. " +
            "أي سيرفر بعيد مرفوض، ومفيش أي إعداد بيفتح الباب لده.");
    }

    // اسم قاعدة خاص بالمسح: فريد لكل تشغيل بمعرّف عشوائي، ومش بيتشارك مع قاعدة باقي الحزم أبدًا.
    // وأي اسم مش مطابق لقواعد التسمية بيوقف التشغيل قبل أي اتصال.
    private static string ResolveDbName()
    {
        // الاسم بيتولّد جوه الاختبار نفسه، ومفيش أي متغير بيئة بيوجّهه لقاعدة موجودة.
        var name = $"{PurgeDbPrefix}_{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}";

        if (!name.StartsWith(PurgeDbPrefix + "_", StringComparison.Ordinal) || name.Length <= PurgeDbPrefix.Length + 1)
        {
            throw new InvalidOperationException(
                $"اسم قاعدة المسح لازم يبدأ بـ {PurgeDbPrefix}_ ويتضمن جزء فريد — الاختبارات بتنشئ القاعدة وتمسحها بالكامل.");
        }

        foreach (var ch in name)
        {
            if (!char.IsLetterOrDigit(ch) && ch != '_')
            {
                throw new InvalidOperationException("اسم قاعدة المسح لازم يكون حروف وأرقام وشرطة سفلية بس.");
            }
        }

        return name;
    }

    public IServiceScope CreateScope()
    {
        var scope = Services.CreateScope();
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(AdminUserId, "admin", UserRole.Admin, long.MaxValue);
        return scope;
    }

    /// <summary>يفتح وردية للأدمن إن لم تكن مفتوحة (لأن الفاتورة تتطلب وردية مفتوحة).</summary>
    public async Task EnsureShiftOpenAsync(IServiceScope scope)
    {
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var open = await sender.Send(new GetOpenShiftQuery(AdminUserId));
        if (open.IsSuccess && open.Value is null)
        {
            var opened = await sender.Send(new OpenShiftCommand(AdminUserId, OpeningBalance: 0m));
            Assert.True(opened.IsSuccess, opened.Error);
        }
    }
}

[CollectionDefinition("purge-db")]
public sealed class PurgeDbCollection : ICollectionFixture<PurgeDbFixture>;

/// <summary>
/// اختبارات المسح الكامل (Clean-Slate Purge):
/// PIN صحيح فقط ينفذ، كل بيانات المؤسسة تُمحى، بنية النظام تُحفظ،
/// وسلاسل الترقيم تعود من الصفر. يعمل PIN خاطئ = رفض بلا أي أثر.
/// </summary>
[Collection("purge-db")]
public sealed class PurgeDataIntegrationTests(PurgeDbFixture fixture)
{
    [Fact]
    public async Task Purge_WithWrongPin_IsRejectedAndLeavesDataIntact()
    {
        using var scope = fixture.CreateScope();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var purge = scope.ServiceProvider.GetRequiredService<IPurgeDataService>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var customer = Customer.Create(CustomerType.Retail, "P-WRONG", "عميل الحماية", "عميل الحماية");
        customers.Add(customer);
        await unitOfWork.SaveChangesAsync();
        var customerId = customer.Id;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => purge.PurgeOrganizationDataAsync("999990", CancellationToken.None));

        Assert.Single(await customers.Query().Where(c => c.Id == customerId).ToListAsync());
    }

    [Fact]
    public async Task Purge_WithValidPin_ClearsOrgAndPreservesSystem()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var suppliers = scope.ServiceProvider.GetRequiredService<IRepository<Supplier>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var sales = scope.ServiceProvider.GetRequiredService<IRepository<SalesInvoice>>();
        var journals = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<User>>();
        var currencies = scope.ServiceProvider.GetRequiredService<IRepository<Currency>>();
        var companies = scope.ServiceProvider.GetRequiredService<IRepository<CompanyProfile>>();
        var templates = scope.ServiceProvider.GetRequiredService<IRepository<ReceiptTemplate>>();
        var purge = scope.ServiceProvider.GetRequiredService<IPurgeDataService>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await fixture.EnsureShiftOpenAsync(scope);
        var openAfter = await sender.Send(new GetOpenShiftQuery(fixture.AdminUserId));
        Assert.True(openAfter.IsSuccess, openAfter.Error);
        Assert.NotNull(openAfter.Value);
        var (warehouse, unit, item, customer) = await SeedShopAsync(scope, "P-FULL");
        var sale = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            customer.Id,
            warehouse.Id,
            PaymentType.Credit,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 0m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: "بيع قبل المسح",
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, 1m, 100m, 100m, 0m)]));

        Assert.True(sale.IsSuccess, sale.Error);
        Assert.True(await journals.Query().AnyAsync(), "يجب أن يكون هناك قيد قبل المسح.");
        Assert.True(await sales.Query().AnyAsync());

        var report = await purge.PurgeOrganizationDataAsync(PurgeDbFixture.PurgePin);

        Assert.True(report.DeletedRows > 0, "يجب أن يحذف المسح صفوفاً حقيقية.");
        Assert.Equal(0, await customers.Query().CountAsync());
        Assert.Equal(0, await suppliers.Query().CountAsync());
        Assert.Equal(0, await items.Query().CountAsync());
        Assert.Equal(0, await warehouses.Query().CountAsync());
        Assert.Equal(0, await sales.Query().CountAsync());
        Assert.Equal(0, await journals.Query().CountAsync());

        Assert.True(await users.Query().AnyAsync(), "المستخدمون/الأدوار يجب ألا يُمسّوا.");
        Assert.True(await currencies.Query().AnyAsync(), "العملات يجب أن تبقى.");
        Assert.True(await companies.Query().AnyAsync(), "ملف الشركة يجب أن يبقى.");
        Assert.True(await templates.Query().AnyAsync(), "قوالب الطباعة يجب أن تبقى.");

        var verification = await purge.VerifyCleanSlateAsync();
        Assert.True(verification.IsClean, $"بيانات متبقية في جداول المؤسسة: {string.Join(", ", verification.NotEmptyOrgTables)}");
        Assert.True(verification.PreservedTablesIntact > 0);
    }

    [Fact]
    public async Task Purge_ResetsNumberingSeries_AndIsIdempotent()
    {
        using var scope = fixture.CreateScope();
        var purge = scope.ServiceProvider.GetRequiredService<IPurgeDataService>();
        var generator = scope.ServiceProvider.GetRequiredService<INumberGenerator>();

        await SeedShopAsync(scope, "P-SERIES");
        await purge.PurgeOrganizationDataAsync(PurgeDbFixture.PurgePin);

        Assert.Equal("S-00001", await generator.NextAsync(NumberSeries.SalesInvoice));
        Assert.Equal("P-00001", await generator.NextAsync(NumberSeries.PurchaseInvoice));
        Assert.Equal("JE-00001", await generator.NextAsync(NumberSeries.JournalEntry));

        var rerun = await purge.PurgeOrganizationDataAsync(PurgeDbFixture.PurgePin);
        Assert.Equal(0, rerun.DeletedRows);

        var verification = await purge.VerifyCleanSlateAsync();
        var counts = string.Join(", ", verification.PreservedCounts.Select(kv => $"{kv.Key}:{kv.Value}"));
        Assert.True(
            verification.IsClean,
            $"NotEmptyOrg=[{string.Join(", ", verification.NotEmptyOrgTables)}] PreservedIntact={verification.PreservedTablesIntact} counts=[{counts}]");
    }

    /// <summary>
    /// نفس سيناريو العميل اللي كسر المسح فعلاً: صنف + فاتورة شراء (بتعمل طبقة تكلفة FIFO)
    /// + بيع بيسحب من الطبقة (بيعمل استهلاك). الجدولان كانوا برّه قايمة المسح، فحذف
    /// الأصناف كان بيعمل CASCADE على الطبقات ويصطدم بالاستهلاك المربوط بـ RESTRICT:
    /// FK_InventoryCostConsumptions_InventoryCostLayers_LayerId.
    /// </summary>
    [Fact]
    public async Task Purge_WithFifoCostLayersAndConsumptions_ClearsThemWithoutFkViolation()
    {
        using var scope = fixture.CreateScope();
        var services = scope.ServiceProvider;
        var sender = services.GetRequiredService<ISender>();
        var suppliers = services.GetRequiredService<IRepository<Supplier>>();
        var customers = services.GetRequiredService<IRepository<Customer>>();
        var warehouses = services.GetRequiredService<IRepository<Warehouse>>();
        var units = services.GetRequiredService<IRepository<UnitOfMeasure>>();
        var items = services.GetRequiredService<IRepository<Item>>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var context = services.GetRequiredService<AppDbContext>();
        var purge = services.GetRequiredService<IPurgeDataService>();

        await fixture.EnsureShiftOpenAsync(scope);

        // المسح بيمسح الحسابات الافتراضية وشجرة الحسابات (FinanceDefaults/Accounts)،
        // والتطبيق بيرجّعها عند الإقلاع. الاختبارات دي بتشتغل على نفس القاعدة وبيمسح
        // بعضها ورا بعض، فبنعيد التهيئة هنا بدل ما نعتمد على ترتيب التنفيذ.
        await services.GetRequiredService<IDatabaseInitializer>().InitializeAsync();

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var warehouse = Warehouse.Create($"FIFO-WH-{suffix}", $"مخزن تكلفة {suffix}");
        var unit = UnitOfMeasure.Create($"قطعة-{suffix}");
        var supplier = Supplier.Create(SupplierType.Local, $"FIFO-SUP-{suffix}", "مورد طبقات التكلفة", "مورد طبقات");
        var customer = Customer.Create(CustomerType.Retail, $"FIFO-CUS-{suffix}", "عميل طبقات التكلفة", "عميل طبقات");
        var item = Item.Create($"FIFO-ITM-{suffix}", "صنف طبقات التكلفة", 10m, 30m);
        item.AddUnit(unit.Id, 1m, 10m, 30m);
        item.AddStock(warehouse.Id, openingQuantity: 0m, dangerQuantity: 0m);

        warehouses.Add(warehouse);
        units.Add(unit);
        suppliers.Add(supplier);
        customers.Add(customer);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        // فاتورة شراء: بتعمل طبقة تكلفة (InventoryCostLayers)
        var purchase = await sender.Send(new CreatePurchaseInvoiceCommand(
            DateTime.Today,
            supplier.Id,
            warehouse.Id,
            PaymentType.Cash,
            CreatedByUserId: null,
            PaidAmount: 500m,
            Notes: "شراء قبل المسح",
            // الوسيط الخامس خصم مش إجمالي: 50 × 10 = 500 والمدفوع 500، فالخصم لازم يكون صفر.
            Items: [new PurchaseLineRequest(item.Id, item.Units.First().Id, 50m, 10m, 0m)]));

        Assert.True(purchase.IsSuccess, purchase.Error);

        // بيع بيسحب من الطبقة: بيعمل استهلاك (InventoryCostConsumptions)
        var sale = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            customer.Id,
            warehouse.Id,
            PaymentType.Cash,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 60m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: "بيع قبل المسح",
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, 2m, 30m, 60m, 0m)]));

        Assert.True(sale.IsSuccess, sale.Error);

        Assert.True(
            await context.InventoryCostLayers.AnyAsync(l => l.ItemId == item.Id),
            "لازم تكون فيه طبقة تكلفة قبل المسح.");
        Assert.True(
            await context.InventoryCostConsumptions.AnyAsync(c => c.ItemId == item.Id),
            "لازم يكون فيه استهلاك طبقة قبل المسح.");

        // قبل الإصلاح كان هنا بيرمي FK violation على InventoryCostConsumptions.LayerId
        var report = await purge.PurgeOrganizationDataAsync(PurgeDbFixture.PurgePin);

        Assert.True(report.DeletedRows > 0, "يجب أن يحذف المسح صفوفاً حقيقية.");
        Assert.Equal(0, await context.InventoryCostLayers.CountAsync());
        Assert.Equal(0, await context.InventoryCostConsumptions.CountAsync());
        Assert.Equal(0, await context.Items.CountAsync());

        var verification = await purge.VerifyCleanSlateAsync();
        Assert.True(
            verification.IsClean,
            $"NotEmptyOrg=[{string.Join(", ", verification.NotEmptyOrgTables)}]");
    }

    private static async Task<(Warehouse Warehouse, UnitOfMeasure Unit, Item Item, Customer Customer)> SeedShopAsync(
        IServiceScope scope,
        string prefix)
    {
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var warehouse = Warehouse.Create($"{prefix}-WH", $"مخزن {prefix}");
        warehouses.Add(warehouse);

        var unit = UnitOfMeasure.Create($"قطعة-{prefix}");
        units.Add(unit);

        var customer = Customer.Create(CustomerType.Retail, $"{prefix}-CUS", $"عميل {prefix}", $"عميل {prefix}");
        customers.Add(customer);

        var item = Item.Create($"{prefix}-ITM", $"صنف {prefix}", 10m, 100m);
        item.AddUnit(unit.Id, 1, 10m, 100m);
        item.AddStock(warehouse.Id, openingQuantity: 50m, dangerQuantity: 0m);
        items.Add(item);

        await unitOfWork.SaveChangesAsync();
        return (warehouse, unit, item, customer);
    }
}
