using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.Purchases;

public sealed record PurchaseInvoiceItemDto(
    Guid Id,
    Guid ItemId,
    string ItemName,
    string UnitName,
    decimal Quantity,
    decimal UnitCost,
    decimal DiscountAmount,
    decimal LineTotal);

public sealed record PurchaseInvoiceDto(
    Guid Id,
    string Number,
    DateTime InvoiceDate,
    Guid? SupplierId,
    string? SupplierName,
    Guid? WarehouseId,
    string? WarehouseName,
    PaymentType PaymentType,
    InvoiceStatus Status,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal Total,
    decimal PaidAmount,
    decimal RemainingAmount,
    List<PurchaseInvoiceItemDto> Items);

public sealed record PurchaseInvoiceListItemDto(
    Guid Id,
    string Number,
    DateTime InvoiceDate,
    string? SupplierName,
    string? WarehouseName,
    PaymentType PaymentType,
    InvoiceStatus Status,
    decimal Total,
    decimal PaidAmount,
    decimal RemainingAmount,
    decimal ReturnedAmount,
    int ItemsCount);