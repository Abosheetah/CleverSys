using CleverSys.Application.Abstractions;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Suppliers;

public sealed record SupplierListItemDto(
    Guid Id,
    string Code,
    string CompanyName,
    string Name,
    string SupplierTypeName,
    string? Mobile,
    decimal CreditLimit,
    bool IsActive,
    decimal Balance);

public sealed record ListSuppliersQuery(string? Search = null, int Page = 1, int PageSize = 50)
    : IRequest<Result<PagedResult<SupplierListItemDto>>>;

public sealed class ListSuppliersQueryHandler(
    IRepository<Supplier> suppliers,
    IPartnerLedgerService partnerLedger)
    : IRequestHandler<ListSuppliersQuery, Result<PagedResult<SupplierListItemDto>>>
{
    public async Task<Result<PagedResult<SupplierListItemDto>>> Handle(ListSuppliersQuery request, CancellationToken ct)
    {
        var query = suppliers.Query()
            .AsNoTracking()
            .Where(s => !s.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(s => s.Name.Contains(term) || s.CompanyName.Contains(term) || s.Code.Contains(term));
        }

        var totalCount = await query.CountAsync(ct);

        var page = await query
            .OrderBy(s => s.Name)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        var ids = page.Select(s => s.Id).ToList();
        var balances = await partnerLedger.GetSupplierBalancesAsync(ids, ct);
        var balanceMap = balances.IsSuccess ? balances.Value! : new Dictionary<Guid, decimal>();

        var result = new PagedResult<SupplierListItemDto>(
            page.Select(s => new SupplierListItemDto(
                s.Id, s.Code, s.CompanyName, s.Name, s.SupplierType.ToString(), s.Contact.Mobile, s.CreditLimit, s.IsActive,
                balanceMap.GetValueOrDefault(s.Id))).ToList(),
            request.Page,
            request.PageSize,
            totalCount);

        return Result<PagedResult<SupplierListItemDto>>.Success(result);
    }
}