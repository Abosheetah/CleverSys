using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using CompanyProfileEntity = CleverSys.Domain.Entities.CompanyProfile;
namespace CleverSys.Application.Features.Printing;

/// <summary>
/// دقة بيانات الطباعة المشتركة بين أمر الإدراج في قائمة الانتظار واستعلام المعاينة —
/// تضمن أن المعاينة تختار نفس القالب/الفرع الذي ستُطبع به المهمة فعلياً.
/// </summary>
internal static class PrintingResolver
{
    public static async Task<ReceiptTemplate?> ResolveTemplateAsync(
        IRepository<ReceiptTemplate> templates,
        ReceiptDocumentType documentType,
        CompanyProfileEntity profile,
        CancellationToken ct)
    {
        var defaultType = profile.PrintDefaults.DefaultTemplateType;

        var preferred = await templates.Query()
            .Where(t => t.IsActive
                && !t.IsDeleted
                && t.TemplateType == defaultType
                && (t.EnabledDocumentTypes & (long)documentType) == (long)documentType)
            .OrderByDescending(t => t.Version)
            .FirstOrDefaultAsync(ct);

        if (preferred is not null)
        {
            return preferred;
        }

        return await templates.Query()
            .Where(t => t.IsActive
                && !t.IsDeleted
                && (t.EnabledDocumentTypes & (long)documentType) == (long)documentType)
            .OrderBy(t => t.TemplateType)
            .ThenByDescending(t => t.Version)
            .FirstOrDefaultAsync(ct);
    }

    public static async Task<(Guid? WarehouseId, string Number)?> ResolveDocumentAsync(
        IRepository<SalesInvoice> invoices,
        IRepository<SalesReturn> salesReturns,
        IRepository<CustomerPayment> customerPayments,
        IRepository<SalesCreditNote> creditNotes,
        IRepository<SalesDebitNote> debitNotes,
        ReceiptDocumentType documentType,
        Guid documentId,
        bool isReprint,
        CancellationToken ct)
    {
        if (documentType == ReceiptDocumentType.SaleReceipt)
        {
            var invoice = await invoices.Query()
                .Where(i => i.Id == documentId
                    && !i.IsDeleted
                    && (isReprint || i.Status == InvoiceStatus.Posted))
                .FirstOrDefaultAsync(ct);

            return invoice is null
                ? null
                : (invoice.WarehouseId, invoice.Number);
        }

        if (documentType == ReceiptDocumentType.SalesReturn)
        {
            var salesReturn = await salesReturns.Query()
                .Where(r => r.Id == documentId && !r.IsDeleted)
                .FirstOrDefaultAsync(ct);

            return salesReturn is null
                ? null
                : (salesReturn.WarehouseId, salesReturn.Number);
        }

        // المستندات التالية لا تحمل مستودعاً ولا فرعاً خاصاً بها، لكن رقمها مطلوب
        // على الإيصال — تركه فارغاً كان يُخرج سند قبض أو إشعاراً بلا رقم.
        if (documentType == ReceiptDocumentType.CustomerPayment)
        {
            var payment = await customerPayments.Query()
                .Where(p => p.Id == documentId && !p.IsDeleted)
                .Select(p => new { p.Number })
                .FirstOrDefaultAsync(ct);

            return payment is null ? null : (null, payment.Number);
        }

        if (documentType == ReceiptDocumentType.CreditNote)
        {
            var note = await creditNotes.Query()
                .Where(n => n.Id == documentId && !n.IsDeleted)
                .Select(n => new { n.Number })
                .FirstOrDefaultAsync(ct);

            return note is null ? null : (null, note.Number);
        }

        if (documentType == ReceiptDocumentType.DebitNote)
        {
            var note = await debitNotes.Query()
                .Where(n => n.Id == documentId && !n.IsDeleted)
                .Select(n => new { n.Number })
                .FirstOrDefaultAsync(ct);

            return note is null ? null : (null, note.Number);
        }

        return (null, string.Empty);
    }

    public static async Task<(Guid? BranchId, int LayoutVersion)> ResolveBranchAsync(
        IRepository<Warehouse> warehouses,
        Guid? warehouseId,
        CancellationToken ct)
    {
        if (!warehouseId.HasValue)
        {
            return (null, 1);
        }

        var warehouse = await warehouses.Query()
            .Include(w => w.Branch)
            .Where(w => w.Id == warehouseId)
            .FirstOrDefaultAsync(ct);

        return warehouse?.Branch is null
            ? (null, 1)
            : (warehouse.Branch.Id, warehouse.Branch.LayoutVersion);
    }
}