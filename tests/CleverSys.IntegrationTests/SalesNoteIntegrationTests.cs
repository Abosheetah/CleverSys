using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Periods;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.SalesNotes;
using CleverSys.Application.Features.Shifts;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class SalesNoteIntegrationTests(TestFixture fixture)
{
    private async Task<SalesInvoiceDto> PostInvoiceAsync(
        ISender sender,
        Guid warehouseId,
        Guid customerId,
        Guid itemId,
        Guid unitId,
        decimal unitPrice,
        decimal paidAmount = 0m)
    {
        await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 0m));

        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: customerId,
            warehouseId,
            PaymentType.Credit,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: paidAmount,
            InstallmentCount: null,
            DownPayment: null,
            Notes: null,
            Items:
            [
                new SalesLineRequest(itemId, unitId, Quantity: 1m, DefaultPrice: unitPrice, FinalPrice: unitPrice, DiscountAmount: 0m),
                new SalesLineRequest(itemId, unitId, Quantity: 1m, DefaultPrice: unitPrice, FinalPrice: unitPrice, DiscountAmount: 0m),
            ]));

        Assert.True(sold.IsSuccess, sold.Error);

        var detail = await sender.Send(new GetSalesInvoiceQuery(sold.Value!.Id));
        Assert.True(detail.IsSuccess, detail.Error);
        return detail.Value!;
    }

    [Fact]
    public async Task DebitNote_OnInvoice_IncreasesBalance_AndPostsJournal()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();
        var partnerLedger = scope.ServiceProvider.GetRequiredService<IPartnerLedgerService>();

        var (customerId, itemId, unitId, warehouseId) = await CreateCustomerAndItemAsync(scope, "DN1");
        var invoice = await PostInvoiceAsync(sender, warehouseId, customerId, itemId, unitId, 25m);

        var result = await sender.Send(new PostDebitNoteCommand(
            DateTime.Today,
            SalesInvoiceId: invoice.Id,
            CustomerId: null,
            ReasonForIssue: "رفع سعر لاحق",
            SubTotal: 20m,
            TaxRate: 0.1m));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(22m, result.Value!.Total);
        Assert.Equal(NoteStatus.Posted, result.Value.Status);
        Assert.Equal(NoteSettlementState.Open, result.Value.SettlementState);

        var detail = await sender.Send(new GetSalesInvoiceQuery(invoice.Id));
        Assert.True(detail.IsSuccess, detail.Error);
        Assert.Equal(22m, detail.Value!.DebitNoteAmount);
        Assert.Equal(50m + 22m, detail.Value.RemainingAmount);

        var receivable = await accounts.Query().FirstAsync(a => a.Code == "1003");
        var revenue = await accounts.Query().FirstAsync(a => a.Code == "4001");
        var tax = await accounts.Query().FirstAsync(a => a.Code == "2003");

        var movement = await (
            from e in scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>().Query()
            from l in e.Lines
            where e.SourceType == PostingSourceType.SalesDebitNote && e.SourceId == result.Value.Id
            select new { l.AccountId, l.Debit, l.Credit })
            .ToListAsync();

        Assert.Equal(3, movement.Count);
        Assert.Contains(movement, m => m.AccountId == receivable.Id && m.Debit == 22m);
        Assert.Contains(movement, m => m.AccountId == revenue.Id && m.Credit == 20m);
        Assert.Contains(movement, m => m.AccountId == tax.Id && m.Credit == 2m);

        var receivableLineCustomer = await (
            from e2 in scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>().Query()
            from l2 in e2.Lines
            where e2.SourceType == PostingSourceType.SalesDebitNote && e2.SourceId == result.Value.Id && l2.AccountId == receivable.Id
            select l2.CustomerId).SingleOrDefaultAsync();
        Assert.Equal(customerId, receivableLineCustomer);

        var derived = await partnerLedger.GetCustomerLedgerAsync(customerId, DateTime.MinValue, DateTime.MaxValue);
        Assert.True(derived.IsSuccess, derived.Error);
        var entries = derived.Value!.Entries;
        Assert.Equal(2, entries.Count);
        var noteEntry = entries.Single(e => e.EntryType == LedgerEntryType.DebitNote);
        Assert.Equal(22m, noteEntry.Debit);
        Assert.Equal(72m, noteEntry.RunningBalance);
        Assert.Equal(50m, entries.Single(e => e.EntryType == LedgerEntryType.Invoice).RunningBalance);
    }

    [Fact]
    public async Task DebitNote_CollectedInCash_SettlesAndDoesNotTouchInvoice()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();
        var posting = scope.ServiceProvider.GetRequiredService<ISalesNotePostingService>();

        var (customerId, itemId, unitId, warehouseId) = await CreateCustomerAndItemAsync(scope, "DN2");
        var invoice = await PostInvoiceAsync(sender, warehouseId, customerId, itemId, unitId, 25m);

        var cash = await accounts.Query().FirstAsync(a => a.Code == "1001");
        var before = await posting.GetCashBalanceAsync(cash.Id);

        var result = await sender.Send(new PostDebitNoteCommand(
            DateTime.Today,
            SalesInvoiceId: invoice.Id,
            CustomerId: null,
            ReasonForIssue: "رسوم إضافية تحصّل نقداً",
            SubTotal: 30m,
            TaxRate: 0m,
            CollectInCash: true,
            CashAccountId: cash.Id));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(NoteSettlementState.Settled, result.Value!.SettlementState);
        Assert.NotNull(result.Value.SettlementJournalEntryId);

        var after = await posting.GetCashBalanceAsync(cash.Id);
        Assert.True(after.IsSuccess, after.Error);
        Assert.Equal(before.Value + 30m, after.Value);

        var detail = await sender.Send(new GetSalesInvoiceQuery(invoice.Id));
        Assert.True(detail.IsSuccess, detail.Error);
        Assert.Equal(0m, detail.Value!.DebitNoteAmount);
        Assert.Equal(50m, detail.Value.RemainingAmount);
    }

    [Fact]
    public async Task CreditNote_OnInvoice_ReducesBalance_AndPostsJournal()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();

        var (customerId, itemId, unitId, warehouseId) = await CreateCustomerAndItemAsync(scope, "CN1");
        var invoice = await PostInvoiceAsync(sender, warehouseId, customerId, itemId, unitId, 25m);

        var result = await sender.Send(new PostCreditNoteCommand(
            DateTime.Today,
            SalesInvoiceId: invoice.Id,
            SalesReturnId: null,
            CustomerId: null,
            ReasonForIssue: "مسموح تجاري",
            SubTotal: 30m,
            TaxRate: 0.1m));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(33m, result.Value!.Total);
        Assert.Equal(NoteStatus.Posted, result.Value.Status);

        var detail = await sender.Send(new GetSalesInvoiceQuery(invoice.Id));
        Assert.True(detail.IsSuccess, detail.Error);
        Assert.Equal(33m, detail.Value!.CreditNoteAmount);
        Assert.Equal(50m - 33m, detail.Value.RemainingAmount);

        var salesReturns = await accounts.Query().FirstAsync(a => a.Code == "4004");
        var receivable = await accounts.Query().FirstAsync(a => a.Code == "1003");
        var tax = await accounts.Query().FirstAsync(a => a.Code == "2003");

        var movement = await (
            from e in scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>().Query()
            from l in e.Lines
            where e.SourceType == PostingSourceType.SalesCreditNote && e.SourceId == result.Value.Id
            select new { l.AccountId, l.Debit, l.Credit })
            .ToListAsync();

        Assert.Equal(3, movement.Count);
        Assert.Contains(movement, m => m.AccountId == salesReturns.Id && m.Debit == 30m);
        Assert.Contains(movement, m => m.AccountId == receivable.Id && m.Credit == 33m);
        Assert.Contains(movement, m => m.AccountId == tax.Id && m.Debit == 3m);
    }

    [Fact]
    public async Task CreditNote_Refund_RequiresTreasuryBalance()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();
        var posting = scope.ServiceProvider.GetRequiredService<ISalesNotePostingService>();

        var (customerId, itemId, unitId, warehouseId) = await CreateCustomerAndItemAsync(scope, "CR");
        var invoice = await PostInvoiceAsync(sender, warehouseId, customerId, itemId, unitId, 25m, paidAmount: 50m);

        var bank = await accounts.Query().FirstAsync(a => a.Code == "1002");

        var failed = await sender.Send(new PostCreditNoteCommand(
            DateTime.Today,
            SalesInvoiceId: invoice.Id,
            SalesReturnId: null,
            CustomerId: null,
            ReasonForIssue: "إرجاع مالي",
            SubTotal: 20m,
            TaxRate: 0m,
            RefundInCash: true,
            CashAccountId: bank.Id));

        Assert.False(failed.IsSuccess);
        Assert.Contains("رصيد", failed.Error);

        var collect = await sender.Send(new PostDebitNoteCommand(
            DateTime.Today,
            SalesInvoiceId: null,
            CustomerId: customerId,
            ReasonForIssue: "إيداع عبر البنك",
            SubTotal: 30m,
            TaxRate: 0m,
            CollectInCash: true,
            CashAccountId: bank.Id));
        Assert.True(collect.IsSuccess, collect.Error);
        Assert.Equal(NoteSettlementState.Settled, collect.Value!.SettlementState);

        var fundedBalance = await posting.GetCashBalanceAsync(bank.Id);
        Assert.True(fundedBalance.IsSuccess, fundedBalance.Error);
        Assert.Equal(30m, fundedBalance.Value);

        var success = await sender.Send(new PostCreditNoteCommand(
            DateTime.Today,
            SalesInvoiceId: invoice.Id,
            SalesReturnId: null,
            CustomerId: null,
            ReasonForIssue: "إرجاع مالي",
            SubTotal: 20m,
            TaxRate: 0m,
            RefundInCash: true,
            CashAccountId: bank.Id));

        Assert.True(success.IsSuccess, success.Error);
        Assert.Equal(NoteSettlementState.Settled, success.Value!.SettlementState);

        var balance = await posting.GetCashBalanceAsync(bank.Id);
        Assert.True(balance.IsSuccess, balance.Error);
        Assert.Equal(10m, balance.Value);

        var detail = await sender.Send(new GetSalesInvoiceQuery(invoice.Id));
        Assert.True(detail.IsSuccess, detail.Error);
        Assert.Equal(0m, detail.Value!.CreditNoteAmount);
        Assert.Equal(0m, detail.Value.RemainingAmount);
    }

    [Fact]
    public async Task CreditNote_OverCrediting_ShouldFail()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var (customerId, itemId, unitId, warehouseId) = await CreateCustomerAndItemAsync(scope, "OV");
        var invoice = await PostInvoiceAsync(sender, warehouseId, customerId, itemId, unitId, 25m);

        var result = await sender.Send(new PostCreditNoteCommand(
            DateTime.Today,
            SalesInvoiceId: invoice.Id,
            SalesReturnId: null,
            CustomerId: null,
            ReasonForIssue: "مسموح كبير",
            SubTotal: 51m,
            TaxRate: 0m));

        Assert.False(result.IsSuccess);
        Assert.Contains("يتجاوز", result.Error);
    }

    [Fact]
    public async Task DebitNote_Standalone_RequiresAdminRole()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var currentUser = scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();

        var customer = Customer.Create(CustomerType.Retail, "CUS-ADM", "عميل الأدمن", "عميل الأدمن");
        customers.Add(customer);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        currentUser.SetSession(fixture.AdminUserId, "cashier", UserRole.Cashier);

        var blocked = await sender.Send(new PostDebitNoteCommand(
            DateTime.Today, SalesInvoiceId: null, CustomerId: customer.Id,
            ReasonForIssue: "مستقل", SubTotal: 10m));
        Assert.False(blocked.IsSuccess);
        Assert.Contains("للأدمن", blocked.Error);

        currentUser.SetSession(fixture.AdminUserId, "admin", UserRole.Admin, long.MaxValue);
        var allowed = await sender.Send(new PostDebitNoteCommand(
            DateTime.Today, SalesInvoiceId: null, CustomerId: customer.Id,
            ReasonForIssue: "مستقل", SubTotal: 10m));
        Assert.True(allowed.IsSuccess, allowed.Error);
    }

    [Fact]
    public async Task ReverseDebitNote_CreatesCounterCreditNote()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var partnerLedger = scope.ServiceProvider.GetRequiredService<IPartnerLedgerService>();

        var (customerId, itemId, unitId, warehouseId) = await CreateCustomerAndItemAsync(scope, "REV");
        var invoice = await PostInvoiceAsync(sender, warehouseId, customerId, itemId, unitId, 25m);

        var debit = await sender.Send(new PostDebitNoteCommand(
            DateTime.Today,
            SalesInvoiceId: invoice.Id,
            CustomerId: null,
            ReasonForIssue: "رفع سعر",
            SubTotal: 20m,
            TaxRate: 0m));

        Assert.True(debit.IsSuccess, debit.Error);

        var reverse = await sender.Send(new ReverseDebitNoteCommand(debit.Value!.Id, Reason: "خطأ في الإصدار"));
        Assert.True(reverse.IsSuccess, reverse.Error);
        Assert.Equal(20m, reverse.Value!.Total);

        var detail = await sender.Send(new GetSalesInvoiceQuery(invoice.Id));
        Assert.True(detail.IsSuccess, detail.Error);
        Assert.Equal(20m, detail.Value!.DebitNoteAmount);
        Assert.Equal(20m, detail.Value.CreditNoteAmount);
        Assert.Equal(50m, detail.Value.RemainingAmount);

        var derived = await partnerLedger.GetCustomerLedgerAsync(customerId, DateTime.MinValue, DateTime.MaxValue);
        Assert.True(derived.IsSuccess, derived.Error);
        var entries = derived.Value!.Entries;
        Assert.Equal(3, entries.Count);
        Assert.Equal(50m, entries.Single(e => e.EntryType == LedgerEntryType.Invoice).RunningBalance);
        Assert.Equal(70m, entries.Single(e => e.EntryType == LedgerEntryType.DebitNote).RunningBalance);
        Assert.Equal(50m, entries.Single(e => e.EntryType == LedgerEntryType.CreditNote).RunningBalance);
    }

    [Fact]
    public async Task AccountingPeriod_Closed_BlocksNotePostingBeforeThreshold()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var (customerId, itemId, unitId, warehouseId) = await CreateCustomerAndItemAsync(scope, "PER");
        var invoice = await PostInvoiceAsync(sender, warehouseId, customerId, itemId, unitId, 25m);

        var update = await sender.Send(new UpdateAccountingPeriodCommand(DateTime.Today));
        Assert.True(update.IsSuccess, update.Error);

        var blocked = await sender.Send(new PostDebitNoteCommand(
            DateTime.Today.AddDays(-2),
            SalesInvoiceId: invoice.Id,
            CustomerId: null,
            ReasonForIssue: "متأخر",
            SubTotal: 10m));

        Assert.False(blocked.IsSuccess);
        Assert.Contains("مُقفلة", blocked.Error);

        var allowed = await sender.Send(new PostDebitNoteCommand(
            DateTime.Today.AddDays(1),
            SalesInvoiceId: invoice.Id,
            CustomerId: null,
            ReasonForIssue: "لاحق",
            SubTotal: 10m));

        Assert.True(allowed.IsSuccess, allowed.Error);

        var reset = await sender.Send(new UpdateAccountingPeriodCommand(null));
        Assert.True(reset.IsSuccess, reset.Error);
    }

    private static async Task<(Guid CustomerId, Guid ItemId, Guid UnitId, Guid WarehouseId)> CreateCustomerAndItemAsync(IServiceScope scope, string suffix)
    {
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, $"CUS-{suffix}", "عميل الاختبار", "عميل الاختبار");
        customers.Add(customer);

        var item = Item.Create($"ITM-{suffix}", $"صنف {suffix}", 10m, 20m);
        item.AddUnit(piece.Id, 1, 10m, 20m);
        item.AddStock(warehouse.Id, openingQuantity: 100m, dangerQuantity: 0m);
        items.Add(item);

        await unitOfWork.SaveChangesAsync();

        return (customer.Id, item.Id, item.Units.First().Id, warehouse.Id);
    }
}