using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Application.Features.Reports;

public record GetCustomerStatementQuery : IRequest<CustomerStatementResponse>
{
    public CustomerStatementRequest Request { get; init; } = null!;
}

public class GetCustomerStatementQueryHandler(IPartnerLedgerService partnerLedger)
    : IRequestHandler<GetCustomerStatementQuery, CustomerStatementResponse>
{
    public async Task<CustomerStatementResponse> Handle(GetCustomerStatementQuery request, CancellationToken cancellationToken)
    {
        var customerId = request.Request.CustomerId;
        var fromDate = request.Request.FromDate ?? DateTime.MinValue;
        var toDate = request.Request.ToDate ?? DateTime.MaxValue;

        var result = await partnerLedger.GetCustomerLedgerAsync(customerId, fromDate, toDate, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new Exception(result.Error);
        }

        var ledger = result.Value!;
        return new CustomerStatementResponse(
            customerId,
            ledger.PartnerName,
            ledger.OpeningBalance,
            ledger.Entries.Select(e => new StatementLine(
                e.TransactionDate,
                e.ReferenceNumber,
                DescribeCustomerEntry(e.EntryType),
                e.Debit,
                e.Credit,
                e.RunningBalance)).ToList(),
            ledger.FinalBalance);
    }

    private static string DescribeCustomerEntry(LedgerEntryType type) => type switch
    {
        LedgerEntryType.Invoice => "فاتورة",
        LedgerEntryType.Payment => "سند قبض",
        LedgerEntryType.Return => "مرتجع",
        LedgerEntryType.DebitNote => "إشعار مدين",
        LedgerEntryType.CreditNote => "إشعار دائن",
        LedgerEntryType.OpeningBalance => "رصيد افتتاحي",
        _ => "قيد",
    };
}