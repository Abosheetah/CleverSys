using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Application.Features.Reports;

public record CustomerStatementRequest(
    Guid CustomerId,
    DateTime? FromDate = null,
    DateTime? ToDate = null);

public record CustomerStatementResponse(
    Guid CustomerId,
    string CustomerName,
    decimal OpeningBalance,
    List<StatementLine> Lines,
    decimal ClosingBalance);

public record StatementLine(
    DateTime Date,
    string Reference,
    string Description,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance);
