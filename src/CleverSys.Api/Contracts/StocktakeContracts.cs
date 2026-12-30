using CleverSys.Application.Features.Stocktakes;

namespace CleverSys.Api.Contracts;

// ── الجرد الأعمى من الموبايل ──────────────────────────────────────────────

/// <summary>بند جرد للعامل: الكمية المعدودة بس (رصيد النظام بيتشال طول العد).</summary>
public sealed record ApiStocktakeLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    decimal CountedQuantity,
    decimal? SystemQuantity,
    decimal? Variance);

/// <summary>جلسة جرد للشاشة: الحالة والبنود، والفرق بيظهر بعد التسليم للمالك.</summary>
public sealed record ApiStocktakeDto(
    Guid Id,
    string Number,
    Guid WarehouseId,
    string WarehouseName,
    string Status,
    string StatusName,
    DateTime StartedAt,
    DateTime? SubmittedAt,
    DateTime? ApprovedAt,
    string? ApprovalReason,
    bool HasVariance,
    IReadOnlyList<ApiStocktakeLineDto> Lines);

/// <summary>بدء جلسة جرد.</summary>
public sealed record ApiStocktakeStartRequest(Guid WarehouseId, string? Notes = null);

/// <summary>تسجيل عدّ صنف.</summary>
public sealed record ApiStocktakeCountRequest(Guid ItemId, decimal CountedQuantity);

/// <summary>اعتماد المالك — السبب إلزامي لو فيه فرق.</summary>
public sealed record ApiStocktakeApproveRequest(string? Reason);

public static class StocktakeApiMapper
{
    public static ApiStocktakeDto ToApi(StocktakeDto dto) => new(
        dto.Id,
        dto.Number,
        dto.WarehouseId,
        dto.WarehouseName ?? string.Empty,
        dto.Status.ToString(),
        dto.StatusName,
        dto.StartedAt,
        dto.SubmittedAt,
        dto.ApprovedAt,
        dto.ApprovalReason,
        dto.HasVariance,
        dto.Lines
            .Select(l => new ApiStocktakeLineDto(
                l.Id,
                l.ItemId,
                l.ItemCode ?? string.Empty,
                l.ItemName ?? string.Empty,
                l.CountedQuantity,
                l.SystemQuantity,
                l.Variance))
            .ToList());
}
