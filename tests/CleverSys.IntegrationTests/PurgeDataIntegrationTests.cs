using CleverSys.Application;
using CleverSys.Application.Abstractions;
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
    private const string MasterConn =
        "Server=localhost\\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=15";

    private const string DbName = "CleverSys_PurgeTests";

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

        using var scope = Services.CreateScope();
        var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
        await initializer.InitializeAsync();

        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var admin = await context.Users.FirstAsync(u => u.Username == "admin");
        AdminUserId = admin.Id;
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

        var report = await purge.PurgeOrganizationDataAsync(IPurgeDataService.DefaultPurgePin);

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
        await purge.PurgeOrganizationDataAsync(IPurgeDataService.DefaultPurgePin);

        Assert.Equal("S-00001", await generator.NextAsync(NumberSeries.SalesInvoice));
        Assert.Equal("P-00001", await generator.NextAsync(NumberSeries.PurchaseInvoice));
        Assert.Equal("JE-00001", await generator.NextAsync(NumberSeries.JournalEntry));

        var rerun = await purge.PurgeOrganizationDataAsync(IPurgeDataService.DefaultPurgePin);
        Assert.Equal(0, rerun.DeletedRows);

        var verification = await purge.VerifyCleanSlateAsync();
        var counts = string.Join(", ", verification.PreservedCounts.Select(kv => $"{kv.Key}:{kv.Value}"));
        Assert.True(
            verification.IsClean,
            $"NotEmptyOrg=[{string.Join(", ", verification.NotEmptyOrgTables)}] PreservedIntact={verification.PreservedTablesIntact} counts=[{counts}]");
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