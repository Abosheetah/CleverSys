using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.StockTransfers;

public sealed record CancelStockTransferCommand(Guid Id) : IRequest<Result<StockTransferDto>>;

public sealed class CancelStockTransferCommandHandler(
    IRepository<StockTransfer> transfers,
    IRepository<Item> items,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : IRequestHandler<CancelStockTransferCommand, Result<StockTransferDto>>
{
    public async Task<Result<StockTransferDto>> Handle(CancelStockTransferCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated
            || !currentUser.UserId.HasValue
            || !currentUser.HasPermission(SystemPermission.StockTransfers))
        {
            return Result<StockTransferDto>.Failure("لا تملك صلاحية إلغاء تحويل المخزون.");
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

        if (transfer.Status == StockTransferStatus.Received)
        {
            return Result<StockTransferDto>.Failure("لا يمكن إلغاء تحويل تم استلامه بالفعل — أنشئ تحويلاً عكسياً إن لزم.");
        }

        if (transfer.Status == StockTransferStatus.Cancelled)
        {
            return Result<StockTransferDto>.Failure("هذا التحويل ملغي بالفعل.");
        }

        var wasSent = transfer.Status == StockTransferStatus.Sent;
        var lineItems = await items.Query()
            .Include(i => i.Stocks)
            .Where(i => transfer.Items.Select(x => x.ItemId).Contains(i.Id))
            .ToListAsync(ct);
        var itemLookup = lineItems.ToDictionary(i => i.Id);

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            if (wasSent)
            {
                foreach (var line in transfer.Items)
                {
                    if (!itemLookup.TryGetValue(line.ItemId, out var item))
                    {
                        throw new InvalidOperationException("أحد الأصناف غير موجود لإلغاء التحويل.");
                    }

                    item.AdjustStock(
                        transfer.FromWarehouseId,
                        line.Quantity,
                        StockMovementType.TransferIn,
                        reference: transfer.Number);
                }
            }

            transfer.Cancel();
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is DbUpdateException { } && ex is not DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            unitOfWork.ClearChanges();
            return Result<StockTransferDto>.Failure(ex is InvalidOperationException ? ex.Message : "تعذر حفظ إلغاء التحويل.");
        }

        var names = itemLookup.ToDictionary(i => i.Key, i => i.Value.Name);
        return Result<StockTransferDto>.Success(StockTransferMapper.ToDto(transfer, names));
    }
}