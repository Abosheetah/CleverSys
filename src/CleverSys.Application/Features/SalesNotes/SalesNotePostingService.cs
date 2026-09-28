using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.SalesNotes;

/// <summary>
/// محرك الترحيل المحاسبي والتنفيذي (خزنة) لإشعارات المدين والدائن.
/// يُولّد القيود الآتية:
/// <list type="bullet">
/// <item>إشعار مدين: Dr ذمم العملاء (الإجمالي) / Cr الإيرادات (الأساس) / Cr ضريبة المبيعات (الضريبة).</item>
/// <item>إشعار دائن: Dr مردودات ومسموحات المبيعات (الأساس) / Dr ضريبة المبيعات (الضريبة) / Cr ذمم العملاء (الإجمالي).</item>
/// <item>تحصيل إشعار مدين نقداً: Dr النقدية / Cr ذمم العملاء.</item>
/// <item>رد إشعار دائن نقداً: Dr ذمم العملاء / Cr النقدية (مع التحقق من رصيد الخزنة).</item>
/// </list>
/// يتكامل مباشرة مع تقرير الخزنة (الذي يقرأ أطراف القيود على حساب النقدية).
/// </summary>
public interface ISalesNotePostingService
{
    Task<Result<Guid>> PostDebitNoteGlAsync(
        SalesDebitNote note,
        AccountDefaults defaults,
        Guid createdByUserId,
        CancellationToken ct);

    Task<Result<Guid>> PostCreditNoteGlAsync(
        SalesCreditNote note,
        AccountDefaults defaults,
        Guid createdByUserId,
        CancellationToken ct);

    /// <summary>تحصيل إشعار مدين فوراً نقداً: Dr النقدية / Cr ذمم العملاء.</summary>
    Task<Result<Guid>> PostCashCollectionAsync(
        Guid cashAccountId,
        decimal amount,
        string reference,
        Guid createdByUserId,
        Guid? sourceId,
        Guid? customerId,
        CancellationToken ct);

    /// <summary>ترحيل إشعار مدين مُحصَّل نقداً بقيود واحد مباشر: Dr الخزينة / Cr الإيرادات (+ الضريبة).</summary>
    Task<Result<Guid>> PostDebitNoteCollectedGlAsync(
        SalesDebitNote note,
        Guid cashAccountId,
        AccountDefaults defaults,
        Guid createdByUserId,
        CancellationToken ct);

    /// <summary>ترحيل إشعار دائن مردود نقداً بقيود واحد مباشر: Dr مردودات المبيعات / Dr الضريبة / Cr الخزينة، مع التحقق من رصيد الخزنة.</summary>
    Task<Result<Guid>> PostCreditNoteRefundedGlAsync(
        SalesCreditNote note,
        Guid cashAccountId,
        AccountDefaults defaults,
        Guid createdByUserId,
        CancellationToken ct);

    /// <summary>رد إشعار دائن فوراً نقداً: Dr ذمم العملاء / Cr النقدية، مع التحقق أن الرد ≤ رصيد الخزنة.</summary>
    Task<Result<Guid>> PostCashRefundAsync(
        Guid cashAccountId,
        decimal amount,
        string reference,
        Guid createdByUserId,
        Guid? sourceId,
        Guid? customerId,
        CancellationToken ct);

    /// <summary>الرصيد المتاح في حساب خزنة/بنك من القيود المرحّلة.</summary>
    Task<Result<decimal>> GetCashBalanceAsync(Guid cashAccountId, CancellationToken ct = default);

    /// <summary>منع الترحيل داخل فترة محاسبية مُقفلة.</summary>
    Task<Result> EnsurePeriodAllowsAsync(DateTime postingDate, CancellationToken ct = default);
}

