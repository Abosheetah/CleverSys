using CleverSys.Application.Abstractions;
using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    private readonly IPublisher? _publisher;
    private readonly ICurrentUser? _currentUser;

    public AppDbContext(DbContextOptions<AppDbContext> options, IPublisher? publisher = null, ICurrentUser? currentUser = null)
        : base(options)
    {
        _publisher = publisher;
        _currentUser = currentUser;
    }

    public DbSet<Item> Items => Set<Item>();
    public DbSet<ItemBarcode> ItemBarcodes => Set<ItemBarcode>();
    public DbSet<ItemUnit> ItemUnits => Set<ItemUnit>();
    public DbSet<ItemWarehouseStock> ItemWarehouseStocks => Set<ItemWarehouseStock>();
    public DbSet<InventoryCostLayer> InventoryCostLayers => Set<InventoryCostLayer>();
    public DbSet<InventoryCostConsumption> InventoryCostConsumptions => Set<InventoryCostConsumption>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<UnitOfMeasure> UnitOfMeasures => Set<UnitOfMeasure>();

    public DbSet<Party> Parties => Set<Party>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<Currency> Currencies => Set<Currency>();

    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<SalesInvoiceItem> SalesInvoiceItems => Set<SalesInvoiceItem>();
    public DbSet<SalesReturn> SalesReturns => Set<SalesReturn>();
    public DbSet<SalesReturnItem> SalesReturnItems => Set<SalesReturnItem>();
    public DbSet<SalesDebitNote> SalesDebitNotes => Set<SalesDebitNote>();
    public DbSet<SalesDebitNoteItem> SalesDebitNoteItems => Set<SalesDebitNoteItem>();
    public DbSet<SalesCreditNote> SalesCreditNotes => Set<SalesCreditNote>();
    public DbSet<SalesCreditNoteItem> SalesCreditNoteItems => Set<SalesCreditNoteItem>();
    public DbSet<InstallmentPlan> InstallmentPlans => Set<InstallmentPlan>();
    public DbSet<Installment> Installments => Set<Installment>();
    public DbSet<CustomerPayment> CustomerPayments => Set<CustomerPayment>();
    public DbSet<CustomerPaymentAllocation> CustomerPaymentAllocations => Set<CustomerPaymentAllocation>();
    public DbSet<CustomerLedger> CustomerLedgers => Set<CustomerLedger>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();
    public DbSet<PurchaseReturn> PurchaseReturns => Set<PurchaseReturn>();
    public DbSet<PurchaseReturnItem> PurchaseReturnItems => Set<PurchaseReturnItem>();
    public DbSet<InventoryAdjustment> InventoryAdjustments => Set<InventoryAdjustment>();
    public DbSet<InventoryAdjustmentItem> InventoryAdjustmentItems => Set<InventoryAdjustmentItem>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<StockTransferLine> StockTransferLines => Set<StockTransferLine>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationSetting> NotificationSettings => Set<NotificationSetting>();
    public DbSet<DigitalScaleSetting> DigitalScaleSettings => Set<DigitalScaleSetting>();

    public DbSet<ExpenseType> ExpenseTypes => Set<ExpenseType>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<CashierShift> CashierShifts => Set<CashierShift>();

    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();
    public DbSet<FinanceDefault> FinanceDefaults => Set<FinanceDefault>();
    public DbSet<AccountingPeriodSetting> AccountingPeriodSettings => Set<AccountingPeriodSetting>();
    public DbSet<BackupSetting> BackupSettings => Set<BackupSetting>();

    public DbSet<User> Users => Set<User>();

    /// <summary>جلسات أجهزة الموبايل — كل توكن مربوط بجلسة قابلة للإلغاء.</summary>
    public DbSet<MobileSession> MobileSessions => Set<MobileSession>();

    public DbSet<CompanyProfile> CompanyProfiles => Set<CompanyProfile>();
    public DbSet<License> Licenses => Set<License>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<ReceiptTemplate> ReceiptTemplates => Set<ReceiptTemplate>();
    public DbSet<PrintJob> PrintJobs => Set<PrintJob>();
    public DbSet<PrinterConfiguration> PrinterConfigurations => Set<PrinterConfiguration>();
    public DbSet<LabelTemplate> LabelTemplates => Set<LabelTemplate>();

    public DbSet<StocktakeSession> StocktakeSessions => Set<StocktakeSession>();
    public DbSet<StocktakeLine> StocktakeLines => Set<StocktakeLine>();

    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        ApplyGlobalTypeDefaults(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditing();
        var domainEvents = CollectDomainEvents();
        var result = await base.SaveChangesAsync(cancellationToken);
        if (domainEvents.Count > 0 && _publisher is not null)
        {
            foreach (var domainEvent in domainEvents)
            {
                await _publisher.Publish(new DomainEventNotification(domainEvent), cancellationToken);
            }
        }
        return result;
    }

    public override int SaveChanges()
    {
        ApplyAuditing();
        var domainEvents = CollectDomainEvents();
        var result = base.SaveChanges();
        if (domainEvents.Count > 0 && _publisher is not null)
        {
            foreach (var domainEvent in domainEvents)
            {
                _publisher.Publish(new DomainEventNotification(domainEvent)).GetAwaiter().GetResult();
            }
        }
        return result;
    }

    private void ApplyAuditing()
    {
        var now = DateTime.UtcNow;
        var userName = _currentUser?.Username;
        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(e => e.CreatedAt).CurrentValue = now;
                    entry.Property(e => e.CreatedBy).CurrentValue = userName;
                    break;
                case EntityState.Modified:
                    entry.Property(e => e.ModifiedAt).CurrentValue = now;
                    entry.Property(e => e.ModifiedBy).CurrentValue = userName;
                    break;
            }
        }
    }

    private List<IDomainEvent> CollectDomainEvents()
    {
        var tracked = ChangeTracker.Entries<Entity>().Select(e => e.Entity).ToList();
        var events = tracked.SelectMany(e => e.DomainEvents).ToList();
        foreach (var entity in tracked) { entity.ClearDomainEvents(); }
        return events;
    }

    private static void ApplyGlobalTypeDefaults(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(decimal) || property.ClrType == typeof(decimal?))
                {
                    property.SetPrecision(19);
                    property.SetScale(4);
                }
            }
        }
    }
}

