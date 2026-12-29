namespace CleverSys.Api.Contracts;

// ── الصلاحية من الموبايل ─────────────────────────────────────────────────

/// <summary>صنف قرب ينتهي أو انتهى: التاريخ والحالة والمتاح في المخزن.</summary>
public sealed record ApiExpiringItemDto(
    Guid ItemId,
    string Code,
    string Name,
    DateOnly? ProductionDate,
    DateOnly? ExpiryDate,
    int? DaysLeft,
    string Status,
    decimal AvailableQuantity,
    bool IsActive);

/// <summary>طلب تعديل تواريخ الصلاحية لصنف.</summary>
public sealed record ApiItemExpiryRequest(DateOnly? ProductionDate, DateOnly? ExpiryDate);
