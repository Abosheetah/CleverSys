using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Stocktakes;

public sealed record GetStocktakeQuery(Guid Id) : IRequest<Result<StocktakeDto>>;

public sealed class GetStocktakeQueryHandler(
    IRepository<StocktakeSession> sessions,
    IRepository<Item> items)
    : IRequestHandler<GetStocktakeQuery, Result<StocktakeDto>>
{
    public async Task<Result<StocktakeDto>> Handle(GetStocktakeQuery request, CancellationToken ct)
    {
        var (session, lookup, warehouseName) = await StocktakeLoader.LoadAsync(sessions, items, ct, request.Id);

        return session is null
            ? Result<StocktakeDto>.Failure("جلسة الجرد غير موجودة.")
            : Result<StocktakeDto>.Success(StocktakeMapper.ToDto(session, lookup, warehouseName));
    }
}

/// <summary>جلسات الجرد الأخيرة — المالك بيفتح منها اللي مستني اعتماد.</summary>
public sealed record ListStocktakesQuery(int Take = 30) : IRequest<Result<List<StocktakeDto>>>;

public sealed class ListStocktakesQueryHandler(
    IRepository<StocktakeSession> sessions,
    IRepository<Item> items)
    : IRequestHandler<ListStocktakesQuery, Result<List<StocktakeDto>>>
{
    public async Task<Result<List<StocktakeDto>>> Handle(ListStocktakesQuery request, CancellationToken ct)
    {
        var ids = await sessions.Query()
            .AsNoTracking()
            .Where(s => !s.IsDeleted)
            .OrderByDescending(s => s.StartedAt)
            .Take(Math.Clamp(request.Take, 1, 100))
            .Select(s => s.Id)
            .ToListAsync(ct);

        var result = new List<StocktakeDto>();
        foreach (var id in ids)
        {
            var (session, lookup, warehouseName) = await StocktakeLoader.LoadAsync(sessions, items, ct, id);
            if (session is not null)
            {
                result.Add(StocktakeMapper.ToDto(session, lookup, warehouseName));
            }
        }

        return Result<List<StocktakeDto>>.Success(result);
    }
}