public sealed class SalesNotePostingService(
    IPostingService postingService,
    IAccountDefaultsService accountDefaults,
    IRepository<AccountingPeriodSetting> periods,
    IRepository<JournalEntry> journalEntries)
    : ISalesNotePostingService
{
    public async Task<Result<Guid>> PostDebitNoteGlAsync(
        SalesDebitNote note,
        AccountDefaults defaults,
        Guid createdByUserId,
        CancellationToken ct)
    {
        var lines = new List<PostingLine>
        {
            new(defaults.ReceivableId, note.Total, 0m, "من حـ/ ذمم العملاء (إشعار مدين)", CustomerId: note.CustomerId),
            new(defaults.RevenueId, 0m, note.SubTotal, $"إلى حـ/ الإيرادات (إشعار مدين {note.Number})"),
        };

        if (note.TaxAmount > 0)
        {
            var taxAccount = defaults.OutputTaxId;
            if (!taxAccount.HasValue)
            {
                return Result<Guid>.Failure("لم يتم إعداد حساب ضريبة المبيعات المستحقة — اضبطه من الإعدادات ثم أعد الترحيل.");
            }

            lines.Add(new PostingLine(taxAccount.Value, 0m, note.TaxAmount, "إلى حـ/ ضريبة المبيعات المستحقة"));
        }

        var posting = await postingService.PostAsync(new PostJournalEntryRequest(
            JournalType.SalesDebitNote,
            note.NoteDate,
            $"إشعار مدين رقم {note.Number}",
            createdByUserId,
            lines,
            PostingSourceType.SalesDebitNote,
            note.Id,
            note.Number), ct);

        return posting;
    }

    public async Task<Result<Guid>> PostCreditNoteGlAsync(
        SalesCreditNote note,
        AccountDefaults defaults,
        Guid createdByUserId,
        CancellationToken ct)
    {
        var returnsAccount = defaults.SalesReturnsId ?? defaults.RevenueId;

var lines = new List<PostingLine>
        {
            new(returnsAccount, note.SubTotal, 0m, $"من حـ/ مردودات ومسحوحات المبيعات (إشعار دائن {note.Number})"),
            new(defaults.ReceivableId, 0m, note.Total, "إلى حـ/ ذمم العملاء (إشعار دائن)", CustomerId: note.CustomerId),
        };

        if (note.TaxAmount > 0)
        {
            var taxAccount = defaults.OutputTaxId;
            if (!taxAccount.HasValue)
            {
                return Result<Guid>.Failure("لم يتم إعداد حساب ضريبة المبيعات المستحقة — اضبطه من الإعدادات ثم أعد الترحيل.");
            }

            lines.Add(new PostingLine(taxAccount.Value, note.TaxAmount, 0m, "من حـ/ ضريبة المبيعات المستحقة"));
        }

        var posting = await postingService.PostAsync(new PostJournalEntryRequest(
            JournalType.SalesCreditNote,
            note.NoteDate,
            $"إشعار دائن رقم {note.Number}",
            createdByUserId,
            lines,
            PostingSourceType.SalesCreditNote,
            note.Id,
            note.Number), ct);

        return posting;
    }

    public async Task<Result<Guid>> PostDebitNoteCollectedGlAsync(
        SalesDebitNote note,
        Guid cashAccountId,
        AccountDefaults defaults,
        Guid createdByUserId,
        CancellationToken ct)
    {
        var lines = new List<PostingLine>
        {
            new(cashAccountId, note.Total, 0m, $"من حـ/ الخزينة (تحصيل إشعار مدين {note.Number})"),
            new(defaults.RevenueId, 0m, note.SubTotal, $"إلى حـ/ الإيرادات (إشعار مدين {note.Number})"),
        };

        if (note.TaxAmount > 0)
        {
            var taxAccount = defaults.OutputTaxId;
            if (!taxAccount.HasValue)
            {
                return Result<Guid>.Failure("لم يتم إعداد حساب ضريبة المبيعات المستحقة — اضبطه من الإعدادات ثم أعد الترحيل.");
            }

            lines.Add(new PostingLine(taxAccount.Value, 0m, note.TaxAmount, "إلى حـ/ ضريبة المبيعات المستحقة"));
        }

        var posting = await postingService.PostAsync(new PostJournalEntryRequest(
            JournalType.CashReceipts,
            note.NoteDate,
            $"تحصيل إشعار مدين {note.Number} نقداً",
            createdByUserId,
            lines,
            PostingSourceType.SalesDebitNote,
            note.Id,
            note.Number), ct);

        return posting;
    }

    public async Task<Result<Guid>> PostCreditNoteRefundedGlAsync(
        SalesCreditNote note,
        Guid cashAccountId,
        AccountDefaults defaults,
        Guid createdByUserId,
        CancellationToken ct)
    {
        var balance = await GetCashBalanceAsync(cashAccountId, ct);
        if (!balance.IsSuccess)
        {
            return Result<Guid>.Failure(balance.Error!);
        }

        if (note.Total > balance.Value)
        {
            return Result<Guid>.Failure($"الرد النقدي ({note.Total:N2}) يتجاوز رصيد الخزنة المتاح ({balance.Value:N2}).");
        }

        var returnsAccount = defaults.SalesReturnsId ?? defaults.RevenueId;

        var lines = new List<PostingLine>
        {
            new(returnsAccount, note.SubTotal, 0m, $"من حـ/ مردودات ومسموحات المبيعات (إشعار دائن {note.Number})"),
            new(cashAccountId, 0m, note.Total, $"إلى حـ/ الخزينة (رد إشعار دائن {note.Number})"),
        };

        if (note.TaxAmount > 0)
        {
            var taxAccount = defaults.OutputTaxId;
            if (!taxAccount.HasValue)
            {
                return Result<Guid>.Failure("لم يتم إعداد حساب ضريبة المبيعات المستحقة — اضبطه من الإعدادات ثم أعد الترحيل.");
            }

            lines.Add(new PostingLine(taxAccount.Value, note.TaxAmount, 0m, "من حـ/ ضريبة المبيعات المستحقة"));
        }

        var posting = await postingService.PostAsync(new PostJournalEntryRequest(
            JournalType.CashPayments,
            note.NoteDate,
            $"رد إشعار دائن {note.Number} نقداً",
            createdByUserId,
            lines,
            PostingSourceType.SalesCreditNote,
            note.Id,
            note.Number), ct);

        return posting;
    }

    public async Task<Result<Guid>> PostCashCollectionAsync(
        Guid cashAccountId,
        decimal amount,
        string reference,
        Guid createdByUserId,
        Guid? sourceId,
        Guid? customerId,
        CancellationToken ct)
    {
        var defaults = await GetDefaultsAsync(ct);
        if (!defaults.IsSuccess)
        {
            return Result<Guid>.Failure(defaults.Error!);
        }

        var posting = await postingService.PostAsync(new PostJournalEntryRequest(
            JournalType.CashReceipts,
            DateTime.Now,
            $"تحصيل إشعار مدين {reference}",
            createdByUserId,
            [
                new PostingLine(cashAccountId, amount, 0m, "من حـ/ الخزينة"),
                new PostingLine(defaults.Value!.ReceivableId, 0m, amount, "إلى حـ/ ذمم العملاء (تسوية إشعار مدين)", CustomerId: customerId),
            ],
            PostingSourceType.SalesDebitNoteSettlement,
            sourceId,
            reference), ct);

        return posting;
    }

    public async Task<Result<Guid>> PostCashRefundAsync(
        Guid cashAccountId,
        decimal amount,
        string reference,
        Guid createdByUserId,
        Guid? sourceId,
        Guid? customerId,
        CancellationToken ct)
    {
        var balance = await GetCashBalanceAsync(cashAccountId, ct);
        if (!balance.IsSuccess)
        {
            return Result<Guid>.Failure(balance.Error!);
        }

        if (amount > balance.Value)
        {
            return Result<Guid>.Failure($"الرد النقدي ({amount:N2}) يتجاوز رصيد الخزنة المتاح ({balance.Value:N2}).");
        }

        var defaults = await GetDefaultsAsync(ct);
        if (!defaults.IsSuccess)
        {
            return Result<Guid>.Failure(defaults.Error!);
        }

        var posting = await postingService.PostAsync(new PostJournalEntryRequest(
            JournalType.CashPayments,
            DateTime.Now,
            $"رد إشعار دائن {reference} نقداً",
            createdByUserId,
            [
                new PostingLine(defaults.Value!.ReceivableId, amount, 0m, "من حـ/ ذمم العملاء (تسوية إشعار دائن)", CustomerId: customerId),
                new PostingLine(cashAccountId, 0m, amount, "إلى حـ/ الخزينة"),
            ],
            PostingSourceType.SalesCreditNoteSettlement,
            sourceId,
            reference), ct);

        return posting;
    }

    public async Task<Result<decimal>> GetCashBalanceAsync(Guid cashAccountId, CancellationToken ct)
    {
        var balance = await journalEntries.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsPosted)
            .SelectMany(e => e.Lines, (e, l) => new { l.AccountId, l.Debit, l.Credit })
            .Where(x => x.AccountId == cashAccountId)
            .SumAsync(x => (decimal?)x.Debit - x.Credit, ct) ?? 0m;

        return Result<decimal>.Success(balance);
    }

    public async Task<Result> EnsurePeriodAllowsAsync(DateTime postingDate, CancellationToken ct)
    {
        var setting = await periods.Query().AsNoTracking().FirstOrDefaultAsync(ct);
        if (setting is null)
        {
            return Result.Success();
        }

        try
        {
            setting.EnsurePostingAllowed(postingDate);
            return Result.Success();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(ex.Message);
        }
    }

    private async Task<Result<AccountDefaults>> GetDefaultsAsync(CancellationToken ct)
        => await accountDefaults.GetAsync(ct);
}