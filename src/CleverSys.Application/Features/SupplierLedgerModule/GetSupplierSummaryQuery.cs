using CleverSys.Application.Abstractions;
using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;

namespace CleverSys.Application.Features.SupplierLedgerModule;

public sealed record GetSupplierSummaryQuery(Guid SupplierId, DateTime FromDate, DateTime ToDate)
    : IRequest<Result<SupplierSummaryDto>>;

public sealed class GetSupplierSummaryQueryHandler(
    IPartnerLedgerService partnerLedger)
    : IRequestHandler<GetSupplierSummaryQuery, Result<SupplierSummaryDto>>
{
    public async Task<Result<SupplierSummaryDto>> Handle(GetSupplierSummaryQuery request, CancellationToken ct)
    {
        var ledgerResult = await partnerLedger.GetSupplierLedgerAsync(request.SupplierId, request.FromDate, request.ToDate, ct);
        if (!ledgerResult.IsSuccess)
        {
            return Result<SupplierSummaryDto>.Failure(ledgerResult.Error!);
        }

        var balanceResult = await partnerLedger.GetSupplierBalanceAsync(request.SupplierId, ct);
        if (!balanceResult.IsSuccess)
        {
            return Result<SupplierSummaryDto>.Failure(balanceResult.Error!);
        }

        // اصطلاح محور المورد (كما في دفاتر الأستاذ): فاتورة المشتريات = دائن على المورد (ذمم مستحقة لنا/للمورد)،
        // سند الصرف = مدين. الرصيد السالب = ذمم مستحقة للمورد.
        var entries = ledgerResult.Value!.Entries;

        var totalPurchases = entries
            .Where(e => e.EntryType == LedgerEntryType.Invoice || e.EntryType == LedgerEntryType.DebitNote)
            .Sum(e => e.Credit);

        var totalPayments = entries
            .Where(e => e.EntryType == LedgerEntryType.Payment || e.EntryType == LedgerEntryType.CreditNote
                        || e.EntryType == LedgerEntryType.Return)
            .Sum(e => e.Debit);

        return Result<SupplierSummaryDto>.Success(
            new SupplierSummaryDto(totalPurchases, totalPayments, balanceResult.Value!));
    }
}