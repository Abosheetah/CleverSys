using CleverSys.Application.Abstractions;
using CleverSys.Application.Common;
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

        var rows = await query
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Number)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(p => new
            {
                p.Id,
                p.Number,
                p.SupplierId,
                SupplierName = p.Supplier != null ? p.Supplier.Name : null,
                p.PaymentDate,
                p.Amount,
                p.PaymentMethod,
                p.Status,
                p.Mode,
                AllocatedTotal = p.Allocations.Sum(a => a.AllocatedAmount),
                UnallocatedAmount = p.Amount - p.Allocations.Sum(a => a.AllocatedAmount),
                p.CreatedBy,
                p.Notes
            })
            .ToListAsync(ct);

        var items = rows
            .Select(p => new SupplierPaymentListItemDto(
                p.Id,
                p.Number,
                p.SupplierId,
                p.SupplierName,
                p.PaymentDate,
                p.Amount,
                p.PaymentMethod,
                p.Status,
                p.Mode,
                p.AllocatedTotal,
                p.UnallocatedAmount,
                p.CreatedBy,
                VoucherSource.IsFromMobile(p.Notes)))
            .ToList();

        return Result<PagedResult<SupplierPaymentListItemDto>>.Success(
            new PagedResult<SupplierPaymentListItemDto>(items, request.Page, request.PageSize, totalCount));
    }
}
