using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.SalesNotes;

public sealed record SalesDebitNoteLineDto(
    Guid Id,
    Guid? SalesInvoiceItemId,
    Guid ItemId,
    string? ItemName,
    string? UnitName,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record SalesDebitNoteDto(
    Guid Id,
    string Number,
    DateTime NoteDate,
    Guid? SalesInvoiceId,
    string? InvoiceNumber,
    Guid CustomerId,
    string? CustomerName,
    string ReasonForIssue,
    decimal SubTotal,
    decimal TaxRate,
    decimal TaxAmount,
    decimal Total,
    NoteStatus Status,
    NoteSettlementState SettlementState,
    Guid? PostedByUserId,
    DateTime? PostedAt,
    Guid? ReversalNoteId,
    Guid? SettlementJournalEntryId,
    List<SalesDebitNoteLineDto> Items);

public sealed record SalesDebitNoteListItemDto(
    Guid Id,
    string Number,
    DateTime NoteDate,
    string? InvoiceNumber,
    string? CustomerName,
    decimal Total,
    decimal TaxAmount,
    NoteStatus Status,
    NoteSettlementState SettlementState);

public sealed record SalesCreditNoteLineDto(
    Guid Id,
    Guid? SalesInvoiceItemId,
    Guid ItemId,
    string? ItemName,
    string? UnitName,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record SalesCreditNoteDto(
    Guid Id,
    string Number,
    DateTime NoteDate,
    Guid? SalesInvoiceId,
    string? InvoiceNumber,
    Guid? SalesReturnId,
    string? ReturnNumber,
    Guid CustomerId,
    string? CustomerName,
    string ReasonForIssue,
    decimal SubTotal,
    decimal TaxRate,
    decimal TaxAmount,
    decimal Total,
    NoteStatus Status,
    NoteSettlementState SettlementState,
    Guid? PostedByUserId,
    DateTime? PostedAt,
    Guid? ReversalNoteId,
    Guid? SettlementJournalEntryId,
    List<SalesCreditNoteLineDto> Items);

public sealed record SalesCreditNoteListItemDto(
    Guid Id,
    string Number,
    DateTime NoteDate,
    string? InvoiceNumber,
    string? CustomerName,
    decimal Total,
    decimal TaxAmount,
    NoteStatus Status,
    NoteSettlementState SettlementState);

public sealed record InvoiceItemForCreditNoteDto(
    Guid SalesInvoiceItemId,
    Guid ItemId,
    string? ItemName,
    string? UnitName,
    decimal Quantity,
    decimal CreditableQuantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record InvoiceForCreditNoteDto(
    Guid InvoiceId,
    string InvoiceNumber,
    DateTime InvoiceDate,
    string? CustomerName,
    decimal Total,
    decimal PaidAmount,
    decimal ReturnedAmount,
    decimal DebitNoteAmount,
    decimal CreditNoteAmount,
    decimal RemainingAmount,
    List<InvoiceItemForCreditNoteDto> Items);

public sealed record InvoiceForDebitNoteDto(
    Guid InvoiceId,
    string InvoiceNumber,
    DateTime InvoiceDate,
    string? CustomerName,
    decimal Total,
    decimal PaidAmount,
    decimal ReturnedAmount,
    decimal CreditNoteAmount,
    decimal DebitNoteAmount,
    decimal RemainingAmount);

public sealed record SalesDebitNoteItemRequest(
    Guid? SalesInvoiceItemId,
    Guid ItemId,
    Guid ItemUnitId,
    decimal Quantity,
    decimal UnitPrice);

public sealed record SalesCreditNoteItemRequest(
    Guid? SalesInvoiceItemId,
    Guid ItemId,
    Guid ItemUnitId,
    decimal Quantity,
    decimal UnitPrice);