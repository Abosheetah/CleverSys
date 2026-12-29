namespace CleverSys.Api.Contracts;

// ── حركة المخزون (قراءة من الموبايل) ──────────────────────────────────────

/// <summary>سطر حركة مخزون: صنف ومخزن ونوع الحركة والكمية والتاريخ.</summary>
public sealed record ApiStockMovementDto(
    Guid Id,
    DateTime OccurredAt,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string WarehouseName,
    string MovementType,
    string TypeName,
    decimal QuantityDelta,
    string? Reference,
    string? CreatedBy);

/// <summary>حركة المخزون مع ملخص داخل/خارج وصافي الحركة.</summary>
public sealed record ApiStockMovementsDto(
    decimal InTotal,
    decimal OutTotal,
    decimal NetDelta,
    IReadOnlyList<ApiStockMovementDto> Rows);
