using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.CustomerPayments;

public sealed record ListCustomerPaymentsQuery(Guid CustomerId, int Page = 1, int PageSize = 50)
    : IRequest<Result<PagedResult<CustomerPaymentListItemDto>>>;

public sealed class ListCustomerPaymentsQueryHandler(
    IRepository<CustomerPayment> payments)
    : IRequestHandler<ListCustomerPaymentsQuery, Result<PagedResult<CustomerPaymentListItemDto>>>
{
    public async Task<Result<PagedResult<CustomerPaymentListItemDto>>> Handle(ListCustomerPaymentsQuery request, CancellationToken ct)
    {
        var query = payments.Query().AsNoTracking()
            .Where(p => !p.IsDeleted);

        if (request.CustomerId != Guid.Empty)
        {
            query = query.Where(p => p.CustomerId == request.CustomerId);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Number)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(p => new CustomerPaymentListItemDto(
                p.Id,
                p.Number,
                p.Customer.Name,
                p.PaymentDate,
                p.Amount,
                p.Mode,
                p.Allocations.Sum(a => a.AllocatedAmount) == p.Amount))
            .ToListAsync(ct);

        return Result<PagedResult<CustomerPaymentListItemDto>>.Success(
            new PagedResult<CustomerPaymentListItemDto>(items, request.Page, request.PageSize, totalCount));
    }
}
