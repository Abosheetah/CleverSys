using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Application.Features.Accounts;
using CleverSys.Application.Features.Expenses;
using CleverSys.Application.Features.InventoryAdjustments;
using CleverSys.Application.Features.Installments;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Purchases;
using CleverSys.Application.Features.PurchaseReturns;
using CleverSys.Application.Features.SupplierPayments;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests.FinancialIntegrity;

/// <summary>
/// فحص أرجل الترحيل الدقيقة لكل عملية مالية: الحساب المدين والدائن والمبلغ ومحور الشريك.
/// أي انحراف هنا يعني قيداً خاطئاً في دفتر الأستاذ حتى لو بقي القيد «متزناً».
/// </summary>
[Collection("db")]
public sealed class PostingLegsTests(TestFixture fixture)
{
    [Fact]
    public async Task CashSale_FullPayment_PostsCashRevenueAndCogsInventoryLegs()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-SALE-CASH"));

        var sale = await FinancialTestKit.SellAsync(sender, parties, quantity: 2m, unitPrice: 100m,
            PaymentType.Cash, paidAmount: 200m, customerId: null);

        var entry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.SalesInvoice, sale.Id);
        Assert.NotNull(entry);
        Assert.True(entry!.IsPosted);
        Assert.True(entry.IsBalanced);
        Assert.Equal(JournalType.Sales, entry.JournalType);
        Assert.Equal(sale.Number, entry.SourceNumber);

        Assert.Equal(200m, FinancialTestKit.DebitOn(entry, defaults.CashId));
        Assert.Equal(0m, FinancialTestKit.CreditOn(entry, defaults.CashId));
        Assert.Equal(200m, FinancialTestKit.CreditOn(entry, defaults.RevenueId));
        Assert.Equal(20m, FinancialTestKit.DebitOn(entry, defaults.CogsId));
        Assert.Equal(20m, FinancialTestKit.CreditOn(entry, defaults.InventoryId));
        Assert.Equal(0m, FinancialTestKit.DebitOn(entry, defaults.ReceivableId));
        Assert.Equal(4, entry.Lines.Count);
        Assert.All(entry.Lines, l => Assert.True(l.Debit >= 0 && l.Credit >= 0));

        var stock = await FinancialTestKit.StockAsync(scope, parties.ItemId, parties.WarehouseId);
        Assert.Equal(parties.OpeningQuantity - 2m, stock);
    }

    [Fact]
    public async Task CreditSale_PostsReceivableWithCustomerAxis()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-SALE-CR"));

        var sale = await FinancialTestKit.SellAsync(sender, parties, quantity: 3m, unitPrice: 50m,
            PaymentType.Credit, paidAmount: 0m, customerId: parties.CustomerId);

        var entry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.SalesInvoice, sale.Id);
        Assert.NotNull(entry);
        Assert.Equal(150m, FinancialTestKit.DebitOn(entry!, defaults.ReceivableId));
        Assert.Equal(150m, FinancialTestKit.CreditOn(entry!, defaults.RevenueId));
        Assert.Equal(30m, FinancialTestKit.DebitOn(entry!, defaults.CogsId));
        Assert.Equal(30m, FinancialTestKit.CreditOn(entry!, defaults.InventoryId));
        Assert.Equal(0m, FinancialTestKit.DebitOn(entry!, defaults.CashId));

        var receivableLines = entry!.Lines.Where(l => l.AccountId == defaults.ReceivableId).ToList();
        Assert.Single(receivableLines);
        Assert.Equal(parties.CustomerId, receivableLines[0].CustomerId);
        Assert.Null(receivableLines[0].SupplierId);
    }

    [Fact]
    public async Task PartiallyPaidSale_SplitsCashAndReceivableIntoBalancedLegs()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-SALE-PART"));

        var sale = await FinancialTestKit.SellAsync(sender, parties, quantity: 1m, unitPrice: 200m,
            PaymentType.Credit, paidAmount: 50m, customerId: parties.CustomerId);

        var entry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.SalesInvoice, sale.Id);
        Assert.NotNull(entry);
        Assert.Equal(50m, FinancialTestKit.DebitOn(entry!, defaults.CashId));
        Assert.Equal(150m, FinancialTestKit.DebitOn(entry!, defaults.ReceivableId));
        Assert.Equal(200m, FinancialTestKit.CreditOn(entry!, defaults.RevenueId));
        Assert.True(entry!.IsBalanced);
        Assert.Equal(5, entry.Lines.Count);
        Assert.Equal(150m, sale.RemainingAmount);
    }

    [Fact]
    public async Task PurchaseInvoice_PostsInventoryDebitAndCashPayableSplit()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-PUR"));

        var purchase = await FinancialTestKit.PurchaseAsync(sender, parties, quantity: 5m, unitCost: 10m, paidAmount: 20m);

        var entry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.PurchaseInvoice, purchase.Id);
        Assert.NotNull(entry);
        Assert.True(entry!.IsPosted);
        Assert.True(entry.IsBalanced);
        Assert.Equal(JournalType.Purchases, entry.JournalType);

        Assert.Equal(50m, FinancialTestKit.DebitOn(entry, defaults.InventoryId));
        Assert.Equal(20m, FinancialTestKit.CreditOn(entry, defaults.CashId));
        Assert.Equal(30m, FinancialTestKit.CreditOn(entry, defaults.PayableId));

        var payableLines = entry.Lines.Where(l => l.AccountId == defaults.PayableId).ToList();
        Assert.Single(payableLines);
        Assert.Equal(parties.SupplierId, payableLines[0].SupplierId);

        var stock = await FinancialTestKit.StockAsync(scope, parties.ItemId, parties.WarehouseId);
        Assert.Equal(parties.OpeningQuantity + 5m, stock);
    }

    [Fact]
    public async Task PurchaseReturn_DebitsPayableAndCreditsInventory()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-PUR-RET"));

        var purchase = await FinancialTestKit.PurchaseAsync(sender, parties, quantity: 5m, unitCost: 10m, paidAmount: 0m);

        var returned = await sender.Send(new CreatePurchaseReturnCommand(
            purchase.Id,
            parties.WarehouseId,
            "مردود شراء",
            [new PurchaseReturnLineRequest(purchase.Items[0].Id, 2m)]));
        Assert.True(returned.IsSuccess, returned.Error);

        var entry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.PurchaseReturn, returned.Value!.Id);
        Assert.NotNull(entry);
        Assert.True(entry!.IsBalanced);
        Assert.Equal(20m, FinancialTestKit.DebitOn(entry, defaults.PayableId));
        Assert.Equal(20m, FinancialTestKit.CreditOn(entry, defaults.InventoryId));
        Assert.Equal(parties.SupplierId, entry.Lines.Single(l => l.AccountId == defaults.PayableId).SupplierId);

        var stock = await FinancialTestKit.StockAsync(scope, parties.ItemId, parties.WarehouseId);
        Assert.Equal(parties.OpeningQuantity + 3m, stock);
    }

    [Fact]
    public async Task PurchaseReturn_OnPartiallyPaidPurchase_SplitsRefundBetweenCashAndPayable()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-PUR-RET-CASH"));

        // شراء 5 بـ 10 = 50 دُفع منها 20 نقداً.
        var purchase = await FinancialTestKit.PurchaseAsync(sender, parties, quantity: 5m, unitCost: 10m,
            paidAmount: 20m, paymentType: PaymentType.Cash);
        var cashAfterPurchase = await FinancialTestKit.AccountNetAsync(scope, defaults.CashId);

        var first = await sender.Send(new CreatePurchaseReturnCommand(
            purchase.Id, parties.WarehouseId, "مردود جزئي",
            [new PurchaseReturnLineRequest(purchase.Items[0].Id, 3m)]));
        Assert.True(first.IsSuccess, first.Error);

        var firstEntry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.PurchaseReturn, first.Value!.Id);
        Assert.NotNull(firstEntry);
        Assert.True(firstEntry!.IsBalanced);
        Assert.Equal(30m, FinancialTestKit.CreditOn(firstEntry, defaults.InventoryId));
        Assert.Equal(20m, FinancialTestKit.DebitOn(firstEntry, defaults.CashId));
        Assert.Equal(10m, FinancialTestKit.DebitOn(firstEntry, defaults.PayableId));
        Assert.Equal(parties.SupplierId, firstEntry.Lines.Single(l => l.AccountId == defaults.PayableId).SupplierId);
        Assert.Equal(cashAfterPurchase + 20m, await FinancialTestKit.AccountNetAsync(scope, defaults.CashId));

        // المردود الثاني يستنفد الباقٍ من الفاتورة (20) بعد نفاد المدفوع نقداً → كله على ذمم الموردين.
        var second = await sender.Send(new CreatePurchaseReturnCommand(
            purchase.Id, parties.WarehouseId, "مردود باقي",
            [new PurchaseReturnLineRequest(purchase.Items[0].Id, 2m)]));
        Assert.True(second.IsSuccess, second.Error);

        var secondEntry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.PurchaseReturn, second.Value!.Id);
        Assert.NotNull(secondEntry);
        Assert.True(secondEntry!.IsBalanced);
        Assert.Equal(20m, FinancialTestKit.CreditOn(secondEntry, defaults.InventoryId));
        Assert.Equal(0m, FinancialTestKit.DebitOn(secondEntry, defaults.CashId));
        Assert.Equal(20m, FinancialTestKit.DebitOn(secondEntry, defaults.PayableId));
        Assert.Equal(cashAfterPurchase + 20m, await FinancialTestKit.AccountNetAsync(scope, defaults.CashId));
    }

    [Fact]
    public async Task SalesReturn_DebitsRevenueCreditsReceivableAndReversesCogs()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-SALE-RET"));

        var sale = await FinancialTestKit.SellAsync(sender, parties, quantity: 2m, unitPrice: 100m,
            PaymentType.Credit, paidAmount: 0m, customerId: parties.CustomerId);

        var returned = await sender.Send(new CreateSalesReturnCommand(
            sale.Id,
            parties.WarehouseId,
            "مردود بيع",
            [new SalesReturnLineRequest(sale.Items[0].Id, 1m)], Reason: "مرتجع اختبار"));
        Assert.True(returned.IsSuccess, returned.Error);

        var entry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.SalesReturn, returned.Value!.Id);
        Assert.NotNull(entry);
        Assert.True(entry!.IsBalanced);
        Assert.Equal(100m, FinancialTestKit.DebitOn(entry, defaults.RevenueId));
        Assert.Equal(100m, FinancialTestKit.CreditOn(entry, defaults.ReceivableId));
        Assert.Equal(10m, FinancialTestKit.DebitOn(entry, defaults.InventoryId));
        Assert.Equal(10m, FinancialTestKit.CreditOn(entry, defaults.CogsId));
        Assert.Equal(parties.CustomerId, entry.Lines.Single(l => l.AccountId == defaults.ReceivableId).CustomerId);

        var stock = await FinancialTestKit.StockAsync(scope, parties.ItemId, parties.WarehouseId);
        Assert.Equal(parties.OpeningQuantity - 1m, stock);
    }

    [Fact]
    public async Task CustomerPayment_DebitsCashAndCreditsReceivableWithCustomerAxis()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-CUSPAY"));

        var payment = await sender.Send(new CreateCustomerPaymentCommand(
            parties.CustomerId,
            DateTime.Today,
            60m,
            PaymentMethod.Cash,
            CustomerPaymentAllocationMode.OnAccount,
            CashierShiftId: null,
            Notes: "سداد جزئي"));
        Assert.True(payment.IsSuccess, payment.Error);

        var entry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.CustomerPayment, payment.Value!.Id);
        Assert.NotNull(entry);
        Assert.True(entry!.IsBalanced);
        Assert.Equal(JournalType.CashReceipts, entry.JournalType);
        Assert.Equal(60m, FinancialTestKit.DebitOn(entry, defaults.CashId));
        Assert.Equal(60m, FinancialTestKit.CreditOn(entry, defaults.ReceivableId));
        Assert.Equal(parties.CustomerId, entry.Lines.Single(l => l.AccountId == defaults.ReceivableId).CustomerId);
    }

    [Fact]
    public async Task SupplierPayment_DebitsPayableWithSupplierAxisAndCreditsCash()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-SUPPAY"));

        var payment = await sender.Send(new CreateSupplierPaymentCommand(
            parties.SupplierId,
            DateTime.Today,
            40m,
            PaymentMethod.Cash,
            SupplierPaymentAllocationMode.OnAccount,
            Notes: "سداد مورد"));
        Assert.True(payment.IsSuccess, payment.Error);

        var entry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.SupplierPayment, payment.Value!.Id);
        Assert.NotNull(entry);
        Assert.True(entry!.IsBalanced);
        Assert.Equal(JournalType.CashPayments, entry.JournalType);
        Assert.Equal(40m, FinancialTestKit.DebitOn(entry, defaults.PayableId));
        Assert.Equal(40m, FinancialTestKit.CreditOn(entry, defaults.CashId));
        Assert.Equal(parties.SupplierId, entry.Lines.Single(l => l.AccountId == defaults.PayableId).SupplierId);
    }

    [Fact]
    public async Task Expense_DebitsExpenseAccountAndCreditsCash()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var expenseTypes = scope.ServiceProvider.GetRequiredService<IRepository<ExpenseType>>();
        var expenseType = await expenseTypes.Query().AsNoTracking().FirstAsync(t => t.Name == "إيجار");

        var expense = await sender.Send(new CreateExpenseCommand(
            expenseType.Id,
            DateTime.Today,
            75m,
            "إيجار شهر",
            "REC-75",
            CashierShiftId: null,
            CreatedByUserId: null));
        Assert.True(expense.IsSuccess, expense.Error);

        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var entry = await entries.Query().AsNoTracking()
            .Include(e => e.Lines)
            .SingleAsync(e => e.SourceType == PostingSourceType.Expense && e.SourceNumber == "REC-75");

        Assert.True(entry.IsBalanced);
        Assert.Equal(JournalType.Expense, entry.JournalType);
        Assert.Equal(75m, FinancialTestKit.DebitOn(entry, expenseType.AccountId ?? defaults.ExpenseId));
        Assert.Equal(75m, FinancialTestKit.CreditOn(entry, defaults.CashId));
    }

    [Fact]
    public async Task InventoryAdjustment_Positive_DebitsInventoryAndCreditsCogs()
    {
        var entry = await AdjustmentAsync(StockMovementType.PositiveAdjustment, quantity: 4m);

        var defaults = entry.defaults;
        var journal = entry.entry;
        Assert.True(journal.IsBalanced);
        Assert.Equal(40m, FinancialTestKit.DebitOn(journal, defaults.InventoryId));
        Assert.Equal(40m, FinancialTestKit.CreditOn(journal, defaults.CogsId));
    }

    [Fact]
    public async Task InventoryAdjustment_Negative_DebitsCogsAndCreditsInventory()
    {
        var entry = await AdjustmentAsync(StockMovementType.NegativeAdjustment, quantity: 3m);

        var defaults = entry.defaults;
        var journal = entry.entry;
        Assert.True(journal.IsBalanced);
        Assert.Equal(30m, FinancialTestKit.DebitOn(journal, defaults.CogsId));
        Assert.Equal(30m, FinancialTestKit.CreditOn(journal, defaults.InventoryId));
    }

    [Fact]
    public async Task InventoryAdjustment_Wastage_DebitsWriteOffAndCreditsInventory()
    {
        var entry = await AdjustmentAsync(StockMovementType.Wastage, quantity: 2m);

        var defaults = entry.defaults;
        var journal = entry.entry;
        Assert.True(journal.IsBalanced);
        Assert.Equal(20m, FinancialTestKit.DebitOn(journal, defaults.WriteOffId));
        Assert.Equal(20m, FinancialTestKit.CreditOn(journal, defaults.InventoryId));
    }

    [Fact]
    public async Task InstallmentPayment_DebitsCashAndCreditsReceivable()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-INST"));

        var sale = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            parties.CustomerId,
            parties.WarehouseId,
            PaymentType.Installment,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 0m,
            InstallmentCount: 2,
            DownPayment: 0m,
            Notes: "بيع بالتقسيط",
            Items: [new SalesLineRequest(parties.ItemId, parties.ItemUnitId, 1m, 100m, 100m, 0m)]));
        Assert.True(sale.IsSuccess, sale.Error);

        var planResult = await sender.Send(new GetInstallmentPlanQuery(SalesInvoiceId: sale.Value!.Id));
        Assert.True(planResult.IsSuccess, planResult.Error);

        var paid = await sender.Send(new RecordInstallmentPaymentCommand(
            planResult.Value!.Id,
            Sequence: 1,
            Amount: 50m));
        Assert.True(paid.IsSuccess, paid.Error);

        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var entry = await entries.Query().AsNoTracking()
            .Include(e => e.Lines)
            .Where(e => e.SourceType == PostingSourceType.CustomerPayment && e.Description != null && e.Description.Contains("سداد قسط"))
            .OrderByDescending(e => e.CreatedAt)
            .FirstAsync();

        Assert.True(entry.IsBalanced);
        Assert.Equal(50m, FinancialTestKit.DebitOn(entry, defaults.CashId));
        Assert.Equal(50m, FinancialTestKit.CreditOn(entry, defaults.ReceivableId));
        Assert.Equal(parties.CustomerId, entry.Lines.Single(l => l.AccountId == defaults.ReceivableId).CustomerId);
    }

    [Fact]
    public async Task OpeningBalance_PostsBalancedEquityEntry()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var cashId = await FinancialTestKit.AccountIdAsync(scope, "1001");
        var capitalId = await FinancialTestKit.AccountIdAsync(scope, "3001");

        var posted = await sender.Send(new PostOpeningBalanceCommand(
            DateTime.Today,
            "رصيد افتتاحي للاختبار المالي",
            CreatedByUserId: null,
            Lines:
            [
                new JournalEntryLineRequest(cashId, Debit: 1000m, Credit: 0m, "نقدية افتتاحية"),
                new JournalEntryLineRequest(capitalId, Debit: 0m, Credit: 1000m, "رأس مال"),
            ]));
        Assert.True(posted.IsSuccess, posted.Error);

        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var entry = await entries.Query().AsNoTracking()
            .Include(e => e.Lines)
            .SingleAsync(e => e.Id == posted.Value);

        Assert.True(entry.IsPosted);
        Assert.True(entry.IsBalanced);
        Assert.Equal(JournalType.OpeningBalance, entry.JournalType);
        Assert.Equal(PostingSourceType.OpeningBalance, entry.SourceType);
        Assert.Equal(1000m, FinancialTestKit.DebitOn(entry, cashId));
        Assert.Equal(1000m, FinancialTestKit.CreditOn(entry, capitalId));
    }

    [Fact]
    public async Task ManualJournalEntry_PostsExactLegsWithJeNumberPrefix()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var cashId = await FinancialTestKit.AccountIdAsync(scope, "1001");
        var revenueId = await FinancialTestKit.AccountIdAsync(scope, "4001");

        var created = await sender.Send(new CreateJournalEntryCommand(
            DateTime.Today,
            "قيد يدوي للاختبار المالي",
            CreatedByUserId: null,
            Lines:
            [
                new JournalEntryLineRequest(cashId, Debit: 300m, Credit: 0m, "مدين"),
                new JournalEntryLineRequest(revenueId, Debit: 0m, Credit: 300m, "دائن"),
            ]));
        Assert.True(created.IsSuccess, created.Error);
        Assert.StartsWith("JE-", created.Value!.Number);
        Assert.Equal(300m, created.Value.DebitTotal);
        Assert.Equal(300m, created.Value.CreditTotal);

        var entry = await FinancialTestKit.EntryByNumberAsync(scope, created.Value.Number);
        Assert.NotNull(entry);
        Assert.True(entry!.IsPosted);
        Assert.True(entry.IsBalanced);
        Assert.Equal(300m, FinancialTestKit.DebitOn(entry, cashId));
        Assert.Equal(300m, FinancialTestKit.CreditOn(entry, revenueId));
    }

    [Fact]
    public async Task Reversal_SwapsEveryLegAndNetsToZeroAgainstOriginal()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var cashId = await FinancialTestKit.AccountIdAsync(scope, "1001");
        var revenueId = await FinancialTestKit.AccountIdAsync(scope, "4001");

        var created = await sender.Send(new CreateJournalEntryCommand(
            DateTime.Today,
            "قيد للاستبعاد",
            CreatedByUserId: null,
            Lines:
            [
                new JournalEntryLineRequest(cashId, Debit: 250m, Credit: 0m, null),
                new JournalEntryLineRequest(revenueId, Debit: 0m, Credit: 250m, null),
            ]));
        Assert.True(created.IsSuccess, created.Error);

        var reversed = await sender.Send(new ReverseJournalEntryCommand(created.Value!.Id, "اختبار العكس"));
        Assert.True(reversed.IsSuccess, reversed.Error);

        var original = await FinancialTestKit.EntryByNumberAsync(scope, created.Value.Number);
        Assert.True(original!.IsReversed);
        Assert.Equal(reversed.Value, original.ReversalEntryId);

        var reversal = await FinancialTestKit.EntryAsync(scope, PostingSourceType.Reversal, created.Value.Id);
        Assert.NotNull(reversal);
        Assert.True(reversal!.IsBalanced);
        Assert.Equal(0m, FinancialTestKit.NetOn(original, cashId) + FinancialTestKit.NetOn(reversal, cashId));
        Assert.Equal(0m, FinancialTestKit.NetOn(original, revenueId) + FinancialTestKit.NetOn(reversal, revenueId));
        Assert.Equal(250m, FinancialTestKit.CreditOn(reversal, cashId));
        Assert.Equal(250m, FinancialTestKit.DebitOn(reversal, revenueId));
    }

    private async Task<(JournalEntry entry, AccountDefaults defaults)> AdjustmentAsync(
        StockMovementType type,
        decimal quantity)
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("ITM-ADJ"));

        var adjustment = await sender.Send(new CreateInventoryAdjustmentCommand(
            parties.WarehouseId,
            DateTime.Today,
            type,
            "تسوية اختبار",
            [new InventoryAdjustmentLineRequest(parties.ItemId, quantity)]));
        Assert.True(adjustment.IsSuccess, adjustment.Error);

        var entry = await FinancialTestKit.EntryAsync(scope, PostingSourceType.StockAdjustment, adjustment.Value!.Id);
        Assert.NotNull(entry);
        return (entry!, defaults);
    }
}
