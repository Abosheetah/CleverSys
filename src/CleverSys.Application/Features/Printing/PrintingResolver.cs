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