using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.CustomerPayments;

public sealed record GetCustomerPaymentQuery(Guid PaymentId) : IRequest<Result<CustomerPaymentDto>>;

public sealed class GetCustomerPaymentQueryHandler(
    IRepository<CustomerPayment> payments,
    IRepository<SalesInvoice> invoices,
    IRepository<Customer> customers)
    : IRequestHandler<GetCustomerPaymentQuery, Result<CustomerPaymentDto>>
{
    public async Task<Result<CustomerPaymentDto>> Handle(GetCustomerPaymentQuery request, CancellationToken ct)
    {
        var payment = await payments.Query()
            .Include(p => p.Allocations)
            .ThenInclude(a => a.SalesInvoice)
            .Include(p => p.Customer)
            .FirstOrDefaultAsync(p => p.Id == request.PaymentId && !p.IsDeleted, ct);

        if (payment is null) return Result<CustomerPaymentDto>.Failure("السند غير موجود.");

        return Result<CustomerPaymentDto>.Success(new CustomerPaymentDto(
            payment.Id, payment.Number, payment.CustomerId, payment.Customer?.Name ?? "Unknown",
            payment.PaymentDate, payment.Amount, payment.PaymentMethod, payment.Mode,
            payment.Allocations.Sum(a => a.AllocatedAmount), payment.JournalEntryId, payment.Notes,
            payment.Allocations.Select(a => new PaymentAllocationDto(
                a.Id, a.SalesInvoice?.Number ?? "Unknown", a.AllocatedAmount, a.IsReconciled)).ToList()));
    }
}
