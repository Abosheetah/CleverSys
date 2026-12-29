using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.StockTransfers;

/// <summary>بند استلام: البند والكمية اللي وصلت منه (الاستلام الجزئي مسموح).</summary>
public sealed record StockTransferReceiptLine(Guid LineId, decimal Quantity);

/// <summary>
/// استلام تحويل مخزون — كامل أو جزئي.
/// Lines = null معناه استلام كل المتبقي في كل البنود (زي الأول بالظبط).
/// Lines موجودة معناه استلام الأصناف اللي وصلت بس، والتحويل يفضل «مُرسل»
/// لحد ما كل بنوده تتستلم، ساعتها بس بيتقفل «مستلم».
/// </summary>
public sealed record ReceiveStockTransferCommand(
    Guid Id,
    List<StockTransferReceiptLine>? Lines = null)
    : IRequest<Result<StockTransferDto>>;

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
            // الكمية المستلمة لكل بند: كل المتبقي لو الطلب مش محدد بنود،
            // أو اللي اتبعت في الطلب (واللي مش مذكور يفضل مستني).
            var requested = request.Lines is { Count: > 0 }
                ? request.Lines
                    .GroupBy(l => l.LineId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity))
                : null;

            if (requested is not null)
            {
                var unknown = requested.Keys
                    .Where(id => transfer.Items.All(l => l.Id != id))
                    .ToList();

                if (unknown.Count > 0)
                {
                    throw new InvalidOperationException("في بند مش تابع للتحويل ده.");
                }
            }

            foreach (var line in transfer.Items)
            {
                var receiving = requested is null
                    ? line.RemainingQuantity
                    : requested.GetValueOrDefault(line.Id, 0m);

                if (receiving <= 0m)
                {
                    continue;
                }

                if (!itemLookup.TryGetValue(line.ItemId, out var item))
                {
                    throw new InvalidOperationException("أحد الأصناف غير موجود لاستلام التحويل.");
                }

                var stock = item.Stocks.FirstOrDefault(s => s.WarehouseId == transfer.ToWarehouseId);
                if (stock is null)
                {
                    warehouseStocks.Add(item.AddStock(transfer.ToWarehouseId));
                }

                line.Receive(receiving);

                item.AdjustStock(
                    transfer.ToWarehouseId,
                    receiving,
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
                    receiving,
                    unitCost,
                    DateTime.Now,
                    "StockTransferReceipt",
                    transfer.Id,
                    transfer.Number);
            }

            // التحويل مايتقفلش «مستلم» غير لما كل بنوده توصل — الاستلام الجزئي بيسيبه مفتوح.
            if (transfer.AllLinesReceived)
            {
                transfer.Receive();
            }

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
