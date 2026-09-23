using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Items;

public sealed record GetItemQuery(Guid Id) : IRequest<Result<ItemDto>>;

public sealed class GetItemQueryHandler(IRepository<Item> items)
    : IRequestHandler<GetItemQuery, Result<ItemDto>>
{
    public async Task<Result<ItemDto>> Handle(GetItemQuery request, CancellationToken ct)
    {
        var item = await items.Query()
            .AsNoTracking()
            .Include(i => i.Barcodes)
            .Include(i => i.Units).ThenInclude(u => u.UnitOfMeasure)
            .Include(i => i.Stocks).ThenInclude(s => s.Warehouse)
            .FirstOrDefaultAsync(i => i.Id == request.Id && !i.IsDeleted, ct);

        if (item is null)
        {
            return Result<ItemDto>.Failure("الصنف غير موجود.");
        }

        return Result<ItemDto>.Success(ItemMapper.ToDto(item));
    }
}