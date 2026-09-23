using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Accounts;

public sealed record JournalEntryListItemDto(
    Guid Id,
    string Number,
    DateTime PostingDate,
    string? Description,
    bool IsPosted,
    decimal DebitTotal,
    decimal CreditTotal,
    int LinesCount,
    JournalType JournalType,
    PostingSourceType? SourceType,
    Guid? SourceId,
    string? SourceNumber,
    bool IsReversed,
    Guid? ReversalEntryId);

public sealed record ListJournalEntriesQuery(int Page = 1, int PageSize = 50)
    : IRequest<Result<PagedResult<JournalEntryListItemDto>>>;

public sealed class ListJournalEntriesQueryHandler(IRepository<JournalEntry> entries)
    : IRequestHandler<ListJournalEntriesQuery, Result<PagedResult<JournalEntryListItemDto>>>
{
    public async Task<Result<PagedResult<JournalEntryListItemDto>>> Handle(ListJournalEntriesQuery request, CancellationToken ct)
    {
        var query = entries.Query()
            .AsNoTracking()
            .Include(e => e.Lines)
            .Where(e => !e.IsDeleted);

        var totalCount = await query.CountAsync(ct);

        var page = await query
            .OrderByDescending(e => e.PostingDate)
            .ThenByDescending(e => e.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(e => new JournalEntryListItemDto(
                e.Id,
                e.Number,
                e.PostingDate,
                e.Description,
                e.IsPosted,
                e.DebitTotal,
                e.CreditTotal,
                e.Lines.Count,
                e.JournalType,
                e.SourceType,
                e.SourceId,
                e.SourceNumber,
                e.IsReversed,
                e.ReversalEntryId))
            .ToListAsync(ct);

        var result = new PagedResult<JournalEntryListItemDto>(page, request.Page, request.PageSize, totalCount);

        return Result<PagedResult<JournalEntryListItemDto>>.Success(result);
    }
}