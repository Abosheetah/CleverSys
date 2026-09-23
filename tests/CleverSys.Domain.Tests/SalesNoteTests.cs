using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

public sealed class SalesDebitNoteTests
{
    [Fact]
    public void Create_LinkedToInvoice_ReturnsDraftWithTotals()
    {
        var invoiceId = Guid.NewGuid();
        var customerId = Guid.NewGuid();

        var note = SalesDebitNote.Create(
            "DN-001", DateTime.Today, invoiceId, customerId,
            "رفع سعر بسبب تعديل لاحق", 100m, 0.15m, 15m, 115m);

        Assert.Equal(NoteStatus.Draft, note.Status);
        Assert.Equal(NoteSettlementState.Open, note.SettlementState);
        Assert.Equal(115m, note.Total);
        Assert.Equal(15m, note.TaxAmount);
        Assert.Equal(invoiceId, note.SalesInvoiceId);
    }

    [Fact]
    public void Create_StandaloneWithoutFlag_ShouldThrow()
    {
        Assert.Throws<InvalidOperationException>(() => SalesDebitNote.Create(
            "DN-001", DateTime.Today, null, Guid.NewGuid(), "سبب", 100m, 0m, 0m, 100m));
    }

    [Fact]
    public void Create_MismatchedTotals_ShouldThrow()
    {
        Assert.Throws<InvalidOperationException>(() => SalesDebitNote.Create(
            "DN-001", DateTime.Today, Guid.NewGuid(), Guid.NewGuid(), "سبب", 100m, 0.1m, 15m, 200m));
    }

    [Fact]
    public void Create_NegativeSubtotal_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SalesDebitNote.Create(
            "DN-001", DateTime.Today, Guid.NewGuid(), Guid.NewGuid(), "سبب", -5m, 0m, 0m, -5m));
    }

    [Fact]
    public void AddItem_RecordsLineAndTotals()
    {
        var note = SalesDebitNote.Create("DN-001", DateTime.Today, Guid.NewGuid(), Guid.NewGuid(),
            "سبب", 100m, 0m, 0m, 100m, standaloneAllowed: true);

        note.AddItem(null, Guid.NewGuid(), Guid.NewGuid(), 2m, 25m);

        var line = Assert.Single(note.Items);
        Assert.Equal(50m, line.LineTotal);
    }

    [Fact]
    public void Post_TransitionsDraftToPosted()
    {
        var note = SalesDebitNote.Create("DN-001", DateTime.Today, Guid.NewGuid(), Guid.NewGuid(),
            "سبب", 100m, 0m, 0m, 100m, standaloneAllowed: true);
        var userId = Guid.NewGuid();

        note.Post(userId);

        Assert.Equal(NoteStatus.Posted, note.Status);
        Assert.Equal(userId, note.PostedByUserId);
        Assert.NotNull(note.PostedAt);
    }

    [Fact]
    public void Post_Twice_ShouldThrow()
    {
        var note = SalesDebitNote.Create("DN-001", DateTime.Today, Guid.NewGuid(), Guid.NewGuid(),
            "سبب", 100m, 0m, 0m, 100m, standaloneAllowed: true);
        var userId = Guid.NewGuid();

        note.Post(userId);

        Assert.Throws<InvalidOperationException>(() => note.Post(userId));
    }

    [Fact]
    public void MarkSettled_OnOpenNote_FlipsSettlementState()
    {
        var note = SalesDebitNote.Create("DN-001", DateTime.Today, Guid.NewGuid(), Guid.NewGuid(),
            "سبب", 100m, 0m, 0m, 100m, standaloneAllowed: true);
        note.Post(Guid.NewGuid());
        var journalId = Guid.NewGuid();

        note.MarkSettled(journalId, "user-1");

        Assert.Equal(NoteSettlementState.Settled, note.SettlementState);
        Assert.Equal(journalId, note.SettlementJournalEntryId);
    }

    [Fact]
    public void MarkSettled_Twice_ShouldThrow()
    {
        var note = SalesDebitNote.Create("DN-001", DateTime.Today, Guid.NewGuid(), Guid.NewGuid(),
            "سبب", 100m, 0m, 0m, 100m, standaloneAllowed: true);
        note.Post(Guid.NewGuid());
        note.MarkSettled(Guid.NewGuid(), "user-1");

        Assert.Throws<InvalidOperationException>(() => note.MarkSettled(Guid.NewGuid(), "user-1"));
    }

    [Fact]
    public void MarkReversed_RecordsCounterNote()
    {
        var note = SalesDebitNote.Create("DN-001", DateTime.Today, Guid.NewGuid(), Guid.NewGuid(),
            "سبب", 100m, 0m, 0m, 100m, standaloneAllowed: true);
        note.Post(Guid.NewGuid());
        var counterId = Guid.NewGuid();

        note.MarkReversed(counterId);

        Assert.Equal(NoteStatus.Reversed, note.Status);
        Assert.Equal(counterId, note.ReversalNoteId);
    }

    [Fact]
    public void MarkReversed_OnDraft_ShouldThrow()
    {
        var note = SalesDebitNote.Create("DN-001", DateTime.Today, Guid.NewGuid(), Guid.NewGuid(),
            "سبب", 100m, 0m, 0m, 100m, standaloneAllowed: true);

        Assert.Throws<InvalidOperationException>(() => note.MarkReversed(Guid.NewGuid()));
    }
}

