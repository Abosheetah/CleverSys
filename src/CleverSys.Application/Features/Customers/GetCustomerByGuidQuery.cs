using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Customers;

public sealed record GetCustomerByGuidQuery(Guid Id) : IRequest<Result<CustomerDto>>;

public sealed class GetCustomerByGuidQueryHandler(IRepository<Customer> customers)
    : IRequestHandler<GetCustomerByGuidQuery, Result<CustomerDto>>
{
    public async Task<Result<CustomerDto>> Handle(GetCustomerByGuidQuery request, CancellationToken ct)
    {
        var customer = await customers.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.Id && !c.IsDeleted, ct);

        return customer is null
            ? Result<CustomerDto>.Failure("العميل غير موجود.")
            : Result<CustomerDto>.Success(CreateCustomerCommandHandler.ToDto(customer));
    }
}