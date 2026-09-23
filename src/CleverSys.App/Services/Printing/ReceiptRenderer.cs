using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.ReceiptTemplates;
using CleverSys.Application.Features.Sales;
using CleverSys.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using QuestColors = QuestPDF.Helpers.Colors;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// يبني نص إيصال من لقطة بيانات الشركة/الفرع/القالب وقائمة بنود المستند،
/// ثم يخرجه كنص حراري (UTF-8) أو مستند A4 (PDF عبر QuestPDF).
/// </summary>
public interface IReceiptRenderer
{
    byte[] BuildThermalText(PrintJobDto job, ReceiptTemplateDto template, CompanyProfileDto profile, BranchDto? branch, IReadOnlyList<KeyValuePair<string, decimal>>? lines);

    byte[] BuildA4Pdf(PrintJobDto job, ReceiptTemplateDto template, CompanyProfileDto profile, BranchDto? branch, IReadOnlyList<KeyValuePair<string, decimal>>? lines);
}

public sealed class ReceiptRenderer : IReceiptRenderer
{
    private const string FontFamily = "Tahoma";

    public ReceiptRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] BuildThermalText(PrintJobDto job, ReceiptTemplateDto template, CompanyProfileDto profile, BranchDto? branch, IReadOnlyList<KeyValuePair<string, decimal>>? lines)
    {
        var width = template.PaperWidthMm <= 58 ? 32 : 44;
        var sb = new System.Text.StringBuilder();
        var sep = new string('=', width);
        var thin = new string('-', width);

        sb.AppendLine(Center(ResolveName(profile), width));
        if (!string.IsNullOrWhiteSpace(profile.TaxRegistrationNumber))
        {
            sb.AppendLine(Center($"الرقم الضريبي: {profile.TaxRegistrationNumber}", width));
        }

        sb.AppendLine(thin);
        sb.AppendLine(Center(DocumentTypeLabel(job.DocumentType), width));
        sb.AppendLine($"{Pad("الرقم", 12, width)}{job.DocumentNumber}");
        sb.AppendLine($"{Pad("التاريخ", 12, width)}{DateTime.Now:yyyy-MM-dd HH:mm}");
        if (!string.IsNullOrWhiteSpace(job.PrinterName))
        {
            sb.AppendLine($"{Pad("الطابعة", 12, width)}{job.PrinterName}");
        }

        if (!string.IsNullOrWhiteSpace(branch?.Name))
        {
            sb.AppendLine($"{Pad("الفرع", 12, width)}{branch.Name}");
            var header = branch.HeaderOverrides.FirstOrDefault()?.Text;
            if (!string.IsNullOrWhiteSpace(header))
            {
                sb.AppendLine();
                sb.AppendLine(header);
            }
        }

        if (lines is { Count: > 0 } && template.ShowCustomer && lines.Count > 0)
        {
            sb.AppendLine(thin);
            foreach (var (name, qty) in lines)
            {
                sb.AppendLine($"{Truncate(name, width - 12)}  {qty:N0}");
            }
        }

        sb.AppendLine(sep);
        sb.AppendLine($"{Pad("العدد", 12, width)}{job.Copies}");
        if (job.IsReprint)
        {
            sb.AppendLine(Center("إعادة طباعة", width));
        }

        foreach (var footer in profile.LegalFooters.Select(f => f.Text))
        {
            sb.AppendLine(Center(footer, width));
        }

        sb.AppendLine("\n\n");
        sb.AppendLine("\u001D\u0056\u0042\u0000");
        return System.Text.Encoding.UTF8.GetBytes(sb.ToString());
    }

    public byte[] BuildA4Pdf(PrintJobDto job, ReceiptTemplateDto template, CompanyProfileDto profile, BranchDto? branch, IReadOnlyList<KeyValuePair<string, decimal>>? lines)
    {
        var title = DocumentTypeLabel(job.DocumentType);
return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(new PageSize(210f, 297f, Unit.Millimetre));
                page.PageColor(QuestColors.White);
                page.DefaultTextStyle(TextStyle.Default.FontFamily(FontFamily).FontSize(10));
                page.ContentFromRightToLeft();

                page.Header().PaddingBottom(10).Column(header =>
                {
                    header.Item().AlignCenter().Text(ResolveName(profile)).FontFamily(FontFamily).FontSize(18).Bold();
                    if (!string.IsNullOrWhiteSpace(profile.TaxRegistrationNumber))
                    {
                        header.Item().AlignCenter().Text($"الرقم الضريبي: {profile.TaxRegistrationNumber}")
                            .FontFamily(FontFamily).FontSize(9).FontColor(QuestColors.Grey.Darken2);
                    }

                    header.Item().AlignCenter().PaddingTop(4).Text(title).FontFamily(FontFamily).FontSize(12).Bold();
                });

                page.Content().Column(content =>
                {
                    content.Item().Row(row =>
                    {
                        row.RelativeItem().Text($"رقم المستند: {job.DocumentNumber}").FontFamily(FontFamily);
                        row.RelativeItem().Text($"التاريخ: {DateTime.Now:yyyy-MM-dd HH:mm}").FontFamily(FontFamily);
                    });

                    if (branch is not null)
                    {
                        content.Item().Text($"الفرع: {branch.Name}").FontFamily(FontFamily).FontSize(9);
                        var header = branch.HeaderOverrides.FirstOrDefault()?.Text;
                        if (!string.IsNullOrWhiteSpace(header))
                        {
                            content.Item().Text(header).FontFamily(FontFamily).FontSize(9);
                        }
                    }

                    if (lines is { Count: > 0 })
                    {
                        content.Item().PaddingTop(10).Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(3f);
                                cols.ConstantColumn(80);
                            });

                            table.Header(h =>
                            {
                                h.Cell().BorderBottom(0.5f).Padding(4).Text("البيان").FontFamily(FontFamily).FontSize(9).Bold();
                                h.Cell().BorderBottom(0.5f).Padding(4).AlignCenter().Text("القيمة").FontFamily(FontFamily).FontSize(9).Bold();
                            });

                            foreach (var (name, amount) in lines)
                            {
                                table.Cell().BorderBottom(0.5f).Padding(4).Text(name).FontFamily(FontFamily).FontSize(9);
                                table.Cell().BorderBottom(0.5f).Padding(4).AlignCenter().Text(amount.ToString("N2")).FontFamily(FontFamily).FontSize(9);
                            }
                        });
                    }

                    content.Item().PaddingTop(12).Text($"عدد النسخ: {job.Copies}   {(job.IsReprint ? "إعادة طباعة" : string.Empty)}")
                        .FontFamily(FontFamily).FontSize(9);
                    foreach (var footer in profile.LegalFooters.Select(f => f.Text))
                    {
                        content.Item().PaddingTop(6).Text(footer).FontFamily(FontFamily).FontSize(9)
                            .FontColor(QuestColors.Grey.Darken1);
                    }
                });

                page.Footer().PaddingTop(6).AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(TextStyle.Default.FontFamily(FontFamily).FontSize(8));
                    text.Span("صفحة ");
                    text.CurrentPageNumber();
                });
            });
        }).GeneratePdf();
    }

    private static string ResolveName(CompanyProfileDto profile) =>
        profile.Names.FirstOrDefault(n => n.Language == profile.PrimaryLanguage)?.Text
        ?? profile.Names.FirstOrDefault()?.Text
        ?? string.Empty;

    private static string DocumentTypeLabel(ReceiptDocumentType type) => type switch
    {
        ReceiptDocumentType.SaleReceipt => "إيصال بيع",
        ReceiptDocumentType.SalesReturn => "إيصال مردود بيع",
        ReceiptDocumentType.CreditNote => "إشعار دائن",
        ReceiptDocumentType.DebitNote => "إشعار مدين",
        ReceiptDocumentType.CustomerPayment => "سند قبض",
        ReceiptDocumentType.AdvanceReceipt => "إيصال دفعة مقدمة",
        _ => type.ToString(),
    };

    private static string Pad(string label, int size, int width)
    {
        var trimmed = Truncate(label, size);
        return trimmed.PadRight(width);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string Center(string text, int width) =>
        text.Length >= width ? text : text.PadLeft(text.Length + (width - text.Length) / 2).PadRight(width);
}