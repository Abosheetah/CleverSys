using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Application.Features.Accounts;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Expenses;
using CleverSys.Application.Features.Periods;
using CleverSys.Application.Features.Purchases;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.SalesNotes;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests.FinancialIntegrity;

/// <summary>
/// حراسات الترحيل: منع التكرار، الفترات المحاسبية المُقفلة، رفض القيود غير المتزنة،
/// وسلامة العمليات الفاشلة (لا قيد ولا مستند متبقٍّ بعد الفشل).
/// </summary>
[Collection("db")]
public sealed class PostingGuardTests(TestFixture fixture)
{
    [Fact]
    public async Task FailedSale_InsufficientStock_LeavesNoInvoiceAndNoJournalEntry()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("GRD-FAIL"));
        var invoicesBefore = await CountAsync<SalesInvoice>(scope);
        var entriesBefore = await FinancialTestKit.JournalCountAsync(scope);

        var failed = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            parties.CustomerId,
            parties.WarehouseId,
            PaymentType.Credit,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 0m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: null,
            Items: [new SalesLineRequest(parties.ItemId, parties.ItemUnitId, 5000m, 100m, 100m, 0m)]));

        Assert.False(failed.IsSuccess);
        Assert.NotNull(failed.Error);
        Assert.Equal(invoicesBefore, await CountAsync<SalesInvoice>(scope));
        Assert.Equal(entriesBefore, await FinancialTestKit.JournalCountAsync(scope));
        Assert.Equal(parties.OpeningQuantity, await FinancialTestKit.StockAsync(scope, parties.ItemId, parties.WarehouseId));
    }

    [Fact]
    public async Task SalesReturn_BeyondSoldQuantity_IsRejectedWithoutNewJournalEntry()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("GRD-RET"));

        var sale = await FinancialTestKit.SellAsync(sender, parties, quantity: 2m, unitPrice: 60m,
            PaymentType.Credit, paidAmount: 0m, customerId: parties.CustomerId);
        var entriesBefore = await FinancialTestKit.JournalCountAsync(scope);

        var rejected = await sender.Send(new CreateSalesReturnCommand(
            sale.Id,
            parties.WarehouseId,
            null,
            [new SalesReturnLineRequest(sale.Items[0].Id, 5m)], Reason: "مرتجع اختبار"));

        Assert.False(rejected.IsSuccess);
        Assert.Contains("تتجاوز", rejected.Error);
        Assert.Equal(entriesBefore, await FinancialTestKit.JournalCountAsync(scope));
    }

    [Fact]
    public async Task CustomerPayment_ExceedingInvoiceBalance_IsRejectedWithoutJournalEntry()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("GRD-OVER"));

        var sale = await FinancialTestKit.SellAsync(sender, parties, quantity: 1m, unitPrice: 100m,
            PaymentType.Credit, paidAmount: 0m, customerId: parties.CustomerId);
        var entriesBefore = await FinancialTestKit.JournalCountAsync(scope);

        var rejected = await sender.Send(new CreateCustomerPaymentCommand(
            parties.CustomerId,
            DateTime.Today,
            250m,
            PaymentMethod.Cash,
            CustomerPaymentAllocationMode.OnInvoice,
            CashierShiftId: null,
            Notes: null,
            Allocations: [new CreatePaymentAllocationRequest(sale.Id, 250m)]));

        Assert.False(rejected.IsSuccess);
        Assert.NotNull(rejected.Error);
        Assert.Equal(entriesBefore, await FinancialTestKit.JournalCountAsync(scope));
    }

    [Fact]
    public async Task UnbalancedManualEntry_IsRejectedAndPersistsNothing()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var cashId = await FinancialTestKit.AccountIdAsync(scope, "1001");
        var revenueId = await FinancialTestKit.AccountIdAsync(scope, "4001");
        var entriesBefore = await FinancialTestKit.JournalCountAsync(scope);

        var rejected = await sender.Send(new CreateJournalEntryCommand(
            DateTime.Today,
            "قيد غير متزن",
            CreatedByUserId: null,
            Lines:
            [
                new JournalEntryLineRequest(cashId, Debit: 100m, Credit: 0m, null),
                new JournalEntryLineRequest(revenueId, Debit: 0m, Credit: 90m, null),
            ]));

        Assert.False(rejected.IsSuccess);
        Assert.NotNull(rejected.Error);
        Assert.Equal(entriesBefore, await FinancialTestKit.JournalCountAsync(scope));
    }

    [Fact]
    public async Task ClosedPeriod_BlocksPurchaseExpensePaymentAndManualEntry()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("GRD-PER"));
        var cashId = await FinancialTestKit.AccountIdAsync(scope, "1001");
        var revenueId = await FinancialTestKit.AccountIdAsync(scope, "4001");
        var expenseTypes = scope.ServiceProvider.GetRequiredService<IRepository<ExpenseType>>();
        var expenseType = await expenseTypes.Query().AsNoTracking().FirstAsync(t => t.Name == "إيجار");

        var closedThrough = DateTime.Today.AddDays(-1);
        var update = await sender.Send(new UpdateAccountingPeriodCommand(closedThrough));
        Assert.True(update.IsSuccess, update.Error);

        try
        {
            var purchase = await sender.Send(new CreatePurchaseInvoiceCommand(
                closedThrough,
                parties.SupplierId,
                parties.WarehouseId,
                PaymentType.Credit,
                CreatedByUserId: null,
                PaidAmount: 0m,
                Notes: null,
                Items: [new PurchaseLineRequest(parties.ItemId, parties.ItemUnitId, 1m, 10m, 0m)]));
            Assert.False(purchase.IsSuccess);
            Assert.Contains("مُقفلة", purchase.Error);

            var expense = await sender.Send(new CreateExpenseCommand(
                expenseType.Id, closedThrough, 10m, "مصروف فترة مغلقة", "REC-CLOSED", null, null));
            Assert.False(expense.IsSuccess);
            Assert.Contains("مُقفلة", expense.Error);

            var payment = await sender.Send(new CreateCustomerPaymentCommand(
                parties.CustomerId, closedThrough, 10m, PaymentMethod.Cash,
                CustomerPaymentAllocationMode.OnAccount, CashierShiftId: null, Notes: null));
            Assert.False(payment.IsSuccess);
            Assert.Contains("مُقفلة", payment.Error);

            var manual = await sender.Send(new CreateJournalEntryCommand(
                closedThrough, "قيد فترة مغلقة", CreatedByUserId: null,
                Lines:
                [
                    new JournalEntryLineRequest(cashId, Debit: 10m, Credit: 0m, null),
                    new JournalEntryLineRequest(revenueId, Debit: 0m, Credit: 10m, null),
                ]));
            Assert.False(manual.IsSuccess);
            Assert.Contains("مُقفلة", manual.Error);
        }
        finally
        {
            var reset = await sender.Send(new UpdateAccountingPeriodCommand(null));
            Assert.True(reset.IsSuccess, reset.Error);
        }
    }

    [Fact]
    public async Task OpeningBalance_RepostedTwice_IsRejectedByIdempotencyGuard()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var cashId = await FinancialTestKit.AccountIdAsync(scope, "1001");
        var capitalId = await FinancialTestKit.AccountIdAsync(scope, "3001");

        List<JournalEntryLineRequest> Lines() =>
        [
            new JournalEntryLineRequest(cashId, Debit: 77m, Credit: 0m, "افتتاحية"),
            new JournalEntryLineRequest(capitalId, Debit: 0m, Credit: 77m, "رأس مال"),
        ];

        var first = await sender.Send(new PostOpeningBalanceCommand(
            DateTime.Today, "رصيد افتتاحي - مزدوج", CreatedByUserId: null, Lines()));
        Assert.True(first.IsSuccess, first.Error);

        var second = await sender.Send(new PostOpeningBalanceCommand(
            DateTime.Today, "رصيد افتتاحي - مزدوج", CreatedByUserId: null, Lines()));

        Assert.False(second.IsSuccess);
        Assert.NotNull(second.Error);

        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var count = await entries.Query().AsNoTracking()
            .CountAsync(e => e.SourceType == PostingSourceType.OpeningBalance
                             && e.Description == "رصيد افتتاحي - مزدوج");
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task DebitNoteIssuedOnCredit_ThenSettledInCash_MovesCashAndClearsCustomerBalance()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("GRD-DN"));

        var cashBefore = await FinancialTestKit.AccountNetAsync(scope, defaults.CashId);

        var note = await sender.Send(new PostDebitNoteCommand(
            NoteDate: DateTime.Today,
            SalesInvoiceId: null,
            CustomerId: parties.CustomerId,
            ReasonForIssue: "إشعار مدين للاختبار",
            SubTotal: 120m,
            TaxRate: 0m,
            CollectInCash: false));
        Assert.True(note.IsSuccess, note.Error);
        Assert.Equal(120m, note.Value!.Total);

        var settled = await sender.Send(new SettleDebitNoteCommand(note.Value.Id));
        Assert.True(settled.IsSuccess, settled.Error);

        Assert.Equal(cashBefore + 120m, await FinancialTestKit.AccountNetAsync(scope, defaults.CashId));
        Assert.Equal(0m, await FinancialTestKit.CustomerAxisNetAsync(scope, defaults.ReceivableId, parties.CustomerId));

        var balance = await sender.Send(new CleverSys.Application.Features.CustomerPayments.GetCustomerBalanceQuery(parties.CustomerId));
        Assert.True(balance.IsSuccess, balance.Error);
        Assert.Equal(0m, balance.Value!.TotalBalance);
    }

    [Fact]
    public async Task CreditNoteIssuedOnCredit_ThenRefundedInCash_MovesCashAndClearsCustomerBalance()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var defaults = await FinancialTestKit.DefaultsAsync(scope);
        var parties = await FinancialTestKit.CreatePartiesAsync(scope, FinancialTestKit.Tag("GRD-CN"));

        // تمويل الخزنة حتى يمر الرد النقدي التحقق المتاح.
        await FinancialTestKit.SellAsync(sender, parties, quantity: 5m, unitPrice: 100m,
            PaymentType.Cash, paidAmount: 500m, customerId: null);
        var cashBefore = await FinancialTestKit.AccountNetAsync(scope, defaults.CashId);

        var note = await sender.Send(new PostCreditNoteCommand(
            NoteDate: DateTime.Today,
            SalesInvoiceId: null,
            SalesReturnId: null,
            CustomerId: parties.CustomerId,
            ReasonForIssue: "إشعار دائن للاختبار",
            SubTotal: 90m,
            TaxRate: 0m,
            RefundInCash: false));
        Assert.True(note.IsSuccess, note.Error);
        Assert.Equal(90m, note.Value!.Total);

        var settled = await sender.Send(new SettleCreditNoteCommand(note.Value.Id));
        Assert.True(settled.IsSuccess, settled.Error);

        Assert.Equal(cashBefore - 90m, await FinancialTestKit.AccountNetAsync(scope, defaults.CashId));
        Assert.Equal(0m, await FinancialTestKit.CustomerAxisNetAsync(scope, defaults.ReceivableId, parties.CustomerId));
    }

    [Fact]
    public async Task Reversal_AppliedTwice_IsRejectedAndLedgerKeepsSingleReversal()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var cashId = await FinancialTestKit.AccountIdAsync(scope, "1001");
        var revenueId = await FinancialTestKit.AccountIdAsync(scope, "4001");

        var created = await sender.Send(new CreateJournalEntryCommand(
            DateTime.Today, "قيد يستبعد مرتين", CreatedByUserId: null,
            Lines:
            [
                new JournalEntryLineRequest(cashId, Debit: 15m, Credit: 0m, null),
                new JournalEntryLineRequest(revenueId, Debit: 0m, Credit: 15m, null),
            ]));
        Assert.True(created.IsSuccess, created.Error);

        var first = await sender.Send(new ReverseJournalEntryCommand(created.Value!.Id, "الأول"));
        Assert.True(first.IsSuccess, first.Error);

        var second = await sender.Send(new ReverseJournalEntryCommand(created.Value.Id, "الثاني"));
        Assert.False(second.IsSuccess);
        Assert.NotNull(second.Error);

        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var reversals = await entries.Query().AsNoTracking()
            .CountAsync(e => e.SourceType == PostingSourceType.Reversal && e.SourceId == created.Value.Id);
        Assert.Equal(1, reversals);
    }

    [Fact]
    public async Task PostingSameSourceDocumentTwice_IsBlockedByTheGuard()
    {
        Guid cashId;
        Guid revenueId;
        Guid sourceId = Guid.NewGuid();

        using (var arrange = fixture.CreateScope())
        {
            cashId = await FinancialTestKit.AccountIdAsync(arrange, "1001");
            revenueId = await FinancialTestKit.AccountIdAsync(arrange, "4001");
        }

        var request = new PostJournalEntryRequest(
            JournalType.Sales,
            DateTime.Today,
            "ترحيل مزدوج لنفس المستند",
            null,
            [
                new PostingLine(cashId, 10m, 0m, "مدين"),
                new PostingLine(revenueId, 0m, 10m, "دائن"),
            ],
            PostingSourceType.SalesInvoice,
            sourceId,
            "SRC-IDEM");

        using (var first = fixture.CreateScope())
        {
            var posting = first.ServiceProvider.GetRequiredService<IPostingService>();
            var unitOfWork = first.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var result = await posting.PostAsync(request);
            Assert.True(result.IsSuccess, result.Error);
            await unitOfWork.SaveChangesAsync();
        }

        using (var second = fixture.CreateScope())
        {
            var posting = second.ServiceProvider.GetRequiredService<IPostingService>();
            var result = await posting.PostAsync(request);
            Assert.False(result.IsSuccess);
            Assert.Contains("مسبقاً", result.Error);
        }

        using var verify = fixture.CreateScope();
        var entries = verify.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var count = await entries.Query().AsNoTracking()
            .CountAsync(e => e.SourceType == PostingSourceType.SalesInvoice && e.SourceId == sourceId);
        Assert.Equal(1, count);
    }

    private static async Task<int> CountAsync<T>(IServiceScope scope) where T : CleverSys.Domain.Common.Entity
    {
        var repository = scope.ServiceProvider.GetRequiredService<IRepository<T>>();
        return await repository.Query().AsNoTracking().CountAsync();
    }
}
