using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Accounts;
using CleverSys.Application.Features.BaseData;
using CleverSys.Application.Features.Installments;
using CleverSys.Application.Features.Purchases;
using CleverSys.Application.Features.Reports;
using CleverSys.Application.Features.Lookups;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class NewFeaturesTests(TestFixture fixture)
{
    [Fact]
    public async Task DashboardQuery_Executes()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new GetDashboardQuery());

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotNull(result.Value);
        Assert.True(result.Value!.SalesCountToday >= 0);
        Assert.NotNull(result.Value.TopSellers);
    }

    [Fact]
    public async Task TrialBalance_EmptyDb_Balanced()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new GetTrialBalanceQuery());

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(result.Value!.DebitTotal, result.Value.CreditTotal);
    }

    [Fact]
    public async Task ListAccounts_ReturnsSeededChart()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new ListAccountsQuery());

        Assert.True(result.IsSuccess, result.Error);
        Assert.NotEmpty(result.Value!);
        Assert.Contains(result.Value!, a => a.Code == "1001");
        Assert.Contains(result.Value!, a => a.Code == "4001");
    }

    [Fact]
    public async Task JournalEntry_BalancedEntry_CreatesAndPosts()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();

        var cash = await accounts.Query().FirstAsync(a => a.Code == "1001");
        var opex = await accounts.Query().FirstAsync(a => a.Code == "5001");

        var before = await sender.Send(new GetTrialBalanceQuery());
        Assert.True(before.IsSuccess, before.Error);

        var result = await sender.Send(new CreateJournalEntryCommand(
            DateTime.Today,
            "قيد اختبار متزن",
            null,
        [
            new JournalEntryLineRequest(cash.Id, 500m, 0m, "نقدية"),
            new JournalEntryLineRequest(opex.Id, 0m, 500m, "مصروف"),
        ]));

        Assert.True(result.IsSuccess, result.Error);
        Assert.True(result.Value!.DebitTotal == result.Value.CreditTotal);
        Assert.StartsWith("JE-", result.Value.Number);

        var list = await sender.Send(new ListJournalEntriesQuery());
        Assert.True(list.IsSuccess, list.Error);
        Assert.Contains(list.Value!.Items, e => e.Id == result.Value.Id);

        var trial = await sender.Send(new GetTrialBalanceQuery());
        Assert.True(trial.IsSuccess, trial.Error);
        Assert.Equal(before.Value!.DebitTotal + 500m, trial.Value!.DebitTotal);
        Assert.Equal(before.Value!.CreditTotal + 500m, trial.Value.CreditTotal);
        var cashBefore = before.Value.Lines.FirstOrDefault(l => l.AccountCode == "1001");
        var cashAfter = trial.Value.Lines.First(l => l.AccountCode == "1001");
        Assert.Equal((cashBefore?.Debit ?? 0m) + 500m, cashAfter.Debit);
    }

    [Fact]
    public async Task JournalEntry_Unbalanced_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();

        var cash = await accounts.Query().FirstAsync(a => a.Code == "1001");
        var opex = await accounts.Query().FirstAsync(a => a.Code == "5001");

        var result = await sender.Send(new CreateJournalEntryCommand(
            DateTime.Today,
            "قيد غير متزن",
            null,
        [
            new JournalEntryLineRequest(cash.Id, 300m, 0m, "نقدية"),
            new JournalEntryLineRequest(opex.Id, 0m, 100m, "مصروف"),
        ]));

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task PurchaseInvoice_CreatesAndIncreasesStock()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var suppliers = scope.ServiceProvider.GetRequiredService<IRepository<Supplier>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var supplier = Supplier.Create(SupplierType.Local, "SUP-TEST", "مورد اختبار", "مورد اختبار");
        suppliers.Add(supplier);

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var item = Item.Create("ITM-TEST", "صنف اختبار", 10m, 25m);
        item.AddUnit(piece.Id, 1, 10m, 25m);
        item.AddStock(warehouse.Id, openingQuantity: 0, dangerQuantity: 5);
        items.Add(item);

        await unitOfWork.SaveChangesAsync();

        var itemId = item.Id;
        var unitId = item.Units.First().Id;

        var stockAfter = await sender.Send(new CreatePurchaseInvoiceCommand(
            DateTime.Today,
            supplier.Id,
            warehouse.Id,
            PaymentType.Cash,
            null,
            PaidAmount: 120m,
            Notes: "فاتورة تجريبية",
            Items:
            [
                new PurchaseLineRequest(itemId, unitId, Quantity: 10m, UnitCost: 12m, DiscountAmount: 0m),
            ]));

        Assert.True(stockAfter.IsSuccess, stockAfter.Error);
        Assert.Equal(120m, stockAfter.Value!.Total);
        Assert.Equal(120m, stockAfter.Value.PaidAmount);
        Assert.Equal(0m, stockAfter.Value.RemainingAmount);
        Assert.Equal(InvoiceStatus.Posted, stockAfter.Value.Status);

        var invoiceId = stockAfter.Value.Id;

        var stockRepo = scope.ServiceProvider.GetRequiredService<IRepository<ItemWarehouseStock>>();
        var actualQty = await stockRepo.Query()
            .Where(s => s.ItemId == itemId && s.WarehouseId == warehouse.Id)
            .Select(s => s.Quantity)
            .FirstAsync();
        Assert.Equal(10m, actualQty);

        var list = await sender.Send(new ListPurchaseInvoicesQuery());
        Assert.True(list.IsSuccess, list.Error);
        Assert.Contains(list.Value!.Items, i => i.Id == invoiceId);

        var dash = await sender.Send(new GetDashboardQuery());
        Assert.True(dash.IsSuccess, dash.Error);
        Assert.True(dash.Value!.PurchasesMonth >= 120m);
    }

    [Fact]
    public async Task PurchaseInvoice_UnknownItem_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var suppliers = scope.ServiceProvider.GetRequiredService<IRepository<Supplier>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var supplier = Supplier.Create(SupplierType.Local, "SUP-TEST2", "مورد اختبار", "مورد اختبار");
        suppliers.Add(supplier);
        await unitOfWork.SaveChangesAsync();

        var result = await sender.Send(new CreatePurchaseInvoiceCommand(
            DateTime.Today,
            supplier.Id,
            warehouse.Id,
            PaymentType.Cash,
            null,
            0m,
            null,
        [
            new PurchaseLineRequest(Guid.NewGuid(), Guid.NewGuid(), 1m, 10m, 0m),
        ]));

        Assert.False(result.IsSuccess);
        Assert.Contains("غير موجود", result.Error);
    }

    [Fact]
    public async Task Category_MainAndSub_RegisterAndList()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var main = await sender.Send(new CreateCategoryCommand("CAT-MAIN", "تصنيف رئيسي اختبار", null));
        Assert.True(main.IsSuccess, main.Error);

        var sub = await sender.Send(new CreateCategoryCommand("CAT-SUB", "تصنيف فرعي اختبار", main.Value));
        Assert.True(sub.IsSuccess, sub.Error);

        var list = await sender.Send(new ListBaseDataQuery());
        Assert.True(list.IsSuccess, list.Error);
        Assert.Contains(list.Value.Categories, c => c.Code == "CAT-MAIN" && c.ParentId == null);
        Assert.Contains(list.Value.Categories, c => c.Code == "CAT-SUB" && c.ParentId == main.Value);
    }

    [Fact]
    public async Task Category_DuplicateCode_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var first = await sender.Send(new CreateCategoryCommand("CAT-DUP", "تصنيف مكرر", null));
        Assert.True(first.IsSuccess, first.Error);

        var dup = await sender.Send(new CreateCategoryCommand("CAT-DUP", "تصنيف مكرر آخر", first.Value));
        Assert.False(dup.IsSuccess);
        Assert.Contains("مسجّل مسبقاً", dup.Error);
    }

    [Fact]
    public async Task Lookups_IncludeCategories()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var categories = scope.ServiceProvider.GetRequiredService<IRepository<Category>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var cat = Category.Create("CAT-LK", "تصنيف للوكبس");
        categories.Add(cat);
        await unitOfWork.SaveChangesAsync();

        var result = await sender.Send(new GetLookupsQuery());
        Assert.True(result.IsSuccess, result.Error);
        Assert.Contains(result.Value!.Categories, c => c.Code == "CAT-LK");
    }

    [Fact]
    public async Task SalesReturn_ReturnsStockAndRecordsReturnWithNote()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var returnsRepo = scope.ServiceProvider.GetRequiredService<IRepository<SalesReturn>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 0m));

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var item = Item.Create("SR-ITM", "صنف للمردود", 10m, 25m);
        item.AddUnit(piece.Id, 1, 10m, 25m);
        item.AddStock(warehouse.Id, openingQuantity: 20m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: null,
            warehouse.Id,
            PaymentType.Cash,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 50m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: "فاتورة للتجربة",
            Items:
            [
                new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 2m, DefaultPrice: 25m, FinalPrice: 25m, DiscountAmount: 0m),
            ]));

        Assert.True(sold.IsSuccess, sold.Error);
        Assert.Equal(InvoiceStatus.Posted, sold.Value!.Status);
        var invoiceItemId = sold.Value.Items.Single().Id;

        var returned = await sender.Send(new CreateSalesReturnCommand(
            sold.Value.Id,
            warehouse.Id,
            Notes: "كسر أثناء النقل",
            Items: [new SalesReturnLineRequest(invoiceItemId, Quantity: 1m)],
            Reason: "كسر أثناء النقل"));

        Assert.True(returned.IsSuccess, returned.Error);
        Assert.Equal(25m, returned.Value!.Total);
        Assert.Equal("كسر أثناء النقل", returned.Value.Notes);
        Assert.StartsWith("SR-", returned.Value.Number);

        var stockRepo = scope.ServiceProvider.GetRequiredService<IRepository<ItemWarehouseStock>>();
        var actualQty = await stockRepo.Query()
            .Where(s => s.ItemId == item.Id && s.WarehouseId == warehouse.Id)
            .Select(s => s.Quantity)
            .FirstAsync();
        Assert.Equal(19m, actualQty);

        var listed = await sender.Send(new ListSalesReturnsQuery(sold.Value.Id));
        Assert.True(listed.IsSuccess, listed.Error);
        Assert.Contains(listed.Value!.Items, r => r.Id == returned.Value.Id && r.Notes == "كسر أثناء النقل");
    }

    [Fact]
    public async Task SalesReturn_ExceedingSoldQuantity_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 0m));

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var item = Item.Create("SR-ITM2", "صنف مردود يتجاوز", 10m, 25m);
        item.AddUnit(piece.Id, 1, 10m, 25m);
        item.AddStock(warehouse.Id, openingQuantity: 20m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: null,
            warehouse.Id,
            PaymentType.Cash,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 25m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: null,
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 1m, DefaultPrice: 25m, FinalPrice: 25m, DiscountAmount: 0m)]));

        Assert.True(sold.IsSuccess, sold.Error);
        var invoiceItemId = sold.Value!.Items.Single().Id;

        var returned = await sender.Send(new CreateSalesReturnCommand(
            sold.Value.Id,
            warehouse.Id,
            Notes: null,
            Items: [new SalesReturnLineRequest(invoiceItemId, Quantity: 5m)],
            Reason: "مرتجع اختبار"));

        Assert.False(returned.IsSuccess);
        Assert.Contains("تتجاوز", returned.Error);
    }

    [Fact]
    public async Task SalesReturn_ReducesInvoiceBalanceAndRemaining()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 0m));

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, "CUS-BAL", "عميل الرصيد", "عميل الرصيد");
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        customers.Add(customer);

        var item = Item.Create("SR-BAL", "صنف لرصيد الفاتورة", 10m, 25m);
        item.AddUnit(piece.Id, 1, 10m, 25m);
        item.AddStock(warehouse.Id, openingQuantity: 10m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: customer.Id,
            warehouse.Id,
            PaymentType.Credit,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 0m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: null,
            Items:
            [
                new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 1m, DefaultPrice: 25m, FinalPrice: 25m, DiscountAmount: 0m),
                new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 1m, DefaultPrice: 25m, FinalPrice: 25m, DiscountAmount: 0m),
            ]));

        Assert.True(sold.IsSuccess, sold.Error);
        Assert.Equal(50m, sold.Value!.Total);
        Assert.Equal(0m, sold.Value!.PaidAmount);
        Assert.Equal(50m, sold.Value!.RemainingAmount);
        Assert.Equal(0m, sold.Value!.ReturnedAmount);

        var firstLine = sold.Value!.Items.First(i => i.Quantity == 1m && i.LineTotal == 25m);
        var firstReturn = await sender.Send(new CreateSalesReturnCommand(
            sold.Value.Id, warehouse.Id, Notes: null, Items: [new SalesReturnLineRequest(firstLine.Id, 1m)],
            Reason: "مرتجع اختبار"));
        Assert.True(firstReturn.IsSuccess, firstReturn.Error);
        Assert.Equal(25m, firstReturn.Value!.Total);

        var detail1 = await sender.Send(new GetSalesInvoiceQuery(sold.Value.Id));
        Assert.True(detail1.IsSuccess, detail1.Error);
        Assert.Equal(25m, detail1.Value!.ReturnedAmount);
        Assert.Equal(50m, detail1.Value!.Total);
        Assert.Equal(0m, detail1.Value!.PaidAmount);
        Assert.Equal(25m, detail1.Value!.RemainingAmount);

        var list1 = await sender.Send(new ListSalesInvoicesQuery());
        Assert.True(list1.IsSuccess, list1.Error);
        Assert.Equal(25m, list1.Value!.Items.Single(i => i.Id == sold.Value.Id).ReturnedAmount);
        Assert.Equal(25m, list1.Value!.Items.Single(i => i.Id == sold.Value.Id).RemainingAmount);
    }

    [Fact]
    public async Task SalesReturn_MultipleReturns_AccumulateUpToFullBalance()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, "CUS-MULTI", "عميل المردودات المتعددة", "عميل المردودات المتعددة");
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        customers.Add(customer);

        var item = Item.Create("SR-MULTI", "صنف لمردودات متعددة", 10m, 20m);
        item.AddUnit(piece.Id, 1, 10m, 20m);
        item.AddStock(warehouse.Id, openingQuantity: 10m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: customer.Id,
            warehouse.Id,
            PaymentType.Credit,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 10m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: null,
            Items:
            [
                new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 2m, DefaultPrice: 20m, FinalPrice: 20m, DiscountAmount: 0m),
            ]));

        Assert.True(sold.IsSuccess, sold.Error);
        var lineId = sold.Value!.Items.Single().Id;

        // مردود أول: نصف الكمية (20) → المتبقي 60 - 10 = 50
        var first = await sender.Send(new CreateSalesReturnCommand(
            sold.Value.Id, warehouse.Id, Notes: null, Items: [new SalesReturnLineRequest(lineId, 1m)],
            Reason: "مرتجع اختبار"));
        Assert.True(first.IsSuccess, first.Error);
        Assert.Equal(20m, first.Value!.Total);

        var detail1 = await sender.Send(new GetSalesInvoiceQuery(sold.Value.Id));
        Assert.Equal(40m, detail1.Value!.Total);
        Assert.Equal(20m, detail1.Value!.ReturnedAmount);
        Assert.Equal(10m, detail1.Value!.PaidAmount);
        Assert.Equal(10m, detail1.Value!.RemainingAmount);

        // مردود ثاني على نفس البند: الكمية المتبقية (1) → المتبقي صفر
        var second = await sender.Send(new CreateSalesReturnCommand(
            sold.Value.Id, warehouse.Id, Notes: null, Items: [new SalesReturnLineRequest(lineId, 1m)],
            Reason: "مرتجع اختبار"));
        Assert.True(second.IsSuccess, second.Error);

        var detail2 = await sender.Send(new GetSalesInvoiceQuery(sold.Value.Id));
        Assert.Equal(40m, detail2.Value!.Total);
        Assert.Equal(40m, detail2.Value!.ReturnedAmount);
        Assert.Equal(10m, detail2.Value!.PaidAmount);
        Assert.Equal(-10m, detail2.Value!.RemainingAmount);
    }

    [Fact]
    public async Task SalesReturn_FullyPaidCashInvoice_ReturnGoesNegativeAsRefund()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var item = Item.Create("SR-CASH", "صنف كاش مردود", 10m, 30m);
        item.AddUnit(piece.Id, 1, 10m, 30m);
        item.AddStock(warehouse.Id, openingQuantity: 10m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: null,
            warehouse.Id,
            PaymentType.Cash,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 30m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: null,
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 1m, DefaultPrice: 30m, FinalPrice: 30m, DiscountAmount: 0m)]));

        Assert.True(sold.IsSuccess, sold.Error);
        Assert.Equal(0m, sold.Value!.RemainingAmount);

        var returned = await sender.Send(new CreateSalesReturnCommand(
            sold.Value.Id, warehouse.Id, Notes: null, Items: [new SalesReturnLineRequest(sold.Value!.Items.Single().Id, 1m)],
            Reason: "مرتجع اختبار"));

        Assert.True(returned.IsSuccess, returned.Error);
        Assert.Equal(30m, returned.Value!.Total);

        var detail = await sender.Send(new GetSalesInvoiceQuery(sold.Value.Id));
        Assert.True(detail.IsSuccess, detail.Error);
        Assert.Equal(30m, detail.Value!.ReturnedAmount);
        Assert.Equal(-30m, detail.Value!.RemainingAmount);
    }

    [Fact]
    public async Task SalesReturn_DiscountedLine_ReturnTotalUsesNetLinePrice()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var item = Item.Create("SR-DISC", "صنف مخفض مردود", 10m, 30m);
        item.AddUnit(piece.Id, 1, 10m, 30m);
        item.AddStock(warehouse.Id, openingQuantity: 10m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: null,
            warehouse.Id,
            PaymentType.Cash,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 25m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: null,
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 1m, DefaultPrice: 30m, FinalPrice: 30m, DiscountAmount: 5m)]));

        Assert.True(sold.IsSuccess, sold.Error);
        Assert.Equal(25m, sold.Value!.Total);

        // LineTotal = (30 × 1) - 5 = 25 → مردود الكمية كاملة = 25 وليس 30
        var returned = await sender.Send(new CreateSalesReturnCommand(
            sold.Value.Id, warehouse.Id, Notes: null, Items: [new SalesReturnLineRequest(sold.Value!.Items.Single().Id, 1m)],
            Reason: "مرتجع اختبار"));

        Assert.True(returned.IsSuccess, returned.Error);
        Assert.Equal(25m, returned.Value!.Total);
        Assert.Equal(25m, returned.Value!.Items.Single().UnitPrice);
        Assert.Equal(25m, returned.Value!.Items.Single().LineTotal);

        var detail = await sender.Send(new GetSalesInvoiceQuery(sold.Value.Id));
        Assert.Equal(25m, detail.Value!.ReturnedAmount);
        Assert.Equal(25m, detail.Value!.Total);
    }

    [Fact]
    public async Task SalesReturn_InvoiceNotPosted_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var invoice = SalesInvoice.Create("DRAFT-RET", DateTime.Today, null, warehouse.Id, PaymentType.Cash);
        var invoices = scope.ServiceProvider.GetRequiredService<IRepository<SalesInvoice>>();
        invoices.Add(invoice);
        await unitOfWork.SaveChangesAsync();

        var result = await sender.Send(new CreateSalesReturnCommand(
            invoice.Id, warehouse.Id, Notes: null, Items: [new SalesReturnLineRequest(Guid.Empty, 1m)], Reason: "مرتجع اختبار"));

        Assert.False(result.IsSuccess);
        Assert.Contains("مرحّلة", result.Error);
    }

    [Fact]
    public async Task InstallmentInvoice_CreatesPlanWithInstallmentsAndTracksBalance()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 0m));

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, "CUS-INST-1", "عميل تقسيط", "عميل تقسيط");
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        customers.Add(customer);

        var item = Item.Create("INST-1", "صنف تقسيط", 10m, 40m);
        item.AddUnit(piece.Id, 1, 10m, 40m);
        item.AddStock(warehouse.Id, openingQuantity: 20m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: customer.Id,
            warehouse.Id,
            PaymentType.Installment,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 10m,
            InstallmentCount: 4,
            DownPayment: 10m,
            Notes: "بيع بالتقسيط",
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 1m, DefaultPrice: 40m, FinalPrice: 40m, DiscountAmount: 0m)]));

        Assert.True(sold.IsSuccess, sold.Error);
        Assert.Equal(PaymentType.Installment, sold.Value!.PaymentType);
        Assert.Equal(40m, sold.Value.Total);
        Assert.Equal(10m, sold.Value.PaidAmount);
        Assert.Equal(30m, sold.Value.RemainingAmount);
        Assert.Equal(InvoiceStatus.Posted, sold.Value.Status);

        var planQuery = await sender.Send(new GetInstallmentPlanQuery(SalesInvoiceId: sold.Value.Id));
        Assert.True(planQuery.IsSuccess, planQuery.Error);

        var plan = planQuery.Value!;
        Assert.Equal(sold.Value.Id, plan.SalesInvoiceId);
        Assert.Equal(sold.Value.Number, plan.InvoiceNumber);
        Assert.Equal(customer.Name, plan.CustomerName);
        Assert.Equal(10m, plan.DownPayment);
        Assert.Equal(30m, plan.FinancedAmount);
        Assert.Equal(4, plan.InstallmentCount);
        Assert.False(plan.IsCompleted);
        Assert.Equal(0m, plan.TotalPaid);
        Assert.Equal(4, plan.Installments.Count);
        Assert.All(plan.Installments, i => Assert.Equal(7.5m, i.Amount));
        Assert.True(plan.Installments.All(i => !i.IsPaid));
        Assert.Equal(DateTime.Today.AddMonths(4), plan.Installments.Last().DueDate);

        var listed = await sender.Send(new ListInstallmentPlansQuery());
        Assert.True(listed.IsSuccess, listed.Error);
        var row = listed.Value!.Items.Single(p => p.SalesInvoiceId == sold.Value.Id);
        Assert.Equal(sold.Value.Number, row.InvoiceNumber);
        Assert.Equal(30m, row.FinancedAmount);
        Assert.Equal(0m, row.TotalPaid);
        Assert.Equal(0, row.OverdueCount);
    }

    [Fact]
    public async Task InstallmentPayment_FullAndPartial_UpdatesBalanceAndCompletesPlan()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 0m));

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, "CUS-INST-2", "عميل تقسيط ش.", "عميل تقسيط ش.");
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        customers.Add(customer);

        var item = Item.Create("INST-2", "صنف تقسيط ش", 10m, 40m);
        item.AddUnit(piece.Id, 1, 10m, 40m);
        item.AddStock(warehouse.Id, openingQuantity: 20m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: customer.Id,
            warehouse.Id,
            PaymentType.Installment,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 10m,
            InstallmentCount: 4,
            DownPayment: 10m,
            Notes: null,
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 1m, DefaultPrice: 40m, FinalPrice: 40m, DiscountAmount: 0m)]));

        Assert.True(sold.IsSuccess, sold.Error);

        var plan = (await sender.Send(new GetInstallmentPlanQuery(SalesInvoiceId: sold.Value.Id))).Value!;

        var pay1 = await sender.Send(new RecordInstallmentPaymentCommand(plan.Id, 1, 7.5m));
        Assert.True(pay1.IsSuccess, pay1.Error);
        Assert.Equal(7.5m, pay1.Value!.TotalPaid);
        Assert.True(pay1.Value.Installments.Single(i => i.Sequence == 1).IsPaid);

        var detail1 = await sender.Send(new GetSalesInvoiceQuery(sold.Value.Id));
        Assert.Equal(17.5m, detail1.Value!.PaidAmount);
        Assert.Equal(22.5m, detail1.Value.RemainingAmount);

        var duplicate = await sender.Send(new RecordInstallmentPaymentCommand(plan.Id, 1, 1m));
        Assert.False(duplicate.IsSuccess);
        Assert.Contains("مسدَّد", duplicate.Error);

        var partial = await sender.Send(new RecordInstallmentPaymentCommand(plan.Id, 2, 3m, PaymentMethod.Card, Notes: "دفعة جزئية"));
        Assert.True(partial.IsSuccess, partial.Error);

        var detail2 = await sender.Send(new GetSalesInvoiceQuery(sold.Value.Id));
        Assert.Equal(20.5m, detail2.Value!.PaidAmount);
        Assert.Equal(19.5m, detail2.Value.RemainingAmount);

        var rest = await sender.Send(new RecordInstallmentPaymentCommand(plan.Id, 2, 4.5m));
        Assert.True(rest.IsSuccess, rest.Error);
        var pay34a = await sender.Send(new RecordInstallmentPaymentCommand(plan.Id, 3, 7.5m));
        Assert.True(pay34a.IsSuccess, pay34a.Error);
        var pay34b = await sender.Send(new RecordInstallmentPaymentCommand(plan.Id, 4, 7.5m));
        Assert.True(pay34b.IsSuccess, pay34b.Error);

        var final = (await sender.Send(new GetInstallmentPlanQuery(PlanId: plan.Id))).Value!;
        Assert.True(final.IsCompleted);
        Assert.Equal(30m, final.TotalPaid);

        var finalDetail = await sender.Send(new GetSalesInvoiceQuery(sold.Value.Id));
        Assert.Equal(40m, finalDetail.Value!.PaidAmount);
        Assert.Equal(0m, finalDetail.Value.RemainingAmount);

        var paymentCount = await scope.ServiceProvider.GetRequiredService<IRepository<CustomerPaymentAllocation>>().Query()
            .CountAsync(a => a.SalesInvoiceId == sold.Value.Id);
        Assert.Equal(5, paymentCount);

        var activeList = await sender.Send(new ListInstallmentPlansQuery());
        Assert.DoesNotContain(activeList.Value!.Items, p => p.SalesInvoiceId == sold.Value.Id);

        var allList = await sender.Send(new ListInstallmentPlansQuery(IncludeCompleted: true));
        var completedRow = allList.Value!.Items.Single(p => p.SalesInvoiceId == sold.Value.Id);
        Assert.True(completedRow.IsCompleted);
        Assert.Equal(4, completedRow.PaidCount);
        Assert.Equal(30m, completedRow.TotalPaid);
    }

    [Fact]
    public async Task InstallmentPayment_ExceedingRemaining_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 0m));

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, "CUS-INST-3", "عميل تقسيط ز", "عميل تقسيط ز");
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        customers.Add(customer);

        var item = Item.Create("INST-3", "صنف تقسيط ز", 10m, 40m);
        item.AddUnit(piece.Id, 1, 10m, 40m);
        item.AddStock(warehouse.Id, openingQuantity: 20m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: customer.Id,
            warehouse.Id,
            PaymentType.Installment,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 10m,
            InstallmentCount: 4,
            DownPayment: 10m,
            Notes: null,
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 1m, DefaultPrice: 40m, FinalPrice: 40m, DiscountAmount: 0m)]));

        Assert.True(sold.IsSuccess, sold.Error);
        var plan = (await sender.Send(new GetInstallmentPlanQuery(SalesInvoiceId: sold.Value.Id))).Value!;

        var overpay = await sender.Send(new RecordInstallmentPaymentCommand(plan.Id, 1, 8m));
        Assert.False(overpay.IsSuccess);
        Assert.Contains("تتجاوز", overpay.Error);

        var detail = await sender.Send(new GetSalesInvoiceQuery(sold.Value.Id));
        Assert.Equal(10m, detail.Value!.PaidAmount);
        Assert.Equal(30m, detail.Value.RemainingAmount);
    }

    [Fact]
    public async Task InstallmentPayment_CashNeedsOpenShift_NonCashWorksWithoutShift()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 0m));

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, "CUS-INST-4", "عميل تقسيط لاك", "عميل تقسيط لاك");
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        customers.Add(customer);

        var item = Item.Create("INST-4", "صنف تقسيط لاك", 10m, 40m);
        item.AddUnit(piece.Id, 1, 10m, 40m);
        item.AddStock(warehouse.Id, openingQuantity: 20m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: customer.Id,
            warehouse.Id,
            PaymentType.Installment,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 10m,
            InstallmentCount: 4,
            DownPayment: 10m,
            Notes: null,
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 1m, DefaultPrice: 40m, FinalPrice: 40m, DiscountAmount: 0m)]));

        Assert.True(sold.IsSuccess, sold.Error);
        var plan = (await sender.Send(new GetInstallmentPlanQuery(SalesInvoiceId: sold.Value.Id))).Value!;

        var shiftRepo = scope.ServiceProvider.GetRequiredService<IRepository<CashierShift>>();
        var openShifts = await shiftRepo.Query()
            .Where(s => s.UserId == fixture.AdminUserId && s.Status == ShiftStatus.Open)
            .ToListAsync();
        foreach (var shift in openShifts)
        {
            var closed = await sender.Send(new CloseShiftCommand(
                shift.Id,
                CountedCash: 0m,
                DifferenceReason: "إقفال الوردية في الاختبار — كل النقدية اتقفلت على الصفر"));
            Assert.True(closed.IsSuccess, closed.Error);
        }

        var cashPay = await sender.Send(new RecordInstallmentPaymentCommand(plan.Id, 1, 5m, PaymentMethod.Cash));
        Assert.False(cashPay.IsSuccess);
        Assert.Contains("لا توجد وردية مفتوحة", cashPay.Error);

        var cardPay = await sender.Send(new RecordInstallmentPaymentCommand(plan.Id, 1, 5m, PaymentMethod.Card));
        Assert.True(cardPay.IsSuccess, cardPay.Error);

        var detail = await sender.Send(new GetSalesInvoiceQuery(sold.Value.Id));
        Assert.Equal(15m, detail.Value!.PaidAmount);
        Assert.Equal(25m, detail.Value.RemainingAmount);
    }

    [Fact]
    public async Task InstallmentInvoice_WithoutCustomer_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();

        await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 0m));

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");

        var result = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: null,
            warehouse.Id,
            PaymentType.Installment,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 10m,
            InstallmentCount: 4,
            DownPayment: 10m,
            Notes: null,
            Items: [new SalesLineRequest(Guid.NewGuid(), Guid.NewGuid(), Quantity: 1m, DefaultPrice: 40m, FinalPrice: 40m, DiscountAmount: 0m)]));

        Assert.False(result.IsSuccess);
        Assert.Contains("عميل", result.Error);
    }

    [Fact]
    public async Task ConcurrentQueries_OnSameScope_DoNotThrowEfConcurrency()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var lookupsTask = sender.Send(new GetLookupsQuery(), CancellationToken.None);
        var trialTask = sender.Send(new GetTrialBalanceQuery(), CancellationToken.None);

        var lookups = await lookupsTask;
        var trial = await trialTask;

        Assert.True(lookups.IsSuccess, lookups.Error);
        Assert.True(trial.IsSuccess, trial.Error);
    }
}