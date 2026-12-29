using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.PurchaseReturns;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.StockTransfers;
using CleverSys.Application.Features.SupplierPayments;
using CleverSys.Application.Features.Treasury;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests.FinancialIntegrity;

/// <summary>
/// صحة «التحويل بين العمليات»: أثر كل عملية على ما بعدها —
/// أرصدة الشريك مقابل دفتر الأستاذ، عكس البيع على الإيراد والمخزون،
/// تسديد الموردين، عزل التحويل المخزني عن المالية، وتقارير الخزنة.
/// </summary>
[Collection("db")]
public sealed class CrossOperationFlowTests(TestFixture fixture)
{
    [Fact]
    public async Task CreditSale_ThenFullPaymentOnInvoice_NetsCustomerAndReceivableToZero()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("FLOW-CR"));

        var sale = await FinancialTestKit.SellAsync(sender, parties, quantity: 4m, unitPrice: 50m,
            PaymentType.Credit, paidAmount: 0m, customerId: parties.CustomerId);

        var balanceAfterSale = await sender.Send(new GetCustomerBalanceQuery(parties.CustomerId));
        Assert.True(balanceAfterSale.IsSuccess, balanceAfterSale.Error);
        Assert.Equal(200m, balanceAfterSale.Value!.TotalBalance);
        Assert.Equal(200m, await FinancialTestKit.CustomerAxisNetAsync(scope, defaults.ReceivableId, parties.CustomerId));

        var payment = await sender.Send(new CreateCustomerPaymentCommand(
            parties.CustomerId,
            DateTime.Today,
            200m,
            PaymentMethod.Cash,
            CustomerPaymentAllocationMode.OnInvoice,
            CashierShiftId: null,
            Notes: "تسديد كامل",
            Allocations: [new CreatePaymentAllocationRequest(sale.Id, 200m)]));
        Assert.True(payment.IsSuccess, payment.Error);

        var balanceAfterPayment = await sender.Send(new GetCustomerBalanceQuery(parties.CustomerId));
        Assert.True(balanceAfterPayment.IsSuccess, balanceAfterPayment.Error);
        Assert.Equal(0m, balanceAfterPayment.Value!.TotalBalance);

        Assert.Equal(0m, await FinancialTestKit.CustomerAxisNetAsync(scope, defaults.ReceivableId, parties.CustomerId));

        var invoices = scope.ServiceProvider.GetRequiredService<IRepository<SalesInvoice>>();
        var invoice = await invoices.Query().AsNoTracking().SingleAsync(i => i.Id == sale.Id);
        Assert.Equal(200m, invoice.PaidAmount);
        Assert.Equal(0m, invoice.RemainingAmount);
        Assert.Equal(InvoicePaymentState.Paid, invoice.PaymentState);
    }

    [Fact]
    public async Task Sale_ThenFullSalesReturn_NetsRevenueToZeroAndRestoresStock()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("FLOW-RET"));

        var stockBefore = await FinancialTestKit.StockAsync(scope, parties.ItemId, parties.WarehouseId);

        var sale = await FinancialTestKit.SellAsync(sender, parties, quantity: 3m, unitPrice: 40m,
            PaymentType.Credit, paidAmount: 0m, customerId: parties.CustomerId);

        var returned = await sender.Send(new CreateSalesReturnCommand(
            sale.Id,
            parties.WarehouseId,
            null,
            [new SalesReturnLineRequest(sale.Items[0].Id, 3m)], Reason: "مرتجع اختبار"));
        Assert.True(returned.IsSuccess, returned.Error);

        var saleEntry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.SalesInvoice, sale.Id);
        var returnEntry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.SalesReturn, returned.Value!.Id);
        Assert.NotNull(saleEntry);
        Assert.NotNull(returnEntry);

        Assert.Equal(0m, FinancialTestKit.NetOn(saleEntry!, defaults.RevenueId) + FinancialTestKit.NetOn(returnEntry!, defaults.RevenueId));
        Assert.Equal(0m, FinancialTestKit.NetOn(saleEntry!, defaults.ReceivableId) + FinancialTestKit.NetOn(returnEntry!, defaults.ReceivableId));
        Assert.Equal(0m, FinancialTestKit.NetOn(saleEntry!, defaults.CogsId) + FinancialTestKit.NetOn(returnEntry!, defaults.CogsId));
        Assert.Equal(0m, FinancialTestKit.NetOn(saleEntry!, defaults.InventoryId) + FinancialTestKit.NetOn(returnEntry!, defaults.InventoryId));

        Assert.Equal(0m, await FinancialTestKit.CustomerAxisNetAsync(scope, defaults.ReceivableId, parties.CustomerId));
        Assert.Equal(stockBefore, await FinancialTestKit.StockAsync(scope, parties.ItemId, parties.WarehouseId));

        var balance = await sender.Send(new GetCustomerBalanceQuery(parties.CustomerId));
        Assert.True(balance.IsSuccess, balance.Error);
        Assert.Equal(0m, balance.Value!.TotalBalance);
    }

    [Fact]
    public async Task Purchase_ThenSupplierPaymentOnAccount_NetsPayableForSupplierToZero()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var ledger = scope.ServiceProvider.GetRequiredService<IPartnerLedgerService>();
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("FLOW-AP"));

        var purchase = await FinancialTestKit.PurchaseAsync(sender, parties, quantity: 5m, unitCost: 10m, paidAmount: 0m);
        Assert.Equal(50m, purchase.RemainingAmount);

        var balanceAfterPurchase = await ledger.GetSupplierBalanceAsync(parties.SupplierId);
        Assert.True(balanceAfterPurchase.IsSuccess, balanceAfterPurchase.Error);
        Assert.Equal(-50m, balanceAfterPurchase.Value);
        Assert.Equal(-50m, await FinancialTestKit.SupplierAxisNetAsync(scope, defaults.PayableId, parties.SupplierId));

        var payment = await sender.Send(new CreateSupplierPaymentCommand(
            parties.SupplierId,
            DateTime.Today,
            50m,
            PaymentMethod.Cash,
            SupplierPaymentAllocationMode.OnInvoice,
            Notes: "تسديد المورد",
            Allocations: [new CreateSupplierPaymentAllocationRequest(purchase.Id, 50m)]));
        Assert.True(payment.IsSuccess, payment.Error);

        var balanceAfterPayment = await ledger.GetSupplierBalanceAsync(parties.SupplierId);
        Assert.True(balanceAfterPayment.IsSuccess, balanceAfterPayment.Error);
        Assert.Equal(0m, balanceAfterPayment.Value);
        Assert.Equal(0m, await FinancialTestKit.SupplierAxisNetAsync(scope, defaults.PayableId, parties.SupplierId));

        var invoices = scope.ServiceProvider.GetRequiredService<IRepository<PurchaseInvoice>>();
        var invoice = await invoices.Query().AsNoTracking().SingleAsync(i => i.Id == purchase.Id);
        Assert.Equal(0m, invoice.RemainingAmount);
    }

    [Fact]
    public async Task StockTransfer_MovesStockWithoutTouchingTheGeneralLedger()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var token = FinancialTestKit.Tag("FLOW-TR");

        var from = Warehouse.Create($"{token}-A", "مخزن مصدر التحويل");
        var to = Warehouse.Create($"{token}-B", "مخزن وجهة التحويل");
        warehouses.Add(from);
        warehouses.Add(to);

        var item = Item.Create(token, "صنف التحويل المالي", 10m, 100m);
        item.AddStock(from.Id, openingQuantity: 30m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var journalBefore = await FinancialTestKit.JournalCountAsync(scope);

        var created = await sender.Send(new CreateStockTransferCommand(
            from.Id, to.Id, "تحويل بين المخازن", [new StockTransferLineRequest(item.Id, 12m)]));
        Assert.True(created.IsSuccess, created.Error);

        var sent = await sender.Send(new SendStockTransferCommand(created.Value!.Id));
        Assert.True(sent.IsSuccess, sent.Error);

        var received = await sender.Send(new ReceiveStockTransferCommand(created.Value.Id));
        Assert.True(received.IsSuccess, received.Error);
        Assert.Equal(StockTransferStatus.Received, received.Value!.Status);

        Assert.Equal(18m, await FinancialTestKit.StockAsync(scope, item.Id, from.Id));
        Assert.Equal(12m, await FinancialTestKit.StockAsync(scope, item.Id, to.Id));

        Assert.Equal(journalBefore, await FinancialTestKit.JournalCountAsync(scope));
    }

    [Fact]
    public async Task TreasuryReport_ClosingBalance_MatchesGeneralLedgerCashNet()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);

        var report = await sender.Send(new GetTreasuryReportQuery());
        Assert.True(report.IsSuccess, report.Error);

        var ledgerNet = await FinancialTestKit.AccountNetAsync(scope, defaults.CashId);

        Assert.Equal(defaults.CashId, report.Value!.AccountId);
        Assert.Equal(ledgerNet, report.Value.ClosingBalance);
        Assert.Equal(report.Value.OpeningBalance + report.Value.InTotal - report.Value.OutTotal, report.Value.ClosingBalance);
        Assert.Equal(report.Value.InTotal, report.Value.Rows.Sum(r => r.InAmount));
        Assert.Equal(report.Value.OutTotal, report.Value.Rows.Sum(r => r.OutAmount));

        var lastRunning = report.Value.Rows.Count == 0
            ? report.Value.OpeningBalance
            : report.Value.Rows[^1].RunningBalance;
        Assert.Equal(report.Value.ClosingBalance, lastRunning);
    }

    [Fact]
    public async Task CashSale_FullReturn_DoesNotCreditAccountsReceivableAndRefundsCash()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("FLOW-CASH"));

        var before = await FinancialTestKit.AccountNetAsync(scope, defaults.CashId);

        var sale = await FinancialTestKit.SellAsync(sender, parties, quantity: 1m, unitPrice: 150m,
            PaymentType.Cash, paidAmount: 150m, customerId: null);
        var afterSale = await FinancialTestKit.AccountNetAsync(scope, defaults.CashId);
        Assert.Equal(before + 150m, afterSale);

        var returned = await sender.Send(new CreateSalesReturnCommand(
            sale.Id, parties.WarehouseId, null,
            [new SalesReturnLineRequest(sale.Items[0].Id, 1m)], Reason: "مرتجع اختبار"));
        Assert.True(returned.IsSuccess, returned.Error);

        var returnEntry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.SalesReturn, returned.Value!.Id);
        Assert.NotNull(returnEntry);

        // فاتورة نقدية لم تُنشئ ذمة مدينة أصلاً — المردود لا يجوز أن يخصم من ذمم العملاء.
        Assert.Equal(0m, FinancialTestKit.CreditOn(returnEntry!, defaults.ReceivableId));

        var afterReturn = await FinancialTestKit.AccountNetAsync(scope, defaults.CashId);
        Assert.Equal(before, afterReturn);

        var report = await sender.Send(new GetTreasuryReportQuery());
        Assert.True(report.IsSuccess, report.Error);
        Assert.Equal(afterReturn, report.Value!.ClosingBalance);
    }

    [Fact]
    public async Task CashPurchase_FullReturn_DoesNotCreditAccountsPayableAndRefundsCash()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("FLOW-CASHPUR"));

        var before = await FinancialTestKit.AccountNetAsync(scope, defaults.CashId);

        var purchase = await FinancialTestKit.PurchaseAsync(sender, parties, quantity: 4m, unitCost: 25m,
            paidAmount: 100m, paymentType: PaymentType.Cash);
        var afterPurchase = await FinancialTestKit.AccountNetAsync(scope, defaults.CashId);
        Assert.Equal(before - 100m, afterPurchase);
        Assert.Equal(0m, await FinancialTestKit.SupplierAxisNetAsync(scope, defaults.PayableId, parties.SupplierId));

        var returned = await sender.Send(new CreatePurchaseReturnCommand(
            purchase.Id, parties.WarehouseId, "رد شراء نقدي",
            [new PurchaseReturnLineRequest(purchase.Items[0].Id, 4m)]));
        Assert.True(returned.IsSuccess, returned.Error);

        var returnEntry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.PurchaseReturn, returned.Value!.Id);
        Assert.NotNull(returnEntry);

        // شراء نقدي بالكامل: المردود يسترجع النقدي لا أن يخصم من ذمم الموردين.
        Assert.Equal(0m, FinancialTestKit.CreditOn(returnEntry!, defaults.PayableId));
        Assert.Equal(0m, FinancialTestKit.DebitOn(returnEntry!, defaults.PayableId));
        Assert.Equal(100m, FinancialTestKit.DebitOn(returnEntry!, defaults.CashId));

        var afterReturn = await FinancialTestKit.AccountNetAsync(scope, defaults.CashId);
        Assert.Equal(before, afterReturn);
        Assert.Equal(0m, await FinancialTestKit.SupplierAxisNetAsync(scope, defaults.PayableId, parties.SupplierId));
    }
}
