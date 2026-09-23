using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Installments;

public sealed record ListInstallmentPlansQuery(
    bool IncludeCompleted = false,
    string? Search = null,
    int Page = 1,
    int PageSize = 50)
    : IRequest<Result<PagedResult<InstallmentPlanListItemDto>>>;

public sealed class ListInstallmentPlansQueryHandler(IRepository<InstallmentPlan> plans)
    : IRequestHandler<ListInstallmentPlansQuery, Result<PagedResult<InstallmentPlanListItemDto>>>
{
    public async Task<Result<PagedResult<InstallmentPlanListItemDto>>> Handle(ListInstallmentPlansQuery request, CancellationToken ct)
    {
        var query = plans.Query()
            .AsNoTracking()
            .Include(p => p.SalesInvoice).ThenInclude(i => i.Customer)
            .Include(p => p.Installments)
            .Where(p => !p.IsDeleted);

        if (!request.IncludeCompleted)
        {
            query = query.Where(p => !p.IsCompleted);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(p =>
                (p.SalesInvoice != null && p.SalesInvoice.Number.Contains(term))
                || (p.SalesInvoice != null && p.SalesInvoice.Customer != null && (p.SalesInvoice.Customer.Name.Contains(term) || p.SalesInvoice.Customer.CompanyName.Contains(term))));
        }

        var totalCount = await query.CountAsync(ct);

        var page = await query
            .OrderBy(p => p.SalesInvoice != null ? p.SalesInvoice.InvoiceDate : p.StartDate)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        var today = DateTime.Today;

        var items = page.Select(p => InstallmentMapper.ToListItem(
            p,
            p.SalesInvoice?.Customer?.Name,
            p.SalesInvoice?.Number,
            today)).ToList();

        return Result<PagedResult<InstallmentPlanListItemDto>>.Success(
            new PagedResult<InstallmentPlanListItemDto>(items, request.Page, request.PageSize, totalCount));
    }
}