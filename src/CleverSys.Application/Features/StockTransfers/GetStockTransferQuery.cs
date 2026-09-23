using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.StockTransfers;

public sealed record GetStockTransferQuery(Guid Id) : IRequest<Result<StockTransferDto>>;

public sealed class GetStockTransferQueryHandler(
    IRepository<StockTransfer> transfers,
    IRepository<Item> items)
    : IRequestHandler<GetStockTransferQuery, Result<StockTransferDto>>
{
    public async Task<Result<StockTransferDto>> Handle(GetStockTransferQuery request, CancellationToken ct)
    {
        var transfer = await transfers.Query()
            .Include(t => t.FromWarehouse)
            .Include(t => t.ToWarehouse)
            .Include(t => t.Items)
            .Where(t => t.Id == request.Id && !t.IsDeleted)
            .FirstOrDefaultAsync(ct);

        if (transfer is null)
        {
            return Result<StockTransferDto>.Failure("التحويل غير موجود.");
        }

        var itemIds = transfer.Items.Select(x => x.ItemId).ToList();
        var itemNames = await items.Query()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Name })
            .ToDictionaryAsync(i => i.Id, i => i.Name, ct);

        return Result<StockTransferDto>.Success(StockTransferMapper.ToDto(transfer, itemNames));
    }
}