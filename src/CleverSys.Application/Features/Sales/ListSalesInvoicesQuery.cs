using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Sales;

public sealed record ListSalesInvoicesQuery(
    DateTime? From = null,
    DateTime? To = null,
    Guid? CustomerId = null,
    int Page = 1,
    int PageSize = 50)
    : IRequest<Result<PagedResult<SalesInvoiceListItemDto>>>;

public sealed class ListSalesInvoicesQueryHandler(IRepository<SalesInvoice> invoices)
    : IRequestHandler<ListSalesInvoicesQuery, Result<PagedResult<SalesInvoiceListItemDto>>>
{
    public async Task<Result<PagedResult<SalesInvoiceListItemDto>>> Handle(ListSalesInvoicesQuery request, CancellationToken ct)
    {
        var query = invoices.Query()
            .AsNoTracking()
            .Where(i => !i.IsDeleted);

        if (request.From.HasValue)
        {
            query = query.Where(i => i.InvoiceDate >= request.From.Value.Date);
        }

        if (request.To.HasValue)
        {
            query = query.Where(i => i.InvoiceDate < request.To.Value.Date.AddDays(1));
        }

        if (request.CustomerId.HasValue)
        {
            query = query.Where(i => i.CustomerId == request.CustomerId);
        }

        var totalCount = await query.CountAsync(ct);

        var page = await query
            .OrderByDescending(i => i.InvoiceDate)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(i => new SalesInvoiceListItemDto(
                i.Id,
                i.Number,
                i.InvoiceDate,
                i.Customer != null ? i.Customer.Name : null,
                i.Warehouse != null ? i.Warehouse.Name : null,
                i.PaymentType,
                i.Status,
                i.Total,
                i.ReturnedAmount,
                i.PaidAmount,
                i.RemainingAmount,
                i.Items.Count))
            .ToListAsync(ct);

        var result = new PagedResult<SalesInvoiceListItemDto>(page, request.Page, request.PageSize, totalCount);

        return Result<PagedResult<SalesInvoiceListItemDto>>.Success(result);
    }
}