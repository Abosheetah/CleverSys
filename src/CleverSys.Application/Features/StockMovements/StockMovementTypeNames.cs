using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.StockMovements;

/// <summary>
/// الأسماء العربية لأنواع حركات المخزون لعرضها في السجلات والتقارير.
/// </summary>
public static class StockMovementTypeNames
{
    public static string Name(StockMovementType type) => type switch
    {
        StockMovementType.Opening => "افتتاحي",
        StockMovementType.PurchaseReceipt => "مشتريات",
        StockMovementType.SalesIssue => "مبيعات",
        StockMovementType.SalesReturn => "مردود مبيعات",
        StockMovementType.PurchaseReturn => "مردود شراء",
        StockMovementType.PositiveAdjustment => "تسوية (زيادة)",
        StockMovementType.NegativeAdjustment => "تسوية (نقص)",
        StockMovementType.Wastage => "بضاعة تالفة",
        _ => type.ToString(),
    };
}