using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.BaseData;

public sealed record CategoryCoverDto(Guid Id, string Name, int ItemCount);

public sealed record ListCategoriesQuery(string? Search = null) : IRequest<Result<IReadOnlyList<CategoryCoverDto>>>;

public sealed class ListCategoriesQueryHandler(
    IRepository<Category> categories,
    IRepository<Item> items)
    : IRequestHandler<ListCategoriesQuery, Result<IReadOnlyList<CategoryCoverDto>>>
{
    public async Task<Result<IReadOnlyList<CategoryCoverDto>>> Handle(ListCategoriesQuery request, CancellationToken ct)
    {
        var query = categories.Query()
            .Where(c => !c.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(c => c.Name.Contains(term) || c.Code.Contains(term));
        }

        var catList = await query
            .OrderBy(c => c.Name)
            .Select(c => new CategoryCoverDto(c.Id, c.Name, 0))
            .ToListAsync(ct);

        var allItems = await items.Query()
            .AsNoTracking()
            .Where(i => !i.IsDeleted && i.IsActive && (i.MainCategoryId != null || i.SubCategoryId != null))
            .GroupBy(i => i.MainCategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var subGrouped = await items.Query()
            .AsNoTracking()
            .Where(i => !i.IsDeleted && i.IsActive && i.SubCategoryId != null)
            .GroupBy(i => i.SubCategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var counts = new Dictionary<Guid, int>();
        foreach (var g in allItems)
        {
            if (g.CategoryId.HasValue)
            {
                counts[g.CategoryId.Value] = counts.GetValueOrDefault(g.CategoryId.Value) + g.Count;
            }
        }

        foreach (var g in subGrouped)
        {
            if (g.CategoryId.HasValue)
            {
                counts[g.CategoryId.Value] = counts.GetValueOrDefault(g.CategoryId.Value) + g.Count;
            }
        }

        for (var i = 0; i < catList.Count; i++)
        {
            catList[i] = new CategoryCoverDto(catList[i].Id, catList[i].Name, counts.GetValueOrDefault(catList[i].Id));
        }

        return Result<IReadOnlyList<CategoryCoverDto>>.Success(catList);
    }
}
