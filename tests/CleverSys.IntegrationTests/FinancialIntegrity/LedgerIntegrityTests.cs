using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests.FinancialIntegrity;

/// <summary>
/// Ø«ÙˆØ§Ø¨Øª Ø³Ù„Ø§Ù…Ø© Ø§Ù„Ø¯ÙØªØ± Ø¹Ù„Ù‰ Ù…Ø³ØªÙˆÙ‰ Ø§Ù„Ù‚Ø§Ø¹Ø¯Ø© ÙƒÙ„Ù‡Ø§: ØªÙˆØ§Ø²Ù†ØŒ Ø¹Ø¯Ù… Ø§Ù„Ø³Ø§Ù„Ø¨ØŒ Ø§Ù„ØªÙØ±Ø¯Ø©ØŒ ÙˆØ®Ù„Ùˆ Ø§Ù„Ù‚ÙŠÙˆØ¯ Ù…Ù† Ø£Ø³Ø·Ø± ÙØ§Ø±ØºØ©.
/// Ø£ÙŠ Ø®Ø±Ù‚ Ù‡Ù†Ø§ ÙŠÙØ¨Ø·Ù„ Ù…ÙŠØ²Ø§Ù† Ø§Ù„Ù…Ø±Ø§Ø¬Ø¹Ø© Ù…Ù‡Ù…Ø§ Ø¨Ø¯Øª Ø§Ù„Ø´Ø§Ø´Ø§Øª Ø³Ù„ÙŠÙ…Ø©.
/// </summary>
[Collection("db")]
public sealed class LedgerIntegrityTests(TestFixture fixture)
{
    [Fact]
    public async Task EveryStoredEntry_IsPostedAndBalanced()
    {
        using var scope = fixture.CreateScope();
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();

        var all = await entries.Query().AsNoTracking().Include(e => e.Lines).ToListAsync();

        Assert.NotEmpty(all);
        Assert.All(all, e =>
        {
            Assert.True(e.IsPosted, $"Ø§Ù„Ù‚ÙŠØ¯ {e.Number} Ù…Ø­ÙÙˆØ¸ Ø¯ÙˆÙ† ØªØ±Ø­ÙŠÙ„.");
            Assert.True(e.IsBalanced, $"Ø§Ù„Ù‚ÙŠØ¯ {e.Number} ØºÙŠØ± Ù…ØªØ²Ù†Ø§Ù‹: Ù…Ø¯ÙŠÙ† {e.DebitTotal} / Ø¯Ø§Ø¦Ù† {e.CreditTotal}.");
            Assert.Equal(e.Lines.Sum(l => l.Debit), e.DebitTotal);
            Assert.Equal(e.Lines.Sum(l => l.Credit), e.CreditTotal);
        });
    }

    [Fact]
    public async Task EveryEntry_HasAtLeastTwoLines_WithNoZeroOrBothSidedLines()
    {
        using var scope = fixture.CreateScope();
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();

        var all = await entries.Query().AsNoTracking().Include(e => e.Lines).ToListAsync();

        foreach (var entry in all)
        {
            Assert.True(entry.Lines.Count >= 2, $"Ø§Ù„Ù‚ÙŠØ¯ {Label(entry)} Ø£Ø³Ø·Ø±Ù‡ Ø£Ù‚Ù„ Ù…Ù† Ø§Ø«Ù†ÙŠÙ† ({entry.Lines.Count}).");
            Assert.All(entry.Lines, l =>
            {
                Assert.True(l.Debit >= 0 && l.Credit >= 0, $"Ø§Ù„Ù‚ÙŠØ¯ {Label(entry)} ÙŠØ­ØªÙˆÙŠ Ù…Ø¨Ù„ØºØ§Ù‹ Ø³Ø§Ù„Ø¨Ø§Ù‹.");
                Assert.False(l.Debit == 0 && l.Credit == 0, $"Ø§Ù„Ù‚ÙŠØ¯ {Label(entry)} ÙŠØ­ØªÙˆÙŠ Ø³Ø·Ø±Ø§Ù‹ ÙØ§Ø±ØºØ§Ù‹.");
                Assert.False(l.Debit > 0 && l.Credit > 0, $"Ø§Ù„Ù‚ÙŠØ¯ {Label(entry)} ÙŠØ­ØªÙˆÙŠ Ø³Ø·Ø±Ø§Ù‹ Ù…Ø¯ÙŠÙ†Ø§Ù‹ ÙˆØ¯Ø§Ø¦Ù†Ø§Ù‹ Ù…Ø¹Ø§Ù‹.");
            });
        }
    }

    [Fact]
    public async Task TrialBalance_DebitTotal_EqualsCreditTotal()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<MediatR.ISender>();

        var result = await sender.Send(new CleverSys.Application.Features.Reports.GetTrialBalanceQuery());
        Assert.True(result.IsSuccess, result.Error);

        Assert.Equal(result.Value!.DebitTotal, result.Value.CreditTotal);
        Assert.Equal(0m, result.Value.DebitTotal - result.Value.CreditTotal);
        Assert.Equal(0m, result.Value.Lines.Sum(l => l.NetBalance));
    }

    [Fact]
    public async Task JournalNumbers_AreUnique()
    {
        using var scope = fixture.CreateScope();
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();

        var numbers = await entries.Query().AsNoTracking().Select(e => e.Number).ToListAsync();

        Assert.Equal(numbers.Count, numbers.Distinct().Count());
    }

    [Fact]
    public async Task SourceDocumentKeys_AreUnique_AcrossTheLedger()
    {
        using var scope = fixture.CreateScope();
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();

        var duplicates = await entries.Query()
            .AsNoTracking()
            .Where(e => e.SourceId != null)
            .GroupBy(e => new { e.SourceType, e.SourceId })
            .Where(g => g.Count() > 1)
            .Select(g => new { g.Key.SourceType, g.Key.SourceId, Count = g.Count() })
            .ToListAsync();

        Assert.True(duplicates.Count == 0,
            "Ù‚ÙŠÙˆØ¯ Ù…ÙƒØ±Ø±Ø© Ù„Ù†ÙØ³ Ø§Ù„Ù…Ø³ØªÙ†Ø¯ Ø§Ù„Ù…ØµØ¯Ø±: " +
            string.Join("ØŒ ", duplicates.Select(d => $"{d.SourceType}/{d.SourceId}Ã—{d.Count}")));
    }

    [Fact]
    public async Task EveryLine_MapsToAnExistingActiveAccount()
    {
        using var scope = fixture.CreateScope();
        var entries = scope.ServiceProvider.GetRequiredService<IRepository<JournalEntry>>();
        var accounts = scope.ServiceProvider.GetRequiredService<IRepository<Account>>();

        var accountIds = await accounts.Query().AsNoTracking().Where(a => !a.IsDeleted).Select(a => a.Id).ToListAsync();
        var orphanLines = await entries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted)
            .SelectMany(e => e.Lines)
            .Where(l => !accountIds.Contains(l.AccountId))
            .CountAsync();

        Assert.Equal(0, orphanLines);
    }

    [Fact]
    public async Task BaseCurrency_IsSeededActiveWithUnitExchangeRate()
    {
        using var scope = fixture.CreateScope();
        var currencies = scope.ServiceProvider.GetRequiredService<IRepository<Currency>>();

        var all = await currencies.Query().AsNoTracking().ToListAsync();
        Assert.NotEmpty(all);

        var baseCurrency = Assert.Single(all, c => c.IsBase);
        Assert.True(baseCurrency.IsActive);
        Assert.Equal(1m, baseCurrency.ExchangeRate);
        Assert.All(all, c => Assert.True(c.ExchangeRate > 0m, $"سعر صرف {c.Code} يجب أن يكون موجباً."));
    }

    private static string Label(JournalEntry entry) => entry.Number;
}

