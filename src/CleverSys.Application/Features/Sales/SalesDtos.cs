using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.Sales;

public sealed record SalesLineRequest(
    Guid ItemId,
    Guid ItemUnitId,
    decimal Quantity,
    decimal DefaultPrice,
    decimal FinalPrice,
    decimal DiscountAmount,
    string? ScannedBarcode = null,
    string? VariantDescription = null);

public sealed record SalesInvoiceItemDto(
    Guid Id,
    Guid ItemId,
    string ItemName,
    string ItemUnitName,
    decimal Quantity,
    decimal DefaultPrice,
    decimal FinalPrice,
    decimal DiscountAmount,
    decimal LineTotal,
    string? ScannedBarcode = null,
    string? VariantDescription = null);

public sealed record SalesInvoiceDto(
    Guid Id,
    string Number,
    DateTime InvoiceDate,
    Guid? CustomerId,
    string? CustomerName,
    Guid? WarehouseId,
    string? WarehouseName,
    PaymentType PaymentType,
    InvoiceStatus Status,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal InvoiceDiscountAmount,
    decimal Total,
    decimal ReturnedAmount,
    decimal PaidAmount,
    decimal DebitNoteAmount,
    decimal CreditNoteAmount,
    decimal RemainingAmount,
    List<SalesInvoiceItemDto> Items);

public sealed record SalesInvoiceListItemDto(
    Guid Id,
    string Number,
    DateTime InvoiceDate,
    string? CustomerName,
    string? WarehouseName,
    PaymentType PaymentType,
    InvoiceStatus Status,
    decimal Total,
    decimal ReturnedAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    int ItemsCount);

public sealed record SalesReturnLineRequest(Guid SalesInvoiceItemId, decimal Quantity);

public sealed record SalesReturnItemDto(
    Guid Id,
    Guid ItemId,
    string ItemName,
    string ItemUnitName,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record SalesReturnDto(
    Guid Id,
    string Number,
    DateTime ReturnDate,
    PaymentType PaymentType,
    decimal Total,
    string? Notes,
    List<SalesReturnItemDto> Items);