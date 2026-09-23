using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Application.Features.Accounts;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// اختبارات تكاملية لخدمة الترحيل المحاسبي الموحدة (IPostingService) على قاعدة
/// بيانات SQL Server حقيقية: التحقق من قبول القيود المتزنة، ورفض غير المتزنة/
/// سالبة/ذات طرف واحد، وعدم تلويث قاعدة البيانات عند الفشل، وتوازن ميزان المرحلة
/// عبر جميع القيود كضمانة تكامل عامة (ميزان مراجعة = صفر).
/// </summary>
[Collection("db")]
public sealed class GlPostingIntegrationTests(TestFixture fixture)
{
    private static async Task<Guid> AccountAsync(IServiceScope scope, string code)
    {
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();
        return (await accounts.Query().SingleAsync(a => a.Code == code)).Id;
    }

    [Fact]
    public async Task Post_BalancedThreeLegEntry_PersistsPostedEntryWithThreeLines()
    {
        using var scope = fixture.CreateScope();
        var posting = scope.ServiceProvider.GetRequiredService<IPostingService>();
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var assets = await AccountAsync(scope, "1000");
        var liabilities = await AccountAsync(scope, "2000");
        var revenue = await AccountAsync(scope, "4000");

        var result = await posting.PostAsync(new PostJournalEntryRequest(
            JournalType.Sales,
            DateTime.Today,
            Description: "GL-INT-3LEG",
            CreatedByUserId: null,
            Lines:
            [
                new PostingLine(assets, 100m, 0m, "نقدية"),
                new PostingLine(liabilities, 0m, 60m, "ضريبة مستحقة"),
                new PostingLine(revenue, 0m, 40m, "إيرادات"),
            ],
            SourceType: PostingSourceType.SalesInvoice,
            SourceId: Guid.NewGuid(),
            SourceNumber: "SI-GL-001"));

        Assert.True(result.IsSuccess, result.Error);
        await unitOfWork.SaveChangesAsync();

        var entry = await entries.GetByIdAsync(result.Value!);
        Assert.NotNull(entry);
        Assert.True(entry!.IsPosted);
        Assert.True(entry.IsBalanced);
        Assert.Equal(3, entry.Lines.Count);
        Assert.Equal(100m, entry.DebitTotal);
        Assert.Equal(100m, entry.CreditTotal);
    }

