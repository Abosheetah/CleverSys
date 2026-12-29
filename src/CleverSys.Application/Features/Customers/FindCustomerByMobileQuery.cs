using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Customers;

/// <summary>
/// البحث عن عميل برقم الموبايل — شاشة البيع من الموبايل بتستخدمه قبل فتح ملف جديد،
/// عشان مايتفتحش ملفين لنفس العميل بنفس الرقم.
/// </summary>
public sealed record FindCustomerByMobileQuery(string? Mobile) : IRequest<Result<CustomerDto?>>;

public sealed class FindCustomerByMobileQueryHandler(IRepository<Customer> customers)
    : IRequestHandler<FindCustomerByMobileQuery, Result<CustomerDto?>>
{
    public async Task<Result<CustomerDto?>> Handle(FindCustomerByMobileQuery request, CancellationToken ct)
    {
        var mobile = request.Mobile?.Trim() ?? string.Empty;
        if (mobile.Length == 0)
        {
            return Result<CustomerDto?>.Success(null);
        }

        var customer = await customers.Query()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.Contact.Mobile == mobile)
            .OrderByDescending(c => c.IsActive)
            .FirstOrDefaultAsync(ct);

        return Result<CustomerDto?>.Success(
            customer is null ? null : CreateCustomerCommandHandler.ToDto(customer));
    }
}
