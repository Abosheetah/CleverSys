using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Purchases;

public sealed record ListPurchaseInvoicesQuery(
    DateTime? From = null,
    DateTime? To = null,
    Guid? SupplierId = null,
    int Page = 1,
    int PageSize = 50)
    : IRequest<Result<PagedResult<PurchaseInvoiceListItemDto>>>;

public sealed class ListPurchaseInvoicesQueryHandler(IRepository<PurchaseInvoice> invoices)
    : IRequestHandler<ListPurchaseInvoicesQuery, Result<PagedResult<PurchaseInvoiceListItemDto>>>
{
    public async Task<Result<PagedResult<PurchaseInvoiceListItemDto>>> Handle(ListPurchaseInvoicesQuery request, CancellationToken ct)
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

        if (request.SupplierId.HasValue)
        {
            query = query.Where(i => i.SupplierId == request.SupplierId);
        }

        var totalCount = await query.CountAsync(ct);

        var page = await query
            .OrderByDescending(i => i.InvoiceDate)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(i => new PurchaseInvoiceListItemDto(
                i.Id,
                i.Number,
                i.InvoiceDate,
                i.Supplier != null ? i.Supplier.Name : null,
                i.Warehouse != null ? i.Warehouse.Name : null,
                i.PaymentType,
                i.Status,
                i.Total,
                i.PaidAmount,
                i.RemainingAmount,
                i.ReturnedAmount,
                i.Items.Count))
            .ToListAsync(ct);

        var result = new PagedResult<PurchaseInvoiceListItemDto>(page, request.Page, request.PageSize, totalCount);

        return Result<PagedResult<PurchaseInvoiceListItemDto>>.Success(result);
    }
}