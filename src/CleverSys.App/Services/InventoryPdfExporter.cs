using System.Globalization;
using CleverSys.Application.Features.Reports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using QuestColors = QuestPDF.Helpers.Colors;

namespace CleverSys.App.Services;

/// <summary>
/// توليد PDF عربي لأنظمة ويندوز (أفقية A4) — ترتيب RTL ومحارف عربية عبر خط Tahoma من خطوط النظام.
/// </summary>
public sealed class InventoryPdfExporter : IInventoryPdfExporter
{
    private const string FontFamily = "Tahoma";

    public InventoryPdfExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] BuildPdf(InventoryByWarehouseDto data)
    {
        var nameCellStyle = TextStyle.Default.FontFamily(FontFamily).FontSize(9);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(new PageSize(297f, 210f, Unit.Millimetre));
                page.Margin(18);
                page.PageColor(QuestColors.White);
                page.DefaultTextStyle(nameCellStyle);
                page.ContentFromRightToLeft();

                page.Header().PaddingBottom(8).Column(header =>
                {
                    header.Item().AlignRight().Text("جرد الأصناف على مستوى المخازن")
                        .FontFamily(FontFamily).FontSize(16).Bold();
                    header.Item().AlignRight().Text($"تاريخ التوليد: {data.GeneratedOn:yyyy-MM-dd HH:mm}")
                        .FontFamily(FontFamily).FontSize(9).FontColor(QuestColors.Grey.Darken2);
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(38);
                        cols.RelativeColumn(2f);
                        cols.ConstantColumn(36);
                        foreach (var warehouse in data.Warehouses)
                        {
                            cols.ConstantColumn(38);
                        }

                        cols.ConstantColumn(52);
                        cols.ConstantColumn(52);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Background(QuestColors.Blue.Darken3).Padding(4).AlignCenter()
                            .Text("كود").FontFamily(FontFamily).FontSize(9).Bold().FontColor(QuestColors.White);
                        header.Cell().Background(QuestColors.Blue.Darken3).Padding(4).AlignCenter()
                            .Text("الصنف").FontFamily(FontFamily).FontSize(9).Bold().FontColor(QuestColors.White);
                        header.Cell().Background(QuestColors.Blue.Darken3).Padding(4).AlignCenter()
                            .Text("الوحدة").FontFamily(FontFamily).FontSize(9).Bold().FontColor(QuestColors.White);
                        foreach (var warehouse in data.Warehouses)
                        {
                            header.Cell().Background(QuestColors.Blue.Darken3).Padding(4).AlignCenter()
                                .Text(warehouse.Name).FontFamily(FontFamily).FontSize(9).Bold().FontColor(QuestColors.White);
                        }

                        header.Cell().Background(QuestColors.Blue.Darken3).Padding(4).AlignCenter()
                            .Text("إجمالي الكمية").FontFamily(FontFamily).FontSize(9).Bold().FontColor(QuestColors.White);
                        header.Cell().Background(QuestColors.Blue.Darken3).Padding(4).AlignCenter()
                            .Text("إجمالي المتاح").FontFamily(FontFamily).FontSize(9).Bold().FontColor(QuestColors.White);
                    });

                    foreach (var row in data.Items)
                    {
                        var stockByWarehouse = row.Stocks.ToDictionary(s => s.WarehouseId, s => s.Quantity);

                        table.Cell().Padding(3).Element(CellLtr).Text(row.Code);
                        table.Cell().Padding(3).Element(CellLtr).Text(row.Name);
                        table.Cell().Padding(3).Element(CellLtr).Text(row.UnitName);
                        foreach (var warehouse in data.Warehouses)
                        {
                            var quantity = stockByWarehouse.TryGetValue(warehouse.WarehouseId, out var qty) ? qty : 0m;
                            table.Cell().Padding(3).Element(CellLtr).AlignRight().Text(Fmt(quantity));
                        }

                        table.Cell().Padding(3).Element(CellStrong).AlignRight().Text(Fmt(row.TotalQuantity)).Bold();
                        table.Cell().Padding(3).Element(CellLtr).AlignRight().Text(Fmt(row.TotalAvailable));
                    }

                    table.Cell().Padding(3).Element(CellStrong).Text("الإجمالي");
                    table.Cell().Padding(3);
                    table.Cell().Padding(3);
                    foreach (var warehouse in data.Warehouses)
                    {
                        table.Cell().Padding(3).Element(CellStrong).AlignRight().Text(Fmt(warehouse.TotalQuantity)).Bold();
                    }

                    table.Cell().Padding(3).Element(CellStrong).AlignRight().Text(Fmt(data.Items.Sum(i => i.TotalQuantity))).Bold();
                    table.Cell().Padding(3).Element(CellStrong).AlignRight().Text(Fmt(data.Items.Sum(i => i.TotalAvailable))).Bold();
                });

                page.Footer().PaddingTop(6).AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(TextStyle.Default.FontFamily(FontFamily).FontSize(8).FontColor(QuestColors.Grey.Darken1));
                    text.Span("صفحة ");
                    text.CurrentPageNumber();
                    text.Span(" من ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static QuestPDF.Infrastructure.IContainer CellLtr(QuestPDF.Infrastructure.IContainer container) =>
        container.BorderBottom(0.5f).BorderColor(QuestColors.Grey.Lighten2).ShowEntire();

    private static QuestPDF.Infrastructure.IContainer CellStrong(QuestPDF.Infrastructure.IContainer container) =>
        container.BorderBottom(0.5f).BorderColor(QuestColors.Grey.Lighten2).Background(QuestColors.Grey.Lighten3)
            .ShowEntire();

    private static string Fmt(decimal value) => value.ToString("N0", CultureInfo.InvariantCulture);
}