using CleverSys.Application.Features.Reports;

namespace CleverSys.App.Services;

/// <summary>
/// يبني ملف PDF لتقرير جرد الأصناف على مستوى المخازن.
/// </summary>
public interface IInventoryPdfExporter
{
    byte[] BuildPdf(InventoryByWarehouseDto data);
}