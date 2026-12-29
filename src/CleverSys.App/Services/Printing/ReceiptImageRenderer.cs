using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.ReceiptTemplates;
using CleverSys.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using PdfColors = QuestPDF.Helpers.Colors;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// يرسم الإيصال الحراري كصورة (PNG) بخط عربي متصل واتجاه صحيح، بدل نص ESC/POS.
///
/// الطابعات الحرارية اللي مفيهاش تشكيل عربي بتطبع الحروف مقطّعة ومقلوبة مهما عملنا
/// في النص، فالحل إن البرنامج يرسم الإيصال بنفسه — QuestPDF بيدعم تشكيل العربي
/// وbidi من نسخة 2024.3 — وبعدها الصورة بتتحوّل أبيض/أسود وتتبعت بأمر GS v 0.
/// </summary>
public interface IReceiptImageRenderer
{
    byte[] BuildPng(PrintJobDto job, ReceiptTemplateDto template, CompanyProfileDto profile, BranchDto? branch, ReceiptDocumentData document);
}

public sealed class ReceiptImageRenderer : IReceiptImageRenderer
{
    /// <summary>الخط الافتراضي: Tahoma موجود على كل نسخ ويندوز وبيرسم العربي صح.</summary>
    public const string DefaultFontFamily = "Tahoma";

    private readonly string _fontFamily;

    /// <summary>203 نقطة/بوصة = دقة طابعات الريسيت الشائعة، فالبكسل يطابق النقطة.</summary>
    private const int RasterDpi = 203;

    /// <summary>عرض منطقة الطباعة في ورق 80 مم.</summary>
    private const float PaperWidth80Mm = 72f;

    /// <summary>عرض منطقة الطباعة في ورق 58 مم.</summary>
    private const float PaperWidth58Mm = 48f;

    public ReceiptImageRenderer(string fontFamily = DefaultFontFamily)
    {
        _fontFamily = string.IsNullOrWhiteSpace(fontFamily) ? DefaultFontFamily : fontFamily;
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] BuildPng(
        PrintJobDto job,
        ReceiptTemplateDto template,
        CompanyProfileDto profile,
        BranchDto? branch,
        ReceiptDocumentData document)
    {
        var widthMm = template.PaperWidthMm <= 58 ? PaperWidth58Mm : PaperWidth80Mm;
        var heightMm = EstimateHeightMm(profile, branch, document);

        var name = ResolveName(profile);
        var address = ResolveAddress(profile, branch);
        var phones = ResolvePhones(profile, branch);
        var taxLine = ResolveTaxLine(profile, branch);
        var registryLine = ResolveRegistryLine(profile, branch);
        var returnPolicy = profile.ReturnPolicies.FirstOrDefault(p => p.Language == profile.PrimaryLanguage)?.Text
            ?? profile.ReturnPolicies.FirstOrDefault()?.Text;
        var footers = profile.LegalFooters
            .Select(f => f.Text)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .ToList();
        var hasThanks = footers.Any(t => t.Contains("شكر", StringComparison.Ordinal))
            || (returnPolicy?.Contains("شكر", StringComparison.Ordinal) ?? false);
        var branchHeaders = (branch?.HeaderOverrides.FirstOrDefault()?.Text ?? string.Empty)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(h => h.Trim())
            .Where(h => h.Length > 0)
            .ToList();

        var receipt = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(new PageSize(widthMm, heightMm, Unit.Millimetre));
                page.MarginHorizontal(2f, Unit.Millimetre);
                page.MarginVertical(1.5f, Unit.Millimetre);
                page.PageColor(PdfColors.White);
                page.DefaultTextStyle(style => style
                    .FontFamily(_fontFamily, "Segoe UI", "Arial")
                    .FontSize(7.5f)
                    .FontColor(PdfColors.Black));
                page.ContentFromRightToLeft();

                page.Content().Column(col =>
                {
                    col.Spacing(1.2f);

                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        col.Item().AlignCenter().Text(name).FontSize(13).Bold();
                    }

                    if (address is not null)
                    {
                        col.Item().AlignCenter().Text(address).FontSize(7);
                    }

                    if (phones is not null)
                    {
                        col.Item().AlignCenter().Text($"ت: {phones}").FontSize(7);
                    }

                    if (taxLine is not null)
                    {
                        col.Item().AlignCenter().Text(taxLine).FontSize(7);
                    }

                    if (registryLine is not null)
                    {
                        col.Item().AlignCenter().Text(registryLine).FontSize(7);
                    }

                    Separator(col);
                    col.Item().AlignCenter().Text(DocumentTypeLabel(job.DocumentType)).FontSize(9).Bold();
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text($"الرقم: {job.DocumentNumber}");
                        row.RelativeItem().AlignLeft().Text($"التاريخ: {Isolate(document.DocumentDate.ToString("yyyy-MM-dd HH:mm"))}");
                    });

                    if (!string.IsNullOrWhiteSpace(document.CustomerName))
                    {
                        col.Item().Text($"العميل: {document.CustomerName}");
                    }

                    if (!string.IsNullOrWhiteSpace(branch?.Name))
                    {
                        col.Item().Text($"الفرع: {branch!.Name}");
                    }

                    foreach (var headerLine in branchHeaders)
                    {
                        col.Item().AlignCenter().Text(headerLine).FontSize(7);
                    }

