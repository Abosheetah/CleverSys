using CleverSys.Application.Services.PartnerLedger;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.Application.Features.Reports;

public record GetSupplierStatementQuery : IRequest<SupplierStatementResponse>
{
    public SupplierStatementRequest Request { get; init; } = null!;
}

public class GetSupplierStatementQueryHandler(IPartnerLedgerService partnerLedger)
    : IRequestHandler<GetSupplierStatementQuery, SupplierStatementResponse>
{
    public async Task<SupplierStatementResponse> Handle(GetSupplierStatementQuery request, CancellationToken cancellationToken)
    {
        var supplierId = request.Request.SupplierId;
        var fromDate = request.Request.FromDate ?? DateTime.MinValue;
        var toDate = request.Request.ToDate ?? DateTime.MaxValue;

        var result = await partnerLedger.GetSupplierLedgerAsync(supplierId, fromDate, toDate, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new Exception(result.Error);
        }

        var ledger = result.Value!;

        // مقدمة بالاصطلاح نفسه لدفتر أستاذ الشريك: مدين على محور المورد (سند صرف) Debit،
        // دائن على محور المورد (فاتورة مشتريات) Credit. الرصيد السالب = ذمم مستحقة للمورد.
        return new SupplierStatementResponse(
            supplierId,
            ledger.PartnerName,
            ledger.OpeningBalance,
            ledger.Entries.Select(e => new StatementLine(
                e.TransactionDate,
                e.ReferenceNumber,
                DescribeSupplierEntry(e.EntryType),
                e.Debit,
                e.Credit,
                e.RunningBalance)).ToList(),
            ledger.FinalBalance);
    }

    private static string DescribeSupplierEntry(LedgerEntryType type) => type switch
    {
        LedgerEntryType.Invoice => "فاتورة مشتريات",
        LedgerEntryType.Payment => "سند صرف",
        LedgerEntryType.Return => "مرتجع مشتريات",
        LedgerEntryType.OpeningBalance => "رصيد افتتاحي",
        _ => "قيد",
    };
}