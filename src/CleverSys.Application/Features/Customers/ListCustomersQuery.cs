using CleverSys.Application.Abstractions;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Customers;

public sealed record CustomerListItemDto(
    Guid Id,
    string Code,
    string CompanyName,
    string Name,
    string CustomerTypeName,
    string? Mobile,
    decimal CreditLimit,
    bool IsActive,
    decimal Balance);

public sealed record ListCustomersQuery(string? Search = null, int Page = 1, int PageSize = 50)
    : IRequest<Result<PagedResult<CustomerListItemDto>>>;

public sealed class ListCustomersQueryHandler(
    IRepository<Customer> customers,
    IPartnerLedgerService partnerLedger)
    : IRequestHandler<ListCustomersQuery, Result<PagedResult<CustomerListItemDto>>>
{
    public async Task<Result<PagedResult<CustomerListItemDto>>> Handle(ListCustomersQuery request, CancellationToken ct)
    {
        var query = customers.Query()
            .AsNoTracking()
            .Where(c => !c.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(c => c.Name.Contains(term) || c.CompanyName.Contains(term) || c.Code.Contains(term));
        }

        var totalCount = await query.CountAsync(ct);

        var page = await query
            .OrderBy(c => c.Name)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        var ids = page.Select(c => c.Id).ToList();
        var balances = await partnerLedger.GetCustomerBalancesAsync(ids, ct);
        var balanceMap = balances.IsSuccess ? balances.Value! : new Dictionary<Guid, decimal>();

        var result = new PagedResult<CustomerListItemDto>(
            page.Select(c => new CustomerListItemDto(
                c.Id,
                c.Code,
                c.CompanyName,
                c.Name,
                c.CustomerType.ToString(),
                c.Contact.Mobile,
                c.CreditLimit,
                c.IsActive,
                balanceMap.GetValueOrDefault(c.Id))).ToList(),
            request.Page,
            request.PageSize,
            totalCount);

        return Result<PagedResult<CustomerListItemDto>>.Success(result);
    }
}