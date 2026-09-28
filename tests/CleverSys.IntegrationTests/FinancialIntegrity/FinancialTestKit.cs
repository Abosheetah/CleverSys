using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Application.Features.Purchases;
using CleverSys.Application.Features.Sales;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests.FinancialIntegrity;

/// <summary>بيانات الترتيب المشتركة: عميل ومورد وصنف بمخزن وتكلفة معروفة.</summary>
internal sealed record FinancialParties(
    Guid CustomerId,
    Guid SupplierId,
    Guid ItemId,
    Guid ItemUnitId,
    Guid WarehouseId,
    decimal UnitCost,
    decimal OpeningQuantity);

/// <summary>
/// أدوات الاختبار الموحدة لفحوصات السلامة المالية: ترتيب بيانات، ترحيل عمليات،
/// وقراءة القيد المرحّل لمصدر معيّن مع مساعدات جمع المدين/الدائن لكل حساب.
/// </summary>
internal static class FinancialTestKit
{
    public static string Tag(string prefix) => $"{prefix}-{Guid.NewGuid().ToString("N")[..8]}";

    public static async Task<AccountDefaults> DefaultsAsync(IServiceScope scope)
    {
        var result = await scope.ServiceProvider.GetRequiredService<IAccountDefaultsService>().GetAsync();
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    public static async Task<Guid> AccountIdAsync(IServiceScope scope, string code)
    {
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();
        var account = await accounts.Query().AsNoTracking().SingleAsync(a => a.Code == code);
        return account.Id;
    }

    public static async Task<FinancialParties> CreatePartiesAsync(IServiceScope scope, string tag)
    {
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var suppliers = scope.ServiceProvider.GetRequiredService<IRepository<Supplier>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, $"FIN-{tag}", "عميل الاختبار المالي", "عميل الاختبار المالي");
        var supplier = Supplier.Create(SupplierType.Local, $"FIN-{tag}", "مورد الاختبار المالي", "مورد الاختبار المالي");
        customers.Add(customer);
        suppliers.Add(supplier);

        const decimal unitCost = 10m;
        var item = Item.Create(tag, $"صنف {tag}", unitCost, 100m);
        item.AddUnit(piece.Id, 1, unitCost, 100m);
        item.AddStock(warehouse.Id, openingQuantity: 1000m, dangerQuantity: 0m);
        items.Add(item);

        await unitOfWork.SaveChangesAsync();

        return new FinancialParties(
            customer.Id,
            supplier.Id,
            item.Id,
            item.Units.First().Id,
            warehouse.Id,
            unitCost,
            OpeningQuantity: 1000m);
    }

    public static async Task<SalesInvoiceDto> SellAsync(
        ISender sender,
        FinancialParties parties,
        decimal quantity,
        decimal unitPrice,
        PaymentType paymentType,
        decimal paidAmount,
        Guid? customerId)
    {
        var result = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            customerId,
            parties.WarehouseId,
            paymentType,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: paidAmount,
            InstallmentCount: null,
            DownPayment: null,
            Notes: null,
            Items: [new SalesLineRequest(parties.ItemId, parties.ItemUnitId, quantity, unitPrice, unitPrice, 0m)]));

        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    public static async Task<PurchaseInvoiceDto> PurchaseAsync(
        ISender sender,
        FinancialParties parties,
        decimal quantity,
        decimal unitCost,
        decimal paidAmount,
        PaymentType paymentType = PaymentType.Credit)
    {
        var result = await sender.Send(new CreatePurchaseInvoiceCommand(
            DateTime.Today,
            parties.SupplierId,
            parties.WarehouseId,
            paymentType,
            CreatedByUserId: null,
            PaidAmount: paidAmount,
            Notes: null,
            Items: [new PurchaseLineRequest(parties.ItemId, parties.ItemUnitId, quantity, unitCost, 0m)]));

        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    public static async Task<JournalEntry?> EntryAsync(IServiceScope scope, PostingSourceType sourceType, Guid sourceId)
    {
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        return await entries.Query()
            .AsNoTracking()
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.SourceType == sourceType && e.SourceId == sourceId);
    }

    public static async Task<JournalEntry?> EntryByNumberAsync(IServiceScope scope, string number)
    {
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        return await entries.Query()
            .AsNoTracking()
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Number == number);
    }

    public static decimal DebitOn(JournalEntry entry, Guid accountId) =>
        entry.Lines.Where(l => l.AccountId == accountId).Sum(l => l.Debit);

    public static decimal CreditOn(JournalEntry entry, Guid accountId) =>
        entry.Lines.Where(l => l.AccountId == accountId).Sum(l => l.Credit);

    public static decimal NetOn(JournalEntry entry, Guid accountId) => DebitOn(entry, accountId) - CreditOn(entry, accountId);

    public static async Task<decimal> AccountNetAsync(IServiceScope scope, Guid accountId)
    {
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        return await entries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted)
            .SelectMany(e => e.Lines)
            .Where(l => l.AccountId == accountId)
            .SumAsync(l => (decimal?)(l.Debit - l.Credit)) ?? 0m;
    }

    public static async Task<decimal> CustomerAxisNetAsync(IServiceScope scope, Guid accountId, Guid customerId)
    {
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        return await entries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted)
            .SelectMany(e => e.Lines)
            .Where(l => l.AccountId == accountId && l.CustomerId == customerId)
            .SumAsync(l => (decimal?)(l.Debit - l.Credit)) ?? 0m;
    }

    public static async Task<decimal> SupplierAxisNetAsync(IServiceScope scope, Guid accountId, Guid supplierId)
    {
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        return await entries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted)
            .SelectMany(e => e.Lines)
            .Where(l => l.AccountId == accountId && l.SupplierId == supplierId)
            .SumAsync(l => (decimal?)(l.Debit - l.Credit)) ?? 0m;
    }

    public static async Task<decimal> StockAsync(IServiceScope scope, Guid itemId, Guid warehouseId)
    {
        var stocks = scope.ServiceProvider.GetRequiredService<IRepository<ItemWarehouseStock>>();
        return await stocks.Query()
            .AsNoTracking()
            .Where(s => s.ItemId == itemId && s.WarehouseId == warehouseId)
            .Select(s => s.Quantity)
            .SingleAsync();
    }

    public static async Task<int> JournalCountAsync(IServiceScope scope)
    {
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        return await entries.Query().AsNoTracking().CountAsync();
    }
}
