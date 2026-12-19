using CleverSys.Application.Features.CustomerPayments;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.SalesNotes;
using CleverSys.Domain.Enums;
using MediatR;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// بنود المستند وتاريخه الحقيقي، ومعاهم إجمالياته وبيانات العميل والدفع —
/// مشترك بين معاينة الإيصال وعامل الطباعة حتى تطابق المعاينة المطبوع تماماً.
/// </summary>
/// <param name="Lines">بنود الإيصال، أو <c>null</c> إذا تعذّر تحميل المستند.</param>
/// <param name="DocumentDate">
/// تاريخ المستند نفسه لا تاريخ الطباعة — تاريخ الطباعة كان يجعل إعادة طباعة
/// فاتورة قديمة تظهر بتاريخ اليوم.
/// </param>
/// <param name="CustomerName">اسم العميل إن وُجد — لا يُطبع سطر فارغ بدونه.</param>
/// <param name="SubTotal">الإجمالي قبل الخصم.</param>
/// <param name="DiscountAmount">إجمالي الخصم على المستند.</param>
/// <param name="TaxAmount">قيمة الضريبة إن كان المستند يحملها.</param>
/// <param name="Total">الإجمالي المستحق.</param>
/// <param name="PaymentMethod">طريقة الدفع بالعربي (نقدي/آجل/تقسيط...).</param>
/// <param name="PaidAmount">المدفوع.</param>
/// <param name="ChangeAmount">الباقي للعميل إن دفع أكثر من المستحق.</param>
public sealed record ReceiptDocumentData(
    IReadOnlyList<KeyValuePair<string, decimal>>? Lines,
    DateTime DocumentDate,
    string? CustomerName = null,
    decimal? SubTotal = null,
    decimal? DiscountAmount = null,
    decimal? TaxAmount = null,
    decimal? Total = null,
    string? PaymentMethod = null,
    decimal? PaidAmount = null,
    decimal? ChangeAmount = null);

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
            if (!result.IsSuccess)
            {
                return new ReceiptDocumentData(null, DateTime.Now);
            }

            var invoice = result.Value!;
            return new ReceiptDocumentData(
                invoice.Items
                    .Select(i => new KeyValuePair<string, decimal>($"{i.ItemName} × {i.Quantity:N0}", i.LineTotal))
                    .ToList(),
                invoice.InvoiceDate,
                invoice.CustomerName,
                invoice.SubTotal,
                invoice.DiscountAmount,
                null,
                invoice.Total,
                PaymentTypeLabel(invoice.PaymentType),
                invoice.PaidAmount,
                invoice.PaidAmount > invoice.Total ? invoice.PaidAmount - invoice.Total : (decimal?)null);
        }

        if (job.DocumentType == ReceiptDocumentType.SalesReturn)
        {
            // مهمة الطباعة تحمل معرّف المردود نفسه لا معرّف الفاتورة —
            // تمريره إلى ListSalesReturnsQuery كان يُرجع دائماً قائمة فارغة.
            var result = await sender.Send(new GetSalesReturnQuery(job.DocumentId), ct);
            if (!result.IsSuccess)
            {
                return new ReceiptDocumentData(null, DateTime.Now);
            }

            var salesReturn = result.Value!;
            return new ReceiptDocumentData(
                salesReturn.Items
                    .Select(i => new KeyValuePair<string, decimal>($"{i.ItemName} × {i.Quantity:N0}", i.LineTotal))
                    .ToList(),
                salesReturn.ReturnDate,
                null,
                null,
                null,
                null,
                salesReturn.Total,
                PaymentTypeLabel(salesReturn.PaymentType));
        }

        if (job.DocumentType == ReceiptDocumentType.CustomerPayment)
        {
            var result = await sender.Send(new GetCustomerPaymentQuery(job.DocumentId), ct);
            if (!result.IsSuccess)
            {
                return new ReceiptDocumentData(null, DateTime.Now);
            }

            var payment = result.Value!;
            return new ReceiptDocumentData(
                AmountLine("المبلغ", payment.Amount),
                payment.PaymentDate,
                payment.CustomerName,
                null,
                null,
                null,
                payment.Amount,
                PaymentMethodLabel(payment.PaymentMethod),
                payment.Amount);
        }

        if (job.DocumentType == ReceiptDocumentType.CreditNote)
        {
            var result = await sender.Send(new GetSalesCreditNoteQuery(job.DocumentId), ct);
            if (!result.IsSuccess)
            {
                return new ReceiptDocumentData(null, DateTime.Now);
            }

            var note = result.Value!;
            // إشعارات الدائن/المدين بترجع ملخص فقط (بدون إجمالي قبل الضريبة) — مفيش SubTotal هنا.
            return new ReceiptDocumentData(
                AmountLine("إجمالي الإشعار", note.Total),
                note.NoteDate,
                note.CustomerName,
                null,
                null,
                note.TaxAmount,
                note.Total);
        }

        if (job.DocumentType == ReceiptDocumentType.DebitNote)
        {
            var result = await sender.Send(new GetSalesDebitNoteQuery(job.DocumentId), ct);
            if (!result.IsSuccess)
            {
                return new ReceiptDocumentData(null, DateTime.Now);
            }

            var note = result.Value!;
            // إشعارات الدائن/المدين بترجع ملخص فقط (بدون إجمالي قبل الضريبة) — مفيش SubTotal هنا.
            return new ReceiptDocumentData(
                AmountLine("إجمالي الإشعار", note.Total),
                note.NoteDate,
                note.CustomerName,
                null,
                null,
                note.TaxAmount,
                note.Total);
        }

        return new ReceiptDocumentData(null, DateTime.Now);
    }

    private static List<KeyValuePair<string, decimal>> AmountLine(string label, decimal amount) =>
        new() { new(label, amount) };

    private static string PaymentTypeLabel(PaymentType paymentType) => paymentType switch
    {
        PaymentType.Cash => "نقدي",
        PaymentType.Credit => "آجل",
        PaymentType.Installment => "تقسيط",
        PaymentType.Mixed => "مختلط",
        _ => paymentType.ToString(),
    };

    private static string PaymentMethodLabel(PaymentMethod paymentMethod) => paymentMethod switch
    {
        PaymentMethod.Cash => "نقدي",
        PaymentMethod.Card => "بطاقة",
        PaymentMethod.BankTransfer => "تحويل بنكي",
        PaymentMethod.Cheque => "شيك",
        _ => paymentMethod.ToString(),
    };
}
