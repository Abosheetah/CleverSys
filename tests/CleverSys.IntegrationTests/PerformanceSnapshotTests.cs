using System.Diagnostics;
using System.Text.Json;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Application.Features.Accounts;
using CleverSys.Application.Features.Auth;
using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Reports;
using CleverSys.Application.Features.Treasury;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// قياسات "لقطة أداء" للمسارات الساخنة على قاعدة بيانات SQL حقيقية.
/// تسجّل زمن كل عملية مع ميزانية متسامحة (لا تنكسر على الأجهزة البطيئة)
/// وتكتب ملف نتائج JSON قابل للمقارنة لرصد التدهور التدريجي.
/// </summary>
[Collection("db")]
public sealed class PerformanceSnapshotTests(TestFixture fixture)
{
    private static readonly Dictionary<string, TimeSpan> Latest = [];

    private static async Task TimeAsync(string name, Func<Task> action)
    {
        var sw = Stopwatch.StartNew();
        await action();
        sw.Stop();
        Latest[name] = sw.Elapsed;
        Console.WriteLine($"[Perf] {name}: {sw.Elapsed.TotalMilliseconds:N0} ms");
    }

    private static void AssertBudget(string name, int budgetMs) =>
        Assert.True(Latest[name].TotalMilliseconds < budgetMs,
            $"{name} took {Latest[name].TotalMilliseconds:N0} ms — exceeds {budgetMs} ms budget.");

    [Fact]
    public async Task Snapshot_AllHotPaths_WithinOperatingBudgets()
    {
        using var scope = fixture.CreateScope();
        await fixture.EnsureShiftOpenAsync(scope);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // الأدمن بقى بيتزرع من غير باسورد افتراضي، فبنحط باسورد معروف
        // قبل ما نقيس زمن تسجيل الدخول بدل ما نفترض إن الباسورد "123".
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        const string adminPassword = "perf-known-password";
        var admin = await context.Users.SingleAsync(u => u.Id == fixture.AdminUserId);
        admin.SetPasswordHash(hasher.Hash(adminPassword));
        await context.SaveChangesAsync();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        // ------- 1. Login + password hashing -------
        await TimeAsync("Login", async () =>
        {
            var result = await sender.Send(new LoginCommand("admin", adminPassword));
            Assert.True(result.IsSuccess, result.Error);
        });

        // ------- 2. Posting (general ledger) -------
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();
        var assets = (await accounts.Query().SingleAsync(a => a.Code == "1000")).Id;
        var liabilities = (await accounts.Query().SingleAsync(a => a.Code == "2000")).Id;
        var revenue = (await accounts.Query().SingleAsync(a => a.Code == "4000")).Id;
        var posting = scope.ServiceProvider.GetRequiredService<IPostingService>();

        await TimeAsync("PostingService.PostAsync", async () =>
        {
            var result = await posting.PostAsync(new PostJournalEntryRequest(
                JournalType.Sales, DateTime.Today, "PERF-SNAPSHOT", fixture.AdminUserId,
                [new PostingLine(assets, 100m, 0m), new PostingLine(liabilities, 0m, 60m), new PostingLine(revenue, 0m, 40m)],
                PostingSourceType.SalesInvoice, Guid.NewGuid(), "PNF-001"));
            Assert.True(result.IsSuccess, result.Error);
        });
        await unitOfWork.SaveChangesAsync();

        // ------- 3. Customer payment (full flow) -------
        var customer = Customer.Create(CustomerType.Retail, $"PRF-{Guid.NewGuid():N}"[..20], "Perf", "Client", openingBalance: 0m);
        scope.ServiceProvider.GetRequiredService<IRepository<Customer>>().Add(customer);
        var (itemId, itemUnitId) = await IntegrationTestHelpers.CreateItemAsync(scope, $"PRFITM-{Guid.NewGuid():N}"[..12]);
        var invoice = SalesInvoice.Create($"INV-PERF-{Guid.NewGuid():N}"[..16], DateTime.Now, customer.Id);
        invoice.AddItem(itemId, itemUnitId, 1, 100, 100);
        invoice.MarkPosted();
        scope.ServiceProvider.GetRequiredService<IRepository<SalesInvoice>>().Add(invoice);
        await unitOfWork.SaveChangesAsync();

        await TimeAsync("CreateCustomerPayment", async () =>
        {
            var result = await sender.Send(new CreateCustomerPaymentCommand(
                customer.Id, DateTime.Now, 50m, PaymentMethod.Cash,
                CustomerPaymentAllocationMode.OnInvoice, null, "perf",
                [new CreatePaymentAllocationRequest(invoice.Id, 50m)]));
            Assert.True(result.IsSuccess, result.Error);
        });

        // ------- 4. Reports -------
        await TimeAsync("GetTreasuryReport", async () =>
        {
            var result = await sender.Send(new GetTreasuryReportQuery());
            Assert.True(result.IsSuccess, result.Error);
        });

        await TimeAsync("GetInventoryByWarehouse", async () =>
        {
            var result = await sender.Send(new GetInventoryByWarehouseQuery());
            Assert.True(result.IsSuccess, result.Error);
        });

        // ------- 5. Persist snapshot + budgets -------
        var snapshotsDir = Path.Combine(AppContext.BaseDirectory, "perf-snapshots");
        Directory.CreateDirectory(snapshotsDir);
        var json = JsonSerializer.Serialize(Latest.OrderBy(kv => kv.Key).ToDictionary(
            kv => kv.Key, kv => Math.Round(kv.Value.TotalMilliseconds, 1)));
        await File.WriteAllTextAsync(Path.Combine(snapshotsDir, "latest.json"), json);

        AssertBudget("Login", 3000);
        AssertBudget("PostingService.PostAsync", 8000);
        AssertBudget("CreateCustomerPayment", 10000);
        AssertBudget("GetTreasuryReport", 8000);
        AssertBudget("GetInventoryByWarehouse", 8000);
    }
}
