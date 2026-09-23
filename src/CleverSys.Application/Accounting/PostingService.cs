using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Accounting;

/// <summary>
/// طرف في القيد: حساب + مدين/دائن + بيان اختياري + محور الشريك (عميل/مورد) عند الحاجة.
/// </summary>
public sealed record PostingLine(Guid AccountId, decimal Debit, decimal Credit, string? Description = null, Guid? CustomerId = null, Guid? SupplierId = null);

/// <summary>
/// طلب ترحيل قيد آلي من عملية تجارية — يحمل نوع اليومية وهوية المستند المصدر.
/// </summary>
public sealed record PostJournalEntryRequest(
    JournalType JournalType,
    DateTime PostingDate,
    string? Description,
    Guid? CreatedByUserId,
    IReadOnlyList<PostingLine> Lines,
    PostingSourceType? SourceType = null,
    Guid? SourceId = null,
    string? SourceNumber = null);

/// <summary>
/// خدمة الترحيل المحاسبي الموحدة — تُولّد قيداً متزناً من أطرافه وتربطه بالمستند المصدر
/// (Source Document)، فتحصل كل العمليات (بيع، شراء، سداد، مصروف...) على قيد تلقائي.
/// </summary>
public interface IPostingService
{
    Task<Result<Guid>> PostAsync(PostJournalEntryRequest request, CancellationToken ct = default);
}

public sealed class PostingService(
    IRepository<JournalEntry> entries,
    IRepository<AccountingPeriodSetting> periods,
    INumberGenerator numberGenerator)
    : IPostingService
{
    public async Task<Result<Guid>> PostAsync(PostJournalEntryRequest request, CancellationToken ct = default)
    {
        if (request.Lines is null || request.Lines.Count < 2)
        {
            return Result<Guid>.Failure("القيد يجب أن يحتوي على طرفين على الأقل.");
        }

        if (request.Lines.Any(l => l.Debit < 0 || l.Credit < 0))
        {
            return Result<Guid>.Failure("لا يُسمح بقيم سالبة في أطراف القيد.");
        }

        var periodError = await EnsurePeriodAllowsPostingAsync(request.PostingDate, ct);
        if (periodError is not null)
        {
            return Result<Guid>.Failure(periodError);
        }

        if (request.SourceType is { } sourceType && request.SourceId is { } sourceId)
        {
            var alreadyPosted = await entries.Query()
                .AnyAsync(e => e.SourceType == sourceType && e.SourceId == sourceId, ct);
            if (alreadyPosted)
            {
                return Result<Guid>.Failure("يوجد قيد مسجَّل مسبقاً لهذا المستند المصدر — لا يُسمح بالترحيل المزدوج.");
            }
        }

        JournalEntry entry;

        try
        {
            var number = await numberGenerator.NextAsync(NumberSeries.JournalEntry, ct);

            entry = JournalEntry.Create(
                number,
                request.PostingDate,
                request.Description,
                request.CreatedByUserId,
                request.JournalType,
                request.SourceType,
                request.SourceId,
                request.SourceNumber);

            foreach (var line in request.Lines)
            {
                if (line.Debit == 0 && line.Credit == 0)
                {
                    continue;
                }

                entry.AddLine(line.AccountId, line.Debit, line.Credit, line.Description, line.CustomerId, line.SupplierId);
            }

            entry.Post();
        }
        catch (InvalidOperationException ex)
        {
            return Result<Guid>.Failure(ex.Message);
        }

        entries.Add(entry);
        return Result<Guid>.Success(entry.Id);
    }

    private async Task<string?> EnsurePeriodAllowsPostingAsync(DateTime postingDate, CancellationToken ct)
    {
        var setting = await periods.Query()
            .AsNoTracking()
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(ct);

        if (setting is null)
        {
            return null;
        }

        try
        {
            setting.EnsurePostingAllowed(postingDate);
            return null;
        }
        catch (InvalidOperationException ex)
        {
            return ex.Message;
        }
    }
}