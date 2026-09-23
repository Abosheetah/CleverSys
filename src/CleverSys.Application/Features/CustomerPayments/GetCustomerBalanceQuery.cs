using CleverSys.Application.Abstractions;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.CustomerPayments;

public sealed record GetCustomerBalanceQuery(Guid CustomerId) : IRequest<Result<CustomerBalanceDto>>;

public sealed class GetCustomerBalanceQueryHandler(
    IRepository<Customer> customers,
    IRepository<CustomerPayment> payments,
    IPartnerLedgerService partnerLedger)
    : IRequestHandler<GetCustomerBalanceQuery, Result<CustomerBalanceDto>>
{
    public async Task<Result<CustomerBalanceDto>> Handle(GetCustomerBalanceQuery request, CancellationToken ct)
    {
        var customer = await customers.Query()
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId && !c.IsDeleted, ct);
        if (customer is null) return Result<CustomerBalanceDto>.Failure("العميل غير موجود.");

        var balanceResult = await partnerLedger.GetCustomerBalanceAsync(request.CustomerId, ct);
        if (!balanceResult.IsSuccess)
        {
            return Result<CustomerBalanceDto>.Failure(balanceResult.Error!);
        }

        var unallocated = await payments.Query()
            .Where(p => p.CustomerId == request.CustomerId
                        && p.Mode == CustomerPaymentAllocationMode.OnAccount
                        && p.Status == PaymentStatus.Posted)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0;

        return Result<CustomerBalanceDto>.Success(new CustomerBalanceDto(
            customer.Id, customer.Name, balanceResult.Value!, unallocated));
    }
}