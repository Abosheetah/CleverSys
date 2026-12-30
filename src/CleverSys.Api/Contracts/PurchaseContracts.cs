using CleverSys.Application.Features.Purchases;

namespace CleverSys.Api.Contracts;

// ── استلام مشتريات من الموبايل ────────────────────────────────────────────

/// <summary>بند استلام: الصنف والوحدة والكمية اللي وصلت وسعرها (قابلة للتعديل عن الطلب).</summary>
public sealed record ApiPurchaseReceiveLine(
    Guid ItemId,
    Guid ItemUnitId,
    decimal Quantity,
    decimal UnitCost,
    decimal DiscountAmount = 0);

/// <summary>
/// استلام مشتريات: اللي وصل غير اللي اتطلب — الكميات والأسعار بتتعدل هنا،
/// والسيرفر بيعمل فاتورة شراء عادية بتمر على نفس أمر الشراء الموجود.
/// </summary>
public sealed record ApiPurchaseReceiveRequest(
    Guid SupplierId,
    Guid WarehouseId,
    string PaymentType,
    decimal PaidAmount,
    string? Notes,
    IReadOnlyList<ApiPurchaseReceiveLine> Items,
    DateTime? InvoiceDate = null);

public sealed record ApiPurchaseInvoiceLineDto(
    Guid ItemId,
    string ItemName,
    string UnitName,
    decimal Quantity,
    decimal UnitCost,
    decimal LineTotal);

/// <summary>فاتورة شراء في القايمة (للاستلام والمتابعة).</summary>
public sealed record ApiPurchaseInvoiceDto(
    Guid Id,
    string Number,
    DateTime InvoiceDate,
    string SupplierName,
    string WarehouseName,
    string PaymentType,
    decimal Total,
    decimal PaidAmount,
    decimal RemainingAmount,
    IReadOnlyList<ApiPurchaseInvoiceLineDto> Lines);

public static class PurchaseApiMapper
{
    public static ApiPurchaseInvoiceDto ToApi(PurchaseInvoiceDto dto) => new(
        dto.Id,
        dto.Number,
        dto.InvoiceDate,
        dto.SupplierName ?? string.Empty,
        dto.WarehouseName ?? string.Empty,
        dto.PaymentType.ToString(),
        dto.Total,
        dto.PaidAmount,
        dto.RemainingAmount,
        dto.Items
            .Select(i => new ApiPurchaseInvoiceLineDto(
                i.ItemId,
                i.ItemName,
                i.UnitName,
                i.Quantity,
                i.UnitCost,
                i.LineTotal))
            .ToList());
}
