using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;

namespace CleverSys.Application.Features.CustomerLedgerModule;

public sealed record LedgerEntryDto(
    Guid Id,
    DateTime TransactionDate,
    string ReferenceNumber,
    string Description,
    LedgerEntryType EntryType,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance,
    bool IsReconciled);

public sealed record CustomerLedgerDto(
    Guid CustomerId,
    string CustomerName,
    decimal OpeningBalance,
    IReadOnlyList<LedgerEntryDto> Entries,
    decimal FinalBalance);

public sealed record CustomerSummaryDto(
    decimal TotalSales,
    decimal TotalCollections,
    decimal NetBalance);
