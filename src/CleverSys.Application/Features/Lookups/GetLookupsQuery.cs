using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Lookups;

public sealed record LookupOptionDto(Guid Id, string? Code, string Name);

public sealed record LookupsDto(
    List<LookupOptionDto> Categories,
    List<LookupOptionDto> Brands,
    List<LookupOptionDto> Currencies,
    List<LookupOptionDto> Areas,
    List<LookupOptionDto> Warehouses,
    List<LookupOptionDto> Units,
    List<LookupOptionDto> ExpenseTypes,
    List<LookupOptionDto> Suppliers);

public sealed record GetLookupsQuery : IRequest<Result<LookupsDto>>;

public sealed class GetLookupsQueryHandler(
    IRepository<Category> categories,
    IRepository<Brand> brands,
    IRepository<Currency> currencies,
    IRepository<Area> areas,
    IRepository<Warehouse> warehouses,
    IRepository<UnitOfMeasure> units,
    IRepository<ExpenseType> expenseTypes,
    IRepository<Supplier> suppliers)
    : IRequestHandler<GetLookupsQuery, Result<LookupsDto>>
{
    public async Task<Result<LookupsDto>> Handle(GetLookupsQuery request, CancellationToken ct)
    {
        var result = new LookupsDto(
            await categories.Query().Where(x => x.IsActive && !x.IsDeleted)
                     .OrderBy(x => x.Name)
                     .Select(x => new LookupOptionDto(x.Id, x.Code, x.Name)).ToListAsync(ct),
            await brands.Query().Where(x => x.IsActive && !x.IsDeleted)
                     .OrderBy(x => x.Name)
                     .Select(x => new LookupOptionDto(x.Id, x.Code, x.Name)).ToListAsync(ct),
            await currencies.Query().Where(x => x.IsActive && !x.IsDeleted)
                     .OrderBy(x => x.Code)
                     .Select(x => new LookupOptionDto(x.Id, x.Code, $"{x.Name} ({x.Symbol})")).ToListAsync(ct),
            await areas.Query().Where(x => x.IsActive && !x.IsDeleted)
                     .OrderBy(x => x.Name)
                     .Select(x => new LookupOptionDto(x.Id, x.Code, x.Name)).ToListAsync(ct),
            await warehouses.Query().Where(x => x.IsActive && !x.IsDeleted)
                     .OrderBy(x => x.Name)
                     .Select(x => new LookupOptionDto(x.Id, x.Code, x.Name)).ToListAsync(ct),
            await units.Query().Where(x => x.IsActive && !x.IsDeleted)
                     .OrderBy(x => x.Name)
                     .Select(x => new LookupOptionDto(x.Id, null, x.Name)).ToListAsync(ct),
            await expenseTypes.Query().Where(x => x.IsActive && !x.IsDeleted)
                     .OrderBy(x => x.Name)
                     .Select(x => new LookupOptionDto(x.Id, null, x.Name)).ToListAsync(ct),
            await suppliers.Query().Where(x => x.IsActive && !x.IsDeleted)
                     .OrderBy(x => x.Name)
                     .Select(x => new LookupOptionDto(x.Id, x.Code, $"{x.Name} — {x.CompanyName}")).ToListAsync(ct));

        return Result<LookupsDto>.Success(result);
    }
}