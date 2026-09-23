using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.StockTransfers;

public sealed record StockTransferLineRequest(Guid ItemId, decimal Quantity);

public sealed record StockTransferItemDto(Guid Id, Guid ItemId, string? ItemName, decimal Quantity);

public sealed record StockTransferDto(
    Guid Id,
    string Number,
    DateTime TransferDate,
    Guid FromWarehouseId,
    string? FromWarehouseName,
    Guid ToWarehouseId,
    string? ToWarehouseName,
    StockTransferStatus Status,
    string? StatusName,
    string? Notes,
    DateTime? ShippedAt,
    DateTime? ReceivedAt,
    List<StockTransferItemDto> Items);

public sealed record StockTransferListItemDto(
    Guid Id,
    string Number,
    DateTime TransferDate,
    string? FromWarehouseName,
    string? ToWarehouseName,
    StockTransferStatus Status,
    string? StatusName,
    int ItemCount,
    string? Notes,
    string? CreatedBy);

public static class StockTransferStatusNames
{
    public static string Name(StockTransferStatus status) => status switch
    {
        StockTransferStatus.Draft => "مسودة",
        StockTransferStatus.Sent => "مُرسل",
        StockTransferStatus.Received => "مستلم",
        StockTransferStatus.Cancelled => "ملغي",
        _ => status.ToString(),
    };
}

public static class StockTransferMapper
{
    public static StockTransferDto ToDto(
        StockTransfer transfer,
        Dictionary<Guid, string> itemNames,
        string? fromWarehouseName = null,
        string? toWarehouseName = null) =>
        new(
            transfer.Id,
            transfer.Number,
            transfer.TransferDate,
            transfer.FromWarehouseId,
            fromWarehouseName ?? transfer.FromWarehouse?.Name,
            transfer.ToWarehouseId,
            toWarehouseName ?? transfer.ToWarehouse?.Name,
            transfer.Status,
            StockTransferStatusNames.Name(transfer.Status),
            transfer.Notes,
            transfer.ShippedAt,
            transfer.ReceivedAt,
            transfer.Items
                .Select(x => new StockTransferItemDto(
                    x.Id,
                    x.ItemId,
                    itemNames.GetValueOrDefault(x.ItemId),
                    x.Quantity))
                .ToList());
}