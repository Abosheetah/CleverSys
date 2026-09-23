using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Sales;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// يحوّل المستند (فاتورة بيع / مردود) إلى صفوف نصية للإيصال — مشترك بين معاينة
/// الإيصال وعامل الطباعة حتى تطابق المعاينة المطبوع تماماً.
/// </summary>
internal static class ReceiptDocumentLines
{
    public static async Task<IReadOnlyList<KeyValuePair<string, decimal>>?> ResolveAsync(
        ISender sender,
        PrintJobDto job,
        CancellationToken ct)
    {
        if (job.DocumentType == ReceiptDocumentType.SaleReceipt)
        {
            var invoice = await sender.Send(new GetSalesInvoiceQuery(job.DocumentId), ct);
            return invoice.IsSuccess
                ? invoice.Value!.Items.Select(i => new KeyValuePair<string, decimal>($"{i.ItemName} × {i.Quantity:N0}", i.LineTotal)).ToList()
                : null;
        }

        if (job.DocumentType == ReceiptDocumentType.SalesReturn)
        {
            var returns = await sender.Send(new ListSalesReturnsQuery(job.DocumentId), ct);
            return returns.IsSuccess
                ? returns.Value!.Items
                    .SelectMany(r => r.Items)
                    .Select(i => new KeyValuePair<string, decimal>($"{i.ItemName} × {i.Quantity:N0}", i.LineTotal))
                    .ToList()
                : null;
        }

        return null;
    }
}