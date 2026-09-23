using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.SupplierPayments;

public sealed class ListSupplierPaymentsQueryHandler(IRepository<SupplierPayment> payments)
    : IRequestHandler<ListSupplierPaymentsQuery, Result<PagedResult<SupplierPaymentListItemDto>>>
{
    public async Task<Result<PagedResult<SupplierPaymentListItemDto>>> Handle(ListSupplierPaymentsQuery request, CancellationToken ct)
    {
        var query = payments.Query().AsNoTracking();

        if (request.SupplierId.HasValue)
        {
            query = query.Where(p => p.SupplierId == request.SupplierId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Number)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(p => new SupplierPaymentListItemDto(
                p.Id,
                p.Number,
                p.SupplierId,
                p.Supplier != null ? p.Supplier.Name : null,
                p.PaymentDate,
                p.Amount,
                p.PaymentMethod,
                p.Status,
                p.Mode,
                p.Allocations.Sum(a => a.AllocatedAmount),
                p.Amount - p.Allocations.Sum(a => a.AllocatedAmount)))
            .ToListAsync(ct);

        return Result<PagedResult<SupplierPaymentListItemDto>>.Success(
            new PagedResult<SupplierPaymentListItemDto>(items, request.Page, request.PageSize, totalCount));
    }
}