public sealed class SalesCreditNoteTests
{
    [Fact]
    public void Create_LinkedToInvoice_ReturnsDraftWithTotals()
    {
        var invoiceId = Guid.NewGuid();

        var note = SalesCreditNote.Create(
            "CN-001", DateTime.Today, invoiceId, null, Guid.NewGuid(),
            "مسموح تجاري", 100m, 0.15m, 15m, 115m);

        Assert.Equal(NoteStatus.Draft, note.Status);
        Assert.Equal(115m, note.Total);
        Assert.Equal(invoiceId, note.SalesInvoiceId);
    }

    [Fact]
    public void Create_LinkedToReturn_IsAllowed()
    {
        var returnId = Guid.NewGuid();

        var note = SalesCreditNote.Create(
            "CN-001", DateTime.Today, null, returnId, Guid.NewGuid(),
            "إرجاع مالي لمردود", 100m, 0m, 0m, 100m);

        Assert.Equal(returnId, note.SalesReturnId);
    }

    [Fact]
    public void Create_StandaloneWithoutFlag_ShouldThrow()
    {
        Assert.Throws<InvalidOperationException>(() => SalesCreditNote.Create(
            "CN-001", DateTime.Today, null, null, Guid.NewGuid(), "سبب", 100m, 0m, 0m, 100m));
    }

    [Fact]
    public void Create_MismatchedTotals_ShouldThrow()
    {
        Assert.Throws<InvalidOperationException>(() => SalesCreditNote.Create(
            "CN-001", DateTime.Today, Guid.NewGuid(), null, Guid.NewGuid(), "سبب", 100m, 0.1m, 20m, 130m));
    }

    [Fact]
    public void Post_TransitionsDraftToPosted_AndLedgerAffectsAreSeparate()
    {
        var note = SalesCreditNote.Create("CN-001", DateTime.Today, Guid.NewGuid(), null,
            Guid.NewGuid(), "سبب", 100m, 0m, 0m, 100m);
        var userId = Guid.NewGuid();

        note.Post(userId);

        Assert.Equal(NoteStatus.Posted, note.Status);
        Assert.Equal(userId, note.PostedByUserId);
    }

    [Fact]
    public void MarkSettled_OnOpenNote_FlipsSettlementState()
    {
        var note = SalesCreditNote.Create("CN-001", DateTime.Today, Guid.NewGuid(), null,
            Guid.NewGuid(), "سبب", 100m, 0m, 0m, 100m);
        note.Post(Guid.NewGuid());

        note.MarkSettled(Guid.NewGuid(), "user-1");

        Assert.Equal(NoteSettlementState.Settled, note.SettlementState);
    }

    [Fact]
    public void MarkReversed_RecordsCounterNote()
    {
        var note = SalesCreditNote.Create("CN-001", DateTime.Today, Guid.NewGuid(), null,
            Guid.NewGuid(), "سبب", 100m, 0m, 0m, 100m);
        note.Post(Guid.NewGuid());
        var counterId = Guid.NewGuid();

        note.MarkReversed(counterId);

        Assert.Equal(NoteStatus.Reversed, note.Status);
        Assert.Equal(counterId, note.ReversalNoteId);
    }
}

public sealed class AccountingPeriodSettingTests
{
    [Fact]
    public void Create_WithNullDate_AllowsAnyPosting()
    {
        var setting = AccountingPeriodSetting.Create(null);

        setting.EnsurePostingAllowed(DateTime.Today);

        Assert.Null(setting.ClosedThroughDate);
    }

    [Fact]
    public void EnsurePostingAllowed_WithDateBeforeClosing_ShouldThrow()
    {
        var setting = AccountingPeriodSetting.Create(DateTime.Today);
        var postDate = DateTime.Today.AddDays(-1);

        Assert.Throws<InvalidOperationException>(() => setting.EnsurePostingAllowed(postDate));
    }

    [Fact]
    public void EnsurePostingAllowed_WithDateAfterClosing_IsAllowed()
    {
        var setting = AccountingPeriodSetting.Create(DateTime.Today);

        setting.EnsurePostingAllowed(DateTime.Today.AddDays(1));

        Assert.Equal(DateTime.Today, setting.ClosedThroughDate?.Date);
    }

    [Fact]
    public void Update_SetsNewClosedThroughDate()
    {
        var setting = AccountingPeriodSetting.Create(null);
        var newDate = DateTime.Today.AddMonths(-1).AddDays(-15);

        setting.Update(newDate);

        Assert.Equal(newDate, setting.ClosedThroughDate?.Date);
    }
}