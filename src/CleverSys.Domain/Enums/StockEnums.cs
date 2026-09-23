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
}