    [Fact]
    public async Task Post_UnbalancedLines_ReturnsFailure_AndPersistsNothing()
    {
        using var scope = fixture.CreateScope();
        const string sentinel = "GL-INT-UNBAL-REJECT";
        var posting = scope.ServiceProvider.GetRequiredService<IPostingService>();
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var assets = await AccountAsync(scope, "1000");
        var revenue = await AccountAsync(scope, "4000");

        var result = await posting.PostAsync(new PostJournalEntryRequest(
            JournalType.Sales,
            DateTime.Today,
            sentinel,
            CreatedByUserId: null,
            Lines:
            [
                new PostingLine(assets, 100m, 0m),
                new PostingLine(revenue, 0m, 80m),
            ]));

        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        await unitOfWork.SaveChangesAsync();

        var count = await entries.Query().CountAsync(e => e.Description == sentinel);
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task Post_NegativeLineValue_ReturnsFailure_AndPersistsNothing()
    {
        using var scope = fixture.CreateScope();
        const string sentinel = "GL-INT-NEG-REJECT";
        var posting = scope.ServiceProvider.GetRequiredService<IPostingService>();
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var assets = await AccountAsync(scope, "1000");
        var revenue = await AccountAsync(scope, "4000");

        var result = await posting.PostAsync(new PostJournalEntryRequest(
            JournalType.General,
            DateTime.Today,
            sentinel,
            CreatedByUserId: null,
            Lines:
            [
                new PostingLine(assets, -1m, 0m),
                new PostingLine(revenue, 0m, 100m),
            ]));

        Assert.False(result.IsSuccess);
        await unitOfWork.SaveChangesAsync();

        var count = await entries.Query().CountAsync(e => e.Description == sentinel);
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task Post_SingleLine_ReturnsFailure()
    {
        using var scope = fixture.CreateScope();
        var posting = scope.ServiceProvider.GetRequiredService<IPostingService>();
        var assets = await AccountAsync(scope, "1000");

        var result = await posting.PostAsync(new PostJournalEntryRequest(
            JournalType.General,
            DateTime.Today,
            "GL-INT-SINGLE-REJECT",
            CreatedByUserId: null,
            Lines: [new PostingLine(assets, 100m, 0m)]));

        Assert.False(result.IsSuccess);
        Assert.Contains("طرفين", result.Error);
    }

    [Fact]
    public async Task GlobalLedger_AllPostedEntriesBalanced_AndTrialBalanceSumsToZero()
    {
        using var scope = fixture.CreateScope();
        var posting = scope.ServiceProvider.GetRequiredService<IPostingService>();
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var assets = await AccountAsync(scope, "1000");
        var liabilities = await AccountAsync(scope, "2000");
        var revenue = await AccountAsync(scope, "4000");
        var expenses = await AccountAsync(scope, "5000");

        var requests = new List<PostJournalEntryRequest>
        {
            new(JournalType.Sales, DateTime.Today, "GL-GLB-1", null,
                [new PostingLine(assets, 500m, 0m), new PostingLine(revenue, 0m, 500m)],
                PostingSourceType.SalesInvoice, Guid.NewGuid(), "SI-GLB-1"),
            new(JournalType.CashReceipts, DateTime.Today, "GL-GLB-2", null,
                [new PostingLine(assets, 300m, 0m), new PostingLine(liabilities, 0m, 300m)],
                PostingSourceType.CustomerPayment, Guid.NewGuid(), "CP-GLB-2"),
            new(JournalType.Expense, DateTime.Today, "GL-GLB-3", null,
                [new PostingLine(expenses, 120.55m, 0m), new PostingLine(assets, 0m, 120.55m)],
                PostingSourceType.Expense, Guid.NewGuid(), "EX-GLB-3"),
        };

        foreach (var request in requests)
        {
            var result = await posting.PostAsync(request);
            Assert.True(result.IsSuccess, result.Error);
            await unitOfWork.SaveChangesAsync();
        }

        var allPosted = await entries.Query()
            .Where(e => e.IsPosted)
            .Include(e => e.Lines)
            .ToListAsync();

        Assert.True(allPosted.Count > 0);

        foreach (var entry in allPosted)
        {
            Assert.True(entry.IsBalanced, $"قيد غير متزن: {entry.Number}");
        }

        var totalDebit = allPosted.SelectMany(e => e.Lines).Sum(l => l.Debit);
        var totalCredit = allPosted.SelectMany(e => e.Lines).Sum(l => l.Credit);

        Assert.Equal(totalDebit, totalCredit);
        Assert.Equal(totalDebit + totalCredit, allPosted.SelectMany(e => e.Lines).Select(l => l.Debit + l.Credit).Sum());
    }

    [Fact]
    public async Task ReverseEntry_PropagatesPartnerAxis_AndShowsInCustomerLedger()
    {
        using var scope = fixture.CreateScope();
        var posting = scope.ServiceProvider.GetRequiredService<IPostingService>();
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var partnerLedger = scope.ServiceProvider.GetRequiredService<IPartnerLedgerService>();
        var sender = scope.ServiceProvider.GetRequiredService<MediatR.ISender>();

        var customer = Customer.Create(Domain.Enums.CustomerType.Retail, "CUS-REV-AXIS", "عميل عكس المحور", "عميل عكس المحور");
        customers.Add(customer);

        var receivable = await AccountAsync(scope, "1003");
        var revenue = await AccountAsync(scope, "4001");

        await unitOfWork.SaveChangesAsync();

        var posted = await posting.PostAsync(new PostJournalEntryRequest(
            JournalType.Sales,
            DateTime.Today,
            "GL-INT-REV-AXIS",
            CreatedByUserId: null,
            Lines:
            [
                new PostingLine(receivable, 100m, 0m, "مبيعات آجلة", CustomerId: customer.Id),
                new PostingLine(revenue, 0m, 100m, "إيرادات"),
            ],
            SourceType: PostingSourceType.SalesInvoice,
            SourceId: Guid.NewGuid(),
            SourceNumber: "SI-REV-AXIS"));

        Assert.True(posted.IsSuccess, posted.Error);
        await unitOfWork.SaveChangesAsync();

        var before = await partnerLedger.GetCustomerLedgerAsync(customer.Id, DateTime.MinValue, DateTime.MaxValue);
        Assert.True(before.IsSuccess, before.Error);
        Assert.Single(before.Value!.Entries);
        Assert.Equal(100m, before.Value.FinalBalance);

        var reverse = await sender.Send(new ReverseJournalEntryCommand(posted.Value!, Reason: "اختبار عكس المحور"));
        Assert.True(reverse.IsSuccess, reverse.Error);
        await unitOfWork.SaveChangesAsync();

        var reversalEntry = await entries.Query()
            .Include(e => e.Lines)
            .SingleAsync(e => e.SourceType == PostingSourceType.Reversal && e.SourceId == posted.Value);

        var reversalArLine = reversalEntry.Lines.Single(l => l.AccountId == receivable && l.Credit == 100m);
        Assert.Equal(customer.Id, reversalArLine.CustomerId);

        var after = await partnerLedger.GetCustomerLedgerAsync(customer.Id, DateTime.MinValue, DateTime.MaxValue);
        Assert.True(after.IsSuccess, after.Error);
        Assert.Equal(2, after.Value!.Entries.Count);
        Assert.Equal(0m, after.Value.FinalBalance);
    }

    /// <summary>
    /// اللازدواجية (SSOT): حارس PostAsync + الفهرس الفريد الجزئي على JournalEntries
    /// يرفضان الترحيل المزدوج لنفس المستند المصدر (SourceType + SourceId).
    /// تُستخدم محاولتان من سكوبين معزولين لضمان القراءة من بيانات محفوظة بالفعل.
    /// </summary>
    [Fact]
    public async Task Post_SameSourceDocumentTwice_SecondAttemptIsBlocked()
    {
        var sourceId = Guid.NewGuid();

        using (var firstScope = fixture.CreateScope())
        {
            var posting = firstScope.ServiceProvider.GetRequiredService<IPostingService>();
            var unitOfWork = firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var assets = await AccountAsync(firstScope, "1000");
            var revenue = await AccountAsync(firstScope, "4000");

            var first = await posting.PostAsync(new PostJournalEntryRequest(
                JournalType.Sales, DateTime.Today, "GL-DBL-1", null,
                [new PostingLine(assets, 100m, 0m), new PostingLine(revenue, 0m, 100m)],
                PostingSourceType.SalesInvoice, sourceId, "SI-DBL-1"));
            Assert.True(first.IsSuccess, first.Error);

            await unitOfWork.SaveChangesAsync();
        }

        using (var secondScope = fixture.CreateScope())
        {
            var posting = secondScope.ServiceProvider.GetRequiredService<IPostingService>();
            var entries = secondScope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();

            var assets = await AccountAsync(secondScope, "1000");
            var revenue = await AccountAsync(secondScope, "4000");

            var second = await posting.PostAsync(new PostJournalEntryRequest(
                JournalType.Sales, DateTime.Today, "GL-DBL-2", null,
                [new PostingLine(assets, 100m, 0m), new PostingLine(revenue, 0m, 100m)],
                PostingSourceType.SalesInvoice, sourceId, "SI-DBL-1"));
            Assert.False(second.IsSuccess, "القيد الثاني من نفس المستند يجب أن يُرفض.");

            var matches = await entries.Query()
                .CountAsync(e => e.SourceType == PostingSourceType.SalesInvoice && e.SourceId == sourceId);
            Assert.Equal(1, matches);
        }
    }
}