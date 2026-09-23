using CleverSys.Application.Abstractions;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;

namespace CleverSys.Application.Features.CustomerLedgerModule;

public sealed record GetCustomerSummaryQuery(Guid CustomerId, DateTime FromDate, DateTime ToDate)
    : IRequest<Result<CustomerSummaryDto>>;

public sealed class GetCustomerSummaryQueryHandler(
    IPartnerLedgerService partnerLedger)
    : IRequestHandler<GetCustomerSummaryQuery, Result<CustomerSummaryDto>>
{
    public async Task<Result<CustomerSummaryDto>> Handle(GetCustomerSummaryQuery request, CancellationToken ct)
    {
        var ledgerResult = await partnerLedger.GetCustomerLedgerAsync(request.CustomerId, request.FromDate, request.ToDate, ct);
        if (!ledgerResult.IsSuccess)
        {
            return Result<CustomerSummaryDto>.Failure(ledgerResult.Error!);
        }

        var balanceResult = await partnerLedger.GetCustomerBalanceAsync(request.CustomerId, ct);
        if (!balanceResult.IsSuccess)
        {
            return Result<CustomerSummaryDto>.Failure(balanceResult.Error!);
        }

        var entries = ledgerResult.Value!.Entries;

        var totalSales = entries
            .Where(e => e.EntryType == LedgerEntryType.Invoice || e.EntryType == LedgerEntryType.DebitNote)
            .Sum(e => e.Debit);

        var totalCollections = entries
            .Where(e => e.EntryType == LedgerEntryType.Payment || e.EntryType == LedgerEntryType.CreditNote
                        || e.EntryType == LedgerEntryType.Return)
            .Sum(e => e.Credit);

        return Result<CustomerSummaryDto>.Success(
            new CustomerSummaryDto(totalSales, totalCollections, balanceResult.Value!));
    }
}