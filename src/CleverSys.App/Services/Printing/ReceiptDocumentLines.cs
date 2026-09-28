using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.SalesNotes;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// بنود المستند وتاريخه الحقيقي — مشترك بين معاينة الإيصال وعامل الطباعة
/// حتى تطابق المعاينة المطبوع تماماً.
/// </summary>
/// <param name="Lines">بنود الإيصال، أو <c>null</c> إذا تعذّر تحميل المستند.</param>
/// <param name="DocumentDate">
/// تاريخ المستند نفسه لا تاريخ الطباعة — تاريخ الطباعة كان يجعل إعادة طباعة
/// فاتورة قديمة تظهر بتاريخ اليوم.
/// </param>
public sealed record ReceiptDocumentData(
    IReadOnlyList<KeyValuePair<string, decimal>>? Lines,
    DateTime DocumentDate);

internal static class ReceiptDocumentLines
{
    public static async Task<ReceiptDocumentData> ResolveAsync(
        ISender sender,
        PrintJobDto job,
        CancellationToken ct)
    {
        if (job.DocumentType == ReceiptDocumentType.SaleReceipt)
        {
            var result = await sender.Send(new GetSalesInvoiceQuery(job.DocumentId), ct);
            return result.IsSuccess
                ? new ReceiptDocumentData(
                    result.Value!.Items
                        .Select(i => new KeyValuePair<string, decimal>($"{i.ItemName} × {i.Quantity:N0}", i.LineTotal))
                        .ToList(),
                    result.Value!.InvoiceDate)
                : new ReceiptDocumentData(null, DateTime.Now);
        }

        if (job.DocumentType == ReceiptDocumentType.SalesReturn)
        {
            // مهمة الطباعة تحمل معرّف المردود نفسه لا معرّف الفاتورة —
            // تمريره إلى ListSalesReturnsQuery كان يُرجع دائماً قائمة فارغة.
            var result = await sender.Send(new GetSalesReturnQuery(job.DocumentId), ct);
            return result.IsSuccess
                ? new ReceiptDocumentData(
                    result.Value!.Items
                        .Select(i => new KeyValuePair<string, decimal>($"{i.ItemName} × {i.Quantity:N0}", i.LineTotal))
                        .ToList(),
                    result.Value!.ReturnDate)
                : new ReceiptDocumentData(null, DateTime.Now);
        }

        if (job.DocumentType == ReceiptDocumentType.CustomerPayment)
        {
            var result = await sender.Send(new GetCustomerPaymentQuery(job.DocumentId), ct);
            return result.IsSuccess
                ? new ReceiptDocumentData(AmountLine("المبلغ", result.Value!.Amount), result.Value!.PaymentDate)
                : new ReceiptDocumentData(null, DateTime.Now);
        }

        if (job.DocumentType == ReceiptDocumentType.CreditNote)
        {
            var result = await sender.Send(new GetSalesCreditNoteQuery(job.DocumentId), ct);
            return result.IsSuccess
                ? new ReceiptDocumentData(AmountLine("إجمالي الإشعار", result.Value!.Total), result.Value!.NoteDate)
                : new ReceiptDocumentData(null, DateTime.Now);
        }

        if (job.DocumentType == ReceiptDocumentType.DebitNote)
        {
            var result = await sender.Send(new GetSalesDebitNoteQuery(job.DocumentId), ct);
            return result.IsSuccess
                ? new ReceiptDocumentData(AmountLine("إجمالي الإشعار", result.Value!.Total), result.Value!.NoteDate)
                : new ReceiptDocumentData(null, DateTime.Now);
        }

        return new ReceiptDocumentData(null, DateTime.Now);
    }

    private static List<KeyValuePair<string, decimal>> AmountLine(string label, decimal amount) =>
        new() { new(label, amount) };
}
