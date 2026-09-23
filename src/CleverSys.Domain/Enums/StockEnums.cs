namespace CleverSys.Domain.Enums;

public enum StockMovementType
{
    Opening = 0,
    PurchaseReceipt = 1,
    SalesIssue = 2,
    SalesReturn = 3,
    PurchaseReturn = 4,
    PositiveAdjustment = 5,
    NegativeAdjustment = 6,
    Wastage = 7,
    TransferOut = 8,
    TransferIn = 9,
}

public enum StockTransferStatus
{
    Draft = 0,
    Sent = 1,
    Received = 2,
    Cancelled = 3,
}