using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.StockTransfers;

public sealed record ReceiveStockTransferCommand(Guid Id) : IRequest<Result<StockTransferDto>>;

public sealed class ReceiveStockTransferCommandHandler(
    IRepository<StockTransfer> transfers,
    IRepository<Item> items,
    IRepository<ItemWarehouseStock> warehouseStocks,
    IRepository<InventoryCostConsumption> consumptions,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IFifoCostService fifoCost)
    : IRequestHandler<ReceiveStockTransferCommand, Result<StockTransferDto>>
{
    public async Task<Result<StockTransferDto>> Handle(ReceiveStockTransferCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated
            || !currentUser.UserId.HasValue
            || !currentUser.HasPermission(SystemPermission.StockTransfers))
        {
            return Result<StockTransferDto>.Failure("لا تملك صلاحية استلام تحويل المخزون.");
        }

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

        if (transfer.Status != StockTransferStatus.Sent)
        {
            return Result<StockTransferDto>.Failure("لا يمكن استلام تحويل لم يُرسل بعد.");
        }

        var lineItems = await items.Query()
            .Include(i => i.Stocks)
            .Where(i => transfer.Items.Select(x => x.ItemId).Contains(i.Id))
            .ToListAsync(ct);
        var itemLookup = lineItems.ToDictionary(i => i.Id);

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            foreach (var line in transfer.Items)
            {
                if (!itemLookup.TryGetValue(line.ItemId, out var item))
                {
                    throw new InvalidOperationException("أحد الأصناف غير موجود لاستلام التحويل.");
                }

                var stock = item.Stocks.FirstOrDefault(s => s.WarehouseId == transfer.ToWarehouseId);
                if (stock is null)
                {
                    warehouseStocks.Add(item.AddStock(transfer.ToWarehouseId));
                }

                item.AdjustStock(
                    transfer.ToWarehouseId,
                    line.Quantity,
                    StockMovementType.TransferIn,
                    reference: transfer.Number);

                // طبقة مخزن الوجهة بتتفتح بتكلفة الشحنة نفسها (اللي اتسحبت من طبقات المصدر).
                var shipped = await consumptions.Query()
                    .Where(c => c.SourceLineId == line.Id && c.SourceType == "StockTransferIssue")
                    .ToListAsync(ct);

                var shippedQuantity = shipped.Sum(c => c.Quantity);
                var shippedCost = shipped.Sum(c => c.Quantity * c.UnitCost);
                var unitCost = shippedQuantity > 0m
                    ? Math.Round(shippedCost / shippedQuantity, 4, MidpointRounding.AwayFromZero)
                    : item.AverageCost;

                fifoCost.AddLayer(
                    line.ItemId,
                    transfer.ToWarehouseId,
                    line.Quantity,
                    unitCost,
                    DateTime.Now,
                    "StockTransferReceipt",
                    transfer.Id,
                    transfer.Number);
            }

            transfer.Receive();
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is DbUpdateException { } && ex is not DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            unitOfWork.ClearChanges();
            return Result<StockTransferDto>.Failure(ex is InvalidOperationException ? ex.Message : "تعذر حفظ حركة الاستلام.");
        }

        var names = itemLookup.ToDictionary(i => i.Key, i => i.Value.Name);
        return Result<StockTransferDto>.Success(StockTransferMapper.ToDto(transfer, names));
    }
}
