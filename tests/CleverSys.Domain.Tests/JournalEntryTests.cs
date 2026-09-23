using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

public sealed class JournalEntryTests
{
    private static JournalEntry DraftEntry()
    {
        var entry = JournalEntry.Create("JE-001", DateTime.Today, "اختبار");
        entry.AddLine(Guid.NewGuid(), 100m, 0m, "نقدية");
        entry.AddLine(Guid.NewGuid(), 0m, 100m, "مبيعات");
        return entry;
    }

    [Fact]
    public void Create_WithBlankNumber_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() => JournalEntry.Create("", DateTime.Today));
    }

    [Fact]
    public void Create_DefaultsToDraftUnposted()
    {
        var entry = JournalEntry.Create("JE-001", DateTime.Today);

        Assert.False(entry.IsPosted);
        Assert.False(entry.IsReversed);
        Assert.Equal(JournalType.General, entry.JournalType);
        Assert.Null(entry.PostedAt);
    }

    [Fact]
    public void AddLine_ZeroDebitAndZeroCredit_ShouldThrow()
    {
        var entry = JournalEntry.Create("JE-001", DateTime.Today);
        Assert.Throws<InvalidOperationException>(() => entry.AddLine(Guid.NewGuid(), 0m, 0m));
    }

    [Fact]
    public void AddLine_BothDebitAndCredit_ShouldThrow()
    {
        var entry = JournalEntry.Create("JE-001", DateTime.Today);
        Assert.Throws<InvalidOperationException>(() => entry.AddLine(Guid.NewGuid(), 10m, 5m));
    }

    [Fact]
    public void AddLine_NegativeValue_ShouldThrow()
    {
        var entry = JournalEntry.Create("JE-001", DateTime.Today);
        Assert.Throws<ArgumentOutOfRangeException>(() => entry.AddLine(Guid.NewGuid(), -1m, 0m));
    }

    [Fact]
    public void BalancedEntry_IsReportedBalanced()
    {
        var entry = DraftEntry();

        Assert.Equal(100m, entry.DebitTotal);
        Assert.Equal(100m, entry.CreditTotal);
        Assert.True(entry.IsBalanced);
    }

    [Fact]
    public void UnbalancedEntry_IsNotBalanced()
    {
        var entry = JournalEntry.Create("JE-002", DateTime.Today);
        entry.AddLine(Guid.NewGuid(), 100m, 0m);
        entry.AddLine(Guid.NewGuid(), 0m, 80m);

        Assert.False(entry.IsBalanced);
    }

    [Fact]
    public void Post_WithSingleLine_ShouldThrow()
    {
        var entry = JournalEntry.Create("JE-003", DateTime.Today);
        entry.AddLine(Guid.NewGuid(), 100m, 0m);

        Assert.Throws<InvalidOperationException>(() => entry.Post());
    }

    [Fact]
    public void Post_Unbalanced_ShouldThrow()
    {
        var entry = JournalEntry.Create("JE-003", DateTime.Today);
        entry.AddLine(Guid.NewGuid(), 100m, 0m);
        entry.AddLine(Guid.NewGuid(), 0m, 90m);

        Assert.Throws<InvalidOperationException>(() => entry.Post());
        Assert.False(entry.IsPosted);
    }

    [Fact]
    public void Post_Balanced_PostsAndRecordsTimestamp()
    {
        var entry = DraftEntry();
        var before = DateTime.UtcNow.AddMilliseconds(-1);
        entry.Post();

        Assert.True(entry.IsPosted);
        Assert.NotNull(entry.PostedAt);
        Assert.True(entry.PostedAt >= before);
    }

    [Fact]
    public void AddLine_AfterPost_ShouldThrow()
    {
        var entry = DraftEntry();
        entry.Post();

        Assert.Throws<InvalidOperationException>(() => entry.AddLine(Guid.NewGuid(), 0m, 50m));
    }

    [Fact]
    public void Unpost_ClearsPostedState()
    {
        var entry = DraftEntry();
        entry.Post();
        entry.Unpost();

        Assert.False(entry.IsPosted);
        Assert.Null(entry.PostedAt);
    }

    [Fact]
    public void MarkReversed_OnUnpostedEntry_ShouldThrow()
    {
        var entry = DraftEntry();
        Assert.Throws<InvalidOperationException>(() => entry.MarkReversed(Guid.NewGuid()));
    }

    [Fact]
    public void MarkReversed_PostsReversalAndRejectsDoubleReversal()
    {
        var entry = DraftEntry();
        entry.Post();

        var reversalId = Guid.NewGuid();
        entry.MarkReversed(reversalId);

        Assert.True(entry.IsReversed);
        Assert.Equal(reversalId, entry.ReversalEntryId);
        Assert.Throws<InvalidOperationException>(() => entry.MarkReversed(Guid.NewGuid()));
    }
}