                    if (document.Lines is { Count: > 0 } && template.ShowCustomer)
                    {
                        Separator(col);
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn();
                                columns.ConstantColumn(64);
                            });

                            foreach (var (label, amount) in document.Lines)
                            {
                                table.Cell().Text(label);
                                table.Cell().AlignLeft().Text(amount.ToString("N2"));
                            }
                        });
                    }

                    Separator(col);

                    if (document.SubTotal is { } subTotal)
                    {
                        MoneyRow(col, "الإجمالي", subTotal);
                    }

                    if (document.DiscountAmount is { } discount && discount > 0)
                    {
                        MoneyRow(col, "الخصم", discount);
                    }

                    if (document.TaxAmount is { } taxAmount && taxAmount > 0)
                    {
                        MoneyRow(col, "الضريبة", taxAmount);
                    }

                    if (document.Total is { } total)
                    {
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Text("المستحق").FontSize(10).Bold();
                            row.ConstantItem(72).AlignLeft().Text(total.ToString("N2")).FontSize(10).Bold();
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(document.PaymentMethod))
                    {
                        TextRow(col, "الدفع", document.PaymentMethod);
                    }

                    if (document.PaidAmount is { } paid)
                    {
                        TextRow(col, "المدفوع", paid.ToString("N2"));
                    }

                    if (document.ChangeAmount is { } change && change > 0)
                    {
                        TextRow(col, "الباقي", change.ToString("N2"));
                    }

                    if (job.IsReprint)
                    {
                        col.Item().AlignCenter().Text("إعادة طباعة").Bold();
                    }

                    if (!string.IsNullOrWhiteSpace(returnPolicy))
                    {
                        col.Item().AlignCenter().Text(returnPolicy).FontSize(7);
                    }

                    foreach (var footer in footers)
                    {
                        col.Item().AlignCenter().Text(footer).FontSize(7);
                    }

                    if (!hasThanks)
                    {
                        col.Item().AlignCenter().Text("شكرًا لتعاملكم معنا").FontSize(7);
                    }
                });
            });
        });

        return receipt.GenerateImages(new ImageGenerationSettings { RasterDpi = RasterDpi }).First();
    }

    /// <summary>
    /// عزل اتجاهي (LRI…PDI) حول الأرقام اللي فيها شرطات — من غير كده محرك الـbidi
    /// بيعكس أجزاء الرقم (2026-12-19 يطلع 19-12-2026).
    /// </summary>
    private static string Isolate(string value) => "⁦" + value + "⁩";

    private static void Separator(ColumnDescriptor col) =>
        col.Item().PaddingVertical(0.6f).Height(0.35f, Unit.Millimetre).Background(PdfColors.Black);

    private static void MoneyRow(ColumnDescriptor col, string label, decimal value) =>
        col.Item().Row(row =>
        {
            row.RelativeItem().Text(label);
            row.ConstantItem(64).AlignLeft().Text(value.ToString("N2"));
        });

    private static void TextRow(ColumnDescriptor col, string label, string value) =>
        col.Item().Row(row =>
        {
            row.RelativeItem().Text(label);
            row.ConstantItem(64).AlignLeft().Text(value);
        });

    /// <summary>
    /// ارتفاع مبدئي للصفحة على قد المحتوى — الصورة بتتقص من تحت بعد الرسم،
    /// فالزيادة مش بتطلع ورق زيادة.
    /// </summary>
    private static float EstimateHeightMm(CompanyProfileDto profile, BranchDto? branch, ReceiptDocumentData document)
    {
        var lines = 6f;
        if (ResolveAddress(profile, branch) is not null)
        {
            lines += 2;
        }

        if (ResolvePhones(profile, branch) is not null)
        {
            lines += 1;
        }

        if (ResolveTaxLine(profile, branch) is not null)
        {
            lines += 1;
        }

        if (ResolveRegistryLine(profile, branch) is not null)
        {
            lines += 1;
        }

        lines += 4; // نوع المستند + الرقم + التاريخ + خط فاصل

        if (!string.IsNullOrWhiteSpace(document.CustomerName))
        {
            lines += 1;
        }

        if (!string.IsNullOrWhiteSpace(branch?.Name))
        {
            lines += 2;
        }

        lines += document.Lines?.Count ?? 0;
        lines += 4; // الإجمالي/الخصم/الضريبة/المستحق
        lines += 3; // الدفع/المدفوع/الباقي
        lines += 3; // التذييل والشكر

        return Math.Clamp(10 + lines * 4.4f, 40f, 400f);
    }

    private static string ResolveName(CompanyProfileDto profile) =>
        profile.Names.FirstOrDefault(n => n.Language == profile.PrimaryLanguage)?.Text
        ?? profile.Names.FirstOrDefault()?.Text
        ?? string.Empty;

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
        // أرقام الفرع الأول، وبعدها أرقام المحل — من غير تكرار، عشان رقم المحل ما يضيعش
        // لما الفرع يكون له بيانات اتصال ناقصة.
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
        return string.IsNullOrWhiteSpace(tax) ? null : $"الرقم الضريبي: {Isolate(tax.Trim())}";
    }

    private static string? ResolveRegistryLine(CompanyProfileDto profile, BranchDto? branch)
    {
        var registry = string.IsNullOrWhiteSpace(profile.CommercialRegistrationNo)
            ? branch?.CommercialRegistrationNo
            : profile.CommercialRegistrationNo;
        return string.IsNullOrWhiteSpace(registry) ? null : $"السجل التجاري: {Isolate(registry.Trim())}";
    }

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
}
