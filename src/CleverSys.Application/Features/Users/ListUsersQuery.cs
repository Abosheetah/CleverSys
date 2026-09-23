using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Users;

public sealed record ListUsersQuery(string? Search = null) : IRequest<Result<IReadOnlyList<UserDto>>>;

public sealed class ListUsersQueryHandler(
    IRepository<User> users)
    : IRequestHandler<ListUsersQuery, Result<IReadOnlyList<UserDto>>>
{
    public async Task<Result<IReadOnlyList<UserDto>>> Handle(ListUsersQuery request, CancellationToken ct)
    {
        var query = users.Query().Where(u => !u.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(u => u.Username.Contains(term) || u.DisplayName.Contains(term));
        }

        var list = await query
            .OrderBy(u => u.Role)
            .ThenBy(u => u.Username)
            .ToListAsync(ct);

        return Result<IReadOnlyList<UserDto>>.Success(list.Select(ToDto).ToList());
    }

    internal static UserDto ToDto(User user) => new(
        user.Id,
        user.Username,
        user.DisplayName,
        user.Role,
        (SystemPermission)user.PermissionFlags,
        user.IsActive,
        user.CreatedAt);
}