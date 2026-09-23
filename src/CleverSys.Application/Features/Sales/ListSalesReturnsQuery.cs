using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Sales;

public sealed record ListSalesReturnsQuery(Guid SalesInvoiceId, int Page = 1, int PageSize = 25)
    : IRequest<Result<PagedResult<SalesReturnDto>>>;

public sealed class ListSalesReturnsQueryHandler(IRepository<SalesReturn> returns)
    : IRequestHandler<ListSalesReturnsQuery, Result<PagedResult<SalesReturnDto>>>
{
    public async Task<Result<PagedResult<SalesReturnDto>>> Handle(ListSalesReturnsQuery request, CancellationToken ct)
    {
        var query = returns.Query()
            .AsNoTracking()
            .Include(r => r.Items).ThenInclude(i => i.Item)
            .Include(r => r.Items).ThenInclude(i => i.ItemUnit).ThenInclude(u => u.UnitOfMeasure)
            .Where(r => r.SalesInvoiceId == request.SalesInvoiceId && !r.IsDeleted);

        var totalCount = await query.CountAsync(ct);

        var page = await query
            .OrderByDescending(r => r.ReturnDate)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(r => new SalesReturnDto(
                r.Id,
                r.Number,
                r.ReturnDate,
                r.PaymentType,
                r.Total,
                r.Notes,
                r.Items.Select(x => new SalesReturnItemDto(
                    x.Id,
                    x.ItemId,
                    x.Item.Name,
                    x.ItemUnit.UnitOfMeasure.Name,
                    x.Quantity,
                    x.UnitPrice,
                    x.LineTotal)).ToList()))
            .ToListAsync(ct);

        return Result<PagedResult<SalesReturnDto>>.Success(
            new PagedResult<SalesReturnDto>(page, request.Page, request.PageSize, totalCount));
    }
}