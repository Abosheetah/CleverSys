using CleverSys.Application.Abstractions;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using MediatR;

namespace CleverSys.Application.Features.CustomerLedgerModule;

public sealed record GetCustomerLedgerQuery(Guid CustomerId, DateTime FromDate, DateTime ToDate)
    : IRequest<Result<CustomerLedgerDto>>;

public sealed class GetCustomerLedgerQueryHandler(
    IPartnerLedgerService partnerLedger)
    : IRequestHandler<GetCustomerLedgerQuery, Result<CustomerLedgerDto>>
{
    public async Task<Result<CustomerLedgerDto>> Handle(GetCustomerLedgerQuery request, CancellationToken ct)
    {
        var result = await partnerLedger.GetCustomerLedgerAsync(request.CustomerId, request.FromDate, request.ToDate, ct);
        if (!result.IsSuccess)
        {
            return Result<CustomerLedgerDto>.Failure(result.Error!);
        }

        var ledger = result.Value!;
        var entries = ledger.Entries.Select(e => new LedgerEntryDto(
            e.Id, e.TransactionDate, e.ReferenceNumber, e.Description, e.EntryType, e.Debit, e.Credit, e.RunningBalance, e.IsReconciled)).ToList();

        return Result<CustomerLedgerDto>.Success(new CustomerLedgerDto(
            ledger.PartnerId, ledger.PartnerName, ledger.OpeningBalance, entries, ledger.FinalBalance));
    }
}