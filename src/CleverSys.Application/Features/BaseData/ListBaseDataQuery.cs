using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.BaseData;

public sealed record CategoryItemDto(Guid Id, string Code, string Name, Guid? ParentId, string? ParentName, bool IsActive);

public sealed record ExpenseTypeOptionDto(Guid Id, string Name, Guid? AccountId);

public sealed record ListBaseDataQuery : IRequest<Result<ListBaseDataListDto>>;

public sealed record ListBaseDataListDto(
    List<CategoryItemDto> Categories,
    List<Lookups.LookupOptionDto> Brands,
    List<Lookups.LookupOptionDto> Units,
    List<Lookups.LookupOptionDto> Warehouses,
    List<ExpenseTypeOptionDto> ExpenseTypes,
    List<Lookups.LookupOptionDto> Areas);

public sealed class ListBaseDataQueryHandler(
    IRepository<Category> categories,
    IRepository<Brand> brands,
    IRepository<UnitOfMeasure> units,
    IRepository<Warehouse> warehouses,
    IRepository<ExpenseType> expenseTypes,
    IRepository<Area> areas)
    : IRequestHandler<ListBaseDataQuery, Result<ListBaseDataListDto>>
{
    public async Task<Result<ListBaseDataListDto>> Handle(ListBaseDataQuery request, CancellationToken ct)
    {
        var activeOnly = await categories.Query()
            .Where(x => !x.IsDeleted)
            .Select(x => new CategoryItemDto(
                x.Id, x.Code, x.Name, x.ParentId, x.Parent != null ? x.Parent.Name : null, x.IsActive))
            .ToListAsync(ct);

        var result = new ListBaseDataListDto(
            activeOnly,
            await brands.Query().Where(x => !x.IsDeleted).OrderBy(x => x.Name)
                .Select(x => new Lookups.LookupOptionDto(x.Id, x.Code, x.Name)).ToListAsync(ct),
            await units.Query().Where(x => !x.IsDeleted).OrderBy(x => x.Name)
                .Select(x => new Lookups.LookupOptionDto(x.Id, null, x.Name)).ToListAsync(ct),
            await warehouses.Query().Where(x => !x.IsDeleted).OrderBy(x => x.Name)
                .Select(x => new Lookups.LookupOptionDto(x.Id, x.Code, x.Name)).ToListAsync(ct),
            await expenseTypes.Query().Where(x => !x.IsDeleted).OrderBy(x => x.Name)
                .Select(x => new ExpenseTypeOptionDto(x.Id, x.Name, x.AccountId)).ToListAsync(ct),
            await areas.Query().Where(x => !x.IsDeleted).OrderBy(x => x.Name)
                .Select(x => new Lookups.LookupOptionDto(x.Id, x.Code, x.Name)).ToListAsync(ct));

        return Result<ListBaseDataListDto>.Success(result);
    }
}