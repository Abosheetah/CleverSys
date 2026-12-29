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

// ── مستند تالف (بضاعة تالفة) ──────────────────────────────────────────────

/// <summary>بند في مستند التالف: الصنف والكمية (بالإضافة لتكلفة اختيارية).</summary>
public sealed record ApiDamageLineRequest(Guid ItemId, decimal Quantity, decimal UnitCost = 0);

/// <summary>
/// طلب مستند تالف من الموبايل: السبب إلزامي — التالف خسارة لازم تتشرح،
/// والمخزن لازم يتحدد، والبنود لازم تكون كمية موجبة.
/// </summary>
public sealed record ApiDamageRequest(
    Guid WarehouseId,
    string Reason,
    string? Notes,
    IReadOnlyList<ApiDamageLineRequest> Items,
    DateTime? DamageDate = null);

/// <summary>مستند تالف في القايمة.</summary>
public sealed record ApiDamageDocumentDto(
    Guid Id,
    string Number,
    DateTime AdjustmentDate,
    string WarehouseName,
    decimal TotalValue,
    string? Reason,
    int LineCount);

// ── تحويلات المخزون: الاستلام الجزئي ──────────────────────────────────────

/// <summary>بند في قايمة تحويل: الصنف والكمية المرسلة والمستلمة والمتبقي.</summary>
public sealed record ApiTransferLineDto(
    Guid LineId,
    Guid ItemId,
    string ItemName,
    decimal Quantity,
    decimal ReceivedQuantity,
    decimal RemainingQuantity);

/// <summary>تحويل مخزون جاهز للاستلام: من مخزن لإيه، وحالته وبنوده.</summary>
public sealed record ApiTransferDto(
    Guid Id,
    string Number,
    DateTime TransferDate,
    string FromWarehouseName,
    string ToWarehouseName,
    string Status,
    string StatusName,
    string? Notes,
    IReadOnlyList<ApiTransferLineDto> Lines);

/// <summary>طلب استلام بند أو أكتر بكميات محددة (الاستلام الجزئي).</summary>
public sealed record ApiTransferReceiveLineRequest(Guid LineId, decimal Quantity);

/// <summary>طلب استلام تحويل: بنود بكميات، أو فاضي معناه استلام كل المتبقي.</summary>
public sealed record ApiTransferReceiveRequest(IReadOnlyList<ApiTransferReceiveLineRequest>? Lines);
