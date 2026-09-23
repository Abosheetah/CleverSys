using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Expenses;

public sealed record ExpenseListItemDto(
    Guid Id,
    string ExpenseTypeName,
    DateTime ExpenseDate,
    decimal Amount,
    string? Description);

public sealed record ListExpensesQuery(DateTime? From = null, DateTime? To = null, int Page = 1, int PageSize = 50)
    : IRequest<Result<PagedResult<ExpenseListItemDto>>>;

public sealed class ListExpensesQueryHandler(IRepository<Expense> expenses)
    : IRequestHandler<ListExpensesQuery, Result<PagedResult<ExpenseListItemDto>>>
{
    public async Task<Result<PagedResult<ExpenseListItemDto>>> Handle(ListExpensesQuery request, CancellationToken ct)
    {
        var query = expenses.Query()
            .AsNoTracking()
            .Where(e => !e.IsDeleted);

        if (request.From.HasValue)
        {
            query = query.Where(e => e.ExpenseDate >= request.From.Value.Date);
        }

        if (request.To.HasValue)
        {
            query = query.Where(e => e.ExpenseDate < request.To.Value.Date.AddDays(1));
        }

        var totalCount = await query.CountAsync(ct);

        var page = await query
            .OrderByDescending(e => e.ExpenseDate)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(e => new ExpenseListItemDto(
                e.Id,
                e.ExpenseType!.Name,
                e.ExpenseDate,
                e.Amount,
                e.Description))
            .ToListAsync(ct);

        var result = new PagedResult<ExpenseListItemDto>(page, request.Page, request.PageSize, totalCount);

        return Result<PagedResult<ExpenseListItemDto>>.Success(result);
    }
}