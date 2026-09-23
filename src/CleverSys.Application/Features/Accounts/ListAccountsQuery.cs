using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Accounts;

public sealed record AccountListItemDto(
    Guid Id,
    string Code,
    string Name,
    AccountType AccountType,
    Guid? ParentId,
    string? ParentName,
    bool IsSystem,
    bool IsActive);

public sealed record ListAccountsQuery : IRequest<Result<List<AccountListItemDto>>>;

public sealed class ListAccountsQueryHandler(IRepository<Account> accounts)
    : IRequestHandler<ListAccountsQuery, Result<List<AccountListItemDto>>>
{
    public async Task<Result<List<AccountListItemDto>>> Handle(ListAccountsQuery request, CancellationToken ct)
    {
        var items = await accounts.Query()
            .AsNoTracking()
            .Include(a => a.Parent)
            .Where(a => !a.IsDeleted)
            .OrderBy(a => a.Code)
            .Select(a => new AccountListItemDto(
                a.Id,
                a.Code,
                a.Name,
                a.AccountType,
                a.ParentId,
                a.Parent != null ? a.Parent.Name : null,
                a.IsSystem,
                a.IsActive))
            .ToListAsync(ct);

        return Result<List<AccountListItemDto>>.Success(items);
    }
}