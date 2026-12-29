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
    byte[] BuildThermalText(PrintJobDto job, ReceiptTemplateDto template, CompanyProfileDto profile, BranchDto? branch, ReceiptDocumentData document);

    byte[] BuildA4Pdf(PrintJobDto job, ReceiptTemplateDto template, CompanyProfileDto profile, BranchDto? branch, ReceiptDocumentData document);
}

public sealed class ReceiptRenderer : IReceiptRenderer
{
    private const string FontFamily = "Tahoma";

    public ReceiptRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] BuildThermalText(PrintJobDto job, ReceiptTemplateDto template, CompanyProfileDto profile, BranchDto? branch, ReceiptDocumentData document)
    {
        var width = template.PaperWidthMm <= 58 ? 32 : 44;
        var lines = document.Lines;
        var sb = new System.Text.StringBuilder();
        var sep = new string('=', width);
        var thin = new string('-', width);

        // ترويسة المحل: الاسم بخط مضاعف، وبعده العنوان والتليفون والبيانات الضريبية.
        // كل حقل فاضي بيتشال خالص — مفيش سطور فاضية على الورق.
        var name = ResolveName(profile);
        if (!string.IsNullOrWhiteSpace(name))
        {
            sb.AppendLine(DoubleHeightOn);
            sb.AppendLine(Center(name, width));
            sb.AppendLine(FontReset);
        }

        AppendCentered(sb, ResolveAddress(profile, branch), width);
        var phones = ResolvePhones(profile, branch);
        if (phones is not null)
        {
            AppendCentered(sb, $"ت: {phones}", width);
        }

        AppendCentered(sb, ResolveTaxLine(profile, branch), width);
        AppendCentered(sb, ResolveRegistryLine(profile, branch), width);

        sb.AppendLine(thin);
        sb.AppendLine(Center(DocumentTypeLabel(job.DocumentType), width));
        sb.AppendLine(Row("الرقم", job.DocumentNumber, width));
        sb.AppendLine(Row("التاريخ", document.DocumentDate.ToString("yyyy-MM-dd HH:mm"), width));
        if (!string.IsNullOrWhiteSpace(document.CustomerName))
        {
            sb.AppendLine(Row("العميل", document.CustomerName, width));
        }

        if (!string.IsNullOrWhiteSpace(branch?.Name))
        {
            sb.AppendLine(Row("الفرع", branch.Name, width));
            foreach (var headerLine in (branch.HeaderOverrides.FirstOrDefault()?.Text ?? string.Empty)
                         .Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                AppendCentered(sb, headerLine, width);
            }
        }

        if (lines is { Count: > 0 } && template.ShowCustomer)
        {
            sb.AppendLine(thin);
            foreach (var (label, amount) in lines)
            {
                sb.AppendLine(Row(Truncate(label, Math.Max(4, width - 12)), Amount(amount), width));
            }
        }

        sb.AppendLine(sep);
        if (document.SubTotal is { } subTotal)
        {
            sb.AppendLine(Row("الإجمالي", Amount(subTotal), width));
        }

        if (document.DiscountAmount is { } discount && discount > 0)
        {
            sb.AppendLine(Row("الخصم", Amount(discount), width));
        }

        if (document.TaxAmount is { } tax && tax > 0)
        {
            sb.AppendLine(Row("الضريبة", Amount(tax), width));
        }

        if (document.Total is { } total)
        {
            sb.AppendLine(DoubleHeightOn);
            sb.AppendLine(Row("المستحق", Amount(total), width));
            sb.AppendLine(FontReset);
        }

        if (!string.IsNullOrWhiteSpace(document.PaymentMethod))
        {
            sb.AppendLine(Row("الدفع", document.PaymentMethod, width));
        }

        if (document.PaidAmount is { } paid)
        {
            sb.AppendLine(Row("المدفوع", Amount(paid), width));
        }

        if (document.ChangeAmount is { } change && change > 0)
        {
            sb.AppendLine(Row("الباقي", Amount(change), width));
        }

        if (job.IsReprint)
        {
            sb.AppendLine(Center("إعادة طباعة", width));
        }

        var returnPolicy = profile.ReturnPolicies.FirstOrDefault(p => p.Language == profile.PrimaryLanguage)?.Text
            ?? profile.ReturnPolicies.FirstOrDefault()?.Text;
        AppendCentered(sb, returnPolicy, width);

        foreach (var footer in profile.LegalFooters.Select(f => f.Text))
        {
            AppendCentered(sb, footer, width);
        }

        // سطر الشكر ثابت، إلا لو التذييل القانوني أو سياسة الاستبدال فيها شكر أصلاً —
        // عشان ما يتطبعش مرتين.
        var hasThanks = profile.LegalFooters.Any(f => f.Text.Contains("شكر", StringComparison.Ordinal))
            || (returnPolicy?.Contains("شكر", StringComparison.Ordinal) ?? false);
        if (!hasThanks)
        {
            sb.AppendLine(Center("شكرًا لتعاملكم معنا", width));
        }

        sb.AppendLine("\n\n");
        sb.AppendLine("\u001D\u0056\u0042\u0000");
        return System.Text.Encoding.UTF8.GetBytes(sb.ToString());
    }


    public byte[] BuildA4Pdf(PrintJobDto job, ReceiptTemplateDto template, CompanyProfileDto profile, BranchDto? branch, ReceiptDocumentData document)
    {
        var lines = document.Lines;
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
                        row.RelativeItem().Text($"التاريخ: {document.DocumentDate:yyyy-MM-dd HH:mm}").FontFamily(FontFamily);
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

    /// <summary>اسم المحل بخط مضاعف الارتفاع (عرض السطر زي ما هو عشان الاسم الطويل ما يتقطعش).</summary>
    private const string DoubleHeightOn = "\u001B\u0021\u0010";

    private const string FontReset = "\u001B\u0021\u0000";

    private static void AppendCentered(System.Text.StringBuilder sb, string? text, int width)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        foreach (var line in Wrap(text.Trim(), width))
        {
            sb.AppendLine(Center(line, width));
        }
    }

    /// <summary>تقسيم النص لكلمات على عرض الورق — العنوان الطويل بيتكسر على سطرين بدل ما يتقطع.</summary>
    private static IEnumerable<string> Wrap(string text, int width)
    {
        var line = new System.Text.StringBuilder();
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length == 0)
            {
                line.Append(word);
                continue;
            }

            if (line.Length + 1 + word.Length <= width)
            {
                line.Append(' ').Append(word);
                continue;
            }

            yield return line.ToString();
            line.Clear().Append(word);
        }

        if (line.Length > 0)
        {
            yield return line.ToString();
        }
    }

    private static string Amount(decimal value) => value.ToString("N2");

    private static string? ResolveAddress(CompanyProfileDto profile, BranchDto? branch)
    {
        var address = branch?.Address ?? profile.Address;
        var parts = new List<string>();
        if (address is not null)
        {
            foreach (var part in new[] { address.Line1, address.Line2, address.City, address.Governorate })
            {
                if (!string.IsNullOrWhiteSpace(part))
                {
                    parts.Add(part.Trim());
                }
            }
        }

        if (parts.Count == 0 && !string.IsNullOrWhiteSpace(profile.Contact?.Address))
        {
            parts.Add(profile.Contact!.Address!.Trim());
            if (!string.IsNullOrWhiteSpace(profile.Contact.City))
            {
                parts.Add(profile.Contact.City!.Trim());
            }
        }

        return parts.Count == 0 ? null : string.Join(" - ", parts);
    }

    private static string? ResolvePhones(CompanyProfileDto profile, BranchDto? branch)
    {
        // أرقام الفرع الأول، وبعدها أرقام المحل — من غير تكرار.
        // قبل كده كان الفرع «بيحل محل» المحل بالكامل، فلو الفرع له بيانات اتصال ناقصة
        // (هاتف = كود منطقة مثلًا) رقم المحل الحقيقي كان بيختفي من ورق العميل.
        var numbers = new List<string>();
        foreach (var contact in new[] { branch?.Contact, profile.Contact })
        {
            foreach (var number in new[] { contact?.Phone, contact?.Mobile })
            {
                if (string.IsNullOrWhiteSpace(number))
                {
                    continue;
                }

                var trimmed = number.Trim();
                if (!numbers.Any(n => string.Equals(n, trimmed, StringComparison.OrdinalIgnoreCase)))
                {
                    numbers.Add(trimmed);
                }
            }
        }

        return numbers.Count == 0 ? null : string.Join(" / ", numbers);
    }

    private static string? ResolveTaxLine(CompanyProfileDto profile, BranchDto? branch)
    {
        var tax = string.IsNullOrWhiteSpace(profile.TaxRegistrationNumber)
            ? branch?.TaxRegistrationNumber
            : profile.TaxRegistrationNumber;
        return string.IsNullOrWhiteSpace(tax) ? null : $"الرقم الضريبي: {tax.Trim()}";
    }

    private static string? ResolveRegistryLine(CompanyProfileDto profile, BranchDto? branch)
    {
        var registry = string.IsNullOrWhiteSpace(profile.CommercialRegistrationNo)
            ? branch?.CommercialRegistrationNo
            : profile.CommercialRegistrationNo;
        return string.IsNullOrWhiteSpace(registry) ? null : $"السجل التجاري: {registry.Trim()}";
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

    /// <summary>
    /// يبني سطر «تسمية: قيمة» بعرض لا يتجاوز عرض الورق.
    /// الدالة السابقة كانت توسّع التسمية إلى العرض الكامل ثم تضيف القيمة بعدها،
    /// ف科教ا كل سطر يتجاوز عرض الورق ويلتف على الطابعة الحرارية.
    /// </summary>
    private static string Row(string label, string value, int width)
    {
        const int gap = 2;
        var safeValue = value ?? string.Empty;
        if (safeValue.Length > width)
        {
            safeValue = Truncate(safeValue, width);
        }

        var labelWidth = Math.Min(Math.Max(label.Length, 4), Math.Max(4, width - safeValue.Length - gap));
        var safeLabel = Truncate(label, labelWidth).PadRight(labelWidth);
        var padding = new string(' ', Math.Max(1, width - labelWidth - safeValue.Length));
        return Truncate($"{safeLabel}{padding}{safeValue}", width);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string Center(string text, int width) =>
        Truncate(text, width).PadLeft((width + Truncate(text, width).Length) / 2).PadRight(width);
}