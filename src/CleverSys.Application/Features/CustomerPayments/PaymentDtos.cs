using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.CustomerPayments;

public sealed record CustomerPaymentDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerName,
    DateTime PaymentDate,
    decimal Amount,
    PaymentMethod PaymentMethod,
    CustomerPaymentAllocationMode Mode,
    decimal AllocatedTotal,
    Guid? JournalEntryId,
    string? Notes,
    List<PaymentAllocationDto> Allocations);

public sealed record PaymentAllocationDto(
    Guid Id,
    string InvoiceNumber,
    decimal AllocatedAmount,
    bool IsReconciled);

public sealed record CustomerPaymentListItemDto(
    Guid Id,
    string Number,
    string CustomerName,
    DateTime PaymentDate,
    decimal Amount,
    CustomerPaymentAllocationMode Mode,
    bool IsFullyAllocated,
    string? CreatedBy = null,
    bool IsFromMobile = false);

public sealed record CustomerBalanceDto(
    Guid CustomerId,
    string CustomerName,
    decimal TotalBalance,
    decimal TotalUnallocatedPayments);

public sealed record OpenInvoiceDto(
    Guid InvoiceId,
    string InvoiceNumber,
    DateTime InvoiceDate,
    decimal RemainingAmount);

public sealed record CreatePaymentAllocationRequest(
    Guid InvoiceId,
    decimal Amount);

public sealed record CreateCustomerPaymentCommandRequest(
    Guid CustomerId,
    DateTime PaymentDate,
    decimal Amount,
    PaymentMethod PaymentMethod,
    CustomerPaymentAllocationMode Mode,
    Guid? CashierShiftId,
    string? Notes,
    List<CreatePaymentAllocationRequest> Allocations);

