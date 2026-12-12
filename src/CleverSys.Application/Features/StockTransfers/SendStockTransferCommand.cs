using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.StockTransfers;

public sealed record SendStockTransferCommand(Guid Id) : IRequest<Result<StockTransferDto>>;

public sealed class SendStockTransferCommandHandler(
    IRepository<StockTransfer> transfers,
    IRepository<Item> items,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IFifoCostService fifoCost)
    : IRequestHandler<SendStockTransferCommand, Result<StockTransferDto>>
{
    public async Task<Result<StockTransferDto>> Handle(SendStockTransferCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated
            || !currentUser.UserId.HasValue
            || !currentUser.HasPermission(SystemPermission.StockTransfers))
        {
            return Result<StockTransferDto>.Failure("لا تملك صلاحية شحن تحويل المخزون.");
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

        if (transfer.Status != StockTransferStatus.Draft)
        {
            return Result<StockTransferDto>.Failure("لا يمكن شحن تحويل غير مسودة.");
        }

        var lineItems = await items.Query()
            .Include(i => i.Stocks)
            .Where(i => transfer.Items.Select(x => x.ItemId).Contains(i.Id))
            .ToListAsync(ct);
        var itemLookup = lineItems.ToDictionary(i => i.Id);

        foreach (var line in transfer.Items)
        {
            if (!itemLookup.TryGetValue(line.ItemId, out var item))
            {
                return Result<StockTransferDto>.Failure("أحد الأصناف غير موجود لشحن التحويل.");
            }

            var stock = item.Stocks.FirstOrDefault(s => s.WarehouseId == transfer.FromWarehouseId);
            if (stock is null)
            {
                return Result<StockTransferDto>.Failure(
                    $"الصنف «{item.Name}» غير مسجّل في مخزن المصدر — لا يمكن الشحن.");
            }

            if (line.Quantity > stock.AvailableQuantity)
            {
                return Result<StockTransferDto>.Failure(
                    $"الكمية المتاحة للصنف «{item.Name}» في مخزن المصدر غير كافية ({stock.AvailableQuantity:N0}).");
            }
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            foreach (var line in transfer.Items)
            {
                var sentItem = itemLookup[line.ItemId];
                sentItem.AdjustStock(
                    transfer.FromWarehouseId,
                    -line.Quantity,
                    StockMovementType.TransferOut,
                    reference: transfer.Number);

                // الشحن بيسحب من أقدم طبقات مخزن المصدر، والتكلفة اللي خرجت بيها
                // بتتحفظ على سطر التحويل عشان الاستلام يفتح طبقة بنفس التكلفة.
                var consumed = await fifoCost.ConsumeAsync(
                    line.ItemId,
                    transfer.FromWarehouseId,
                    line.Quantity,
                    sentItem.AverageCost,
                    "StockTransferIssue",
                    DateTime.Now,
                    transfer.Id,
                    line.Id,
                    ct);

                if (!consumed.IsSuccess)
                {
                    throw new InvalidOperationException(consumed.Error!);
                }
            }

            transfer.Ship();
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is DbUpdateException { } && ex is not DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            unitOfWork.ClearChanges();
            return Result<StockTransferDto>.Failure(ex is InvalidOperationException ? ex.Message : "تعذر حفظ حركة الشحن.");
        }

        var names = itemLookup.ToDictionary(i => i.Key, i => i.Value.Name);
        return Result<StockTransferDto>.Success(StockTransferMapper.ToDto(transfer, names));
    }
}
