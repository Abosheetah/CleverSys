using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.CustomerLedgerModule;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Shared;
using MediatR;

namespace CleverSys.Application.Features.SupplierLedgerModule;

public sealed record GetSupplierLedgerQuery(Guid SupplierId, DateTime FromDate, DateTime ToDate)
    : IRequest<Result<SupplierLedgerDto>>;

public sealed class GetSupplierLedgerQueryHandler(
    IPartnerLedgerService partnerLedger)
    : IRequestHandler<GetSupplierLedgerQuery, Result<SupplierLedgerDto>>
{
    public async Task<Result<SupplierLedgerDto>> Handle(GetSupplierLedgerQuery request, CancellationToken ct)
    {
        var result = await partnerLedger.GetSupplierLedgerAsync(request.SupplierId, request.FromDate, request.ToDate, ct);
        if (!result.IsSuccess)
        {
            return Result<SupplierLedgerDto>.Failure(result.Error!);
        }

        var ledger = result.Value!;
        var entries = ledger.Entries.Select(e => new LedgerEntryDto(
            e.Id, e.TransactionDate, e.ReferenceNumber, e.Description, e.EntryType, e.Debit, e.Credit, e.RunningBalance, e.IsReconciled)).ToList();

        return Result<SupplierLedgerDto>.Success(new SupplierLedgerDto(
            ledger.PartnerId, ledger.PartnerName, ledger.OpeningBalance, entries, ledger.FinalBalance));
    }
}