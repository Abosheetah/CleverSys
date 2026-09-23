using CleverSys.Application.Features.CustomerLedgerModule;

namespace CleverSys.Application.Features.SupplierLedgerModule;

public sealed record SupplierLedgerDto(
    Guid SupplierId,
    string SupplierName,
    decimal OpeningBalance,
    IReadOnlyList<LedgerEntryDto> Entries,
    decimal FinalBalance);

public sealed record SupplierSummaryDto(
    decimal TotalPurchases,
    decimal TotalPayments,
    decimal NetBalance);