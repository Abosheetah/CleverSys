using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.ReceiptTemplates;
using CleverSys.Domain.Enums;

namespace CleverSys.App.Services.Printing;

/// <summary>محاذاة سطر في ريسيت مطبوع عبر الدرايفر.</summary>
public enum ReceiptLineAlignment
{
    Right = 0,
    Center = 1,
}

/// <summary>
/// سطر واحد في ريسيت الدرايفر: نص أساسي (يمين) ونص اختياري على الشمال (المبلغ/القيمة)،
/// أو خط فاصل. الفصل بين التخطيط والرسم بيخلّي التخطيط قابل للاختبار بدون طابعة.
/// </summary>
public sealed record ReceiptDrawLine(
    string Text,
    float FontSize = 8f,
    bool Bold = false,
    ReceiptLineAlignment Alignment = ReceiptLineAlignment.Right,
    string? LeftText = null,
    bool IsRule = false)
{
    public static ReceiptDrawLine Rule() => new(string.Empty, IsRule: true);
}

/// <summary>
/// يبني سطور الريسيت بنفس ترتيب النسخة النصية: ترويسة المحل، بيانات المستند،
/// الأصناف، الإجماليات، الدفع، ثم الفوتر.
/// </summary>
public static class ReceiptDriverLayout
{
    /// <summary>أقصى عدد حروف في السطر للخط العادي (ورق 80 مم).</summary>
    public const int NormalLineWidth = 44;

    /// <summary>أقصى عدد حروف في سطر العنوان الكبير.</summary>
    public const int TitleLineWidth = 26;

    public static IReadOnlyList<ReceiptDrawLine> Build(
        PrintJobDto job,
        ReceiptTemplateDto template,
        CompanyProfileDto profile,
        BranchDto? branch,
        ReceiptDocumentData document)
    {
        var lines = new List<ReceiptDrawLine>();
        var name = ResolveName(profile);
        if (!string.IsNullOrWhiteSpace(name))
        {
            lines.Add(new ReceiptDrawLine(name, 13f, Bold: true, ReceiptLineAlignment.Center));
        }

        AddCentered(lines, ResolveAddress(profile, branch), 7.5f);
        var phones = ResolvePhones(profile, branch);
        if (phones is not null)
        {
            AddCentered(lines, $"ت: {phones}", 7.5f);
        }

        AddCentered(lines, ResolveTaxLine(profile, branch), 7.5f);
        AddCentered(lines, ResolveRegistryLine(profile, branch), 7.5f);

        lines.Add(ReceiptDrawLine.Rule());
        lines.Add(new ReceiptDrawLine(DocumentTypeLabel(job.DocumentType), 10f, Bold: true, ReceiptLineAlignment.Center));
        lines.Add(new ReceiptDrawLine("الرقم:", 8f, LeftText: job.DocumentNumber));
        lines.Add(new ReceiptDrawLine("التاريخ:", 8f, LeftText: document.DocumentDate.ToString("yyyy-MM-dd HH:mm")));

        if (!string.IsNullOrWhiteSpace(document.CustomerName))
        {
            lines.Add(new ReceiptDrawLine($"العميل: {document.CustomerName}"));
        }

        if (!string.IsNullOrWhiteSpace(branch?.Name))
        {
            lines.Add(new ReceiptDrawLine($"الفرع: {branch!.Name}"));
        }

        foreach (var header in (branch?.HeaderOverrides.FirstOrDefault()?.Text ?? string.Empty)
                     .Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            AddCentered(lines, header, 7.5f);
        }

        if (document.Lines is { Count: > 0 } && template.ShowCustomer)
        {
            lines.Add(ReceiptDrawLine.Rule());
            foreach (var (label, amount) in document.Lines)
            {
                lines.Add(new ReceiptDrawLine(label, 8f, LeftText: amount.ToString("N2")));
            }
        }

        lines.Add(ReceiptDrawLine.Rule());

        if (document.SubTotal is { } subTotal)
        {
            lines.Add(new ReceiptDrawLine("الإجمالي:", 8f, LeftText: subTotal.ToString("N2")));
        }

        if (document.DiscountAmount is { } discount && discount > 0)
        {
            lines.Add(new ReceiptDrawLine("الخصم:", 8f, LeftText: discount.ToString("N2")));
        }

        if (document.TaxAmount is { } taxAmount && taxAmount > 0)
        {
            lines.Add(new ReceiptDrawLine("الضريبة:", 8f, LeftText: taxAmount.ToString("N2")));
        }

        if (document.Total is { } total)
        {
            lines.Add(new ReceiptDrawLine("المستحق", 11f, Bold: true, LeftText: total.ToString("N2")));
        }

        if (!string.IsNullOrWhiteSpace(document.PaymentMethod))
        {
            lines.Add(new ReceiptDrawLine("الدفع:", 8f, LeftText: document.PaymentMethod));
        }

        if (document.PaidAmount is { } paid)
        {
            lines.Add(new ReceiptDrawLine("المدفوع:", 8f, LeftText: paid.ToString("N2")));
        }

        if (document.ChangeAmount is { } change && change > 0)
        {
            lines.Add(new ReceiptDrawLine("الباقي:", 8f, LeftText: change.ToString("N2")));
        }

        if (job.IsReprint)
        {
            lines.Add(new ReceiptDrawLine("إعادة طباعة", 8f, Bold: true, ReceiptLineAlignment.Center));
        }

        var returnPolicy = profile.ReturnPolicies.FirstOrDefault(p => p.Language == profile.PrimaryLanguage)?.Text
            ?? profile.ReturnPolicies.FirstOrDefault()?.Text;
        AddCentered(lines, returnPolicy, 7.5f);

        var footers = profile.LegalFooters
            .Select(f => f.Text)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .ToList();
        foreach (var footer in footers)
        {
            AddCentered(lines, footer, 7.5f);
        }

        var hasThanks = footers.Any(t => t.Contains("شكر", StringComparison.Ordinal))
            || (returnPolicy?.Contains("شكر", StringComparison.Ordinal) ?? false);
        if (!hasThanks)
        {
            AddCentered(lines, "شكرًا لتعاملكم معنا", 7.5f);
        }

        return lines;
    }

    private static void AddCentered(List<ReceiptDrawLine> lines, string? text, float fontSize)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var width = fontSize >= 10f ? TitleLineWidth : NormalLineWidth;
        foreach (var chunk in Wrap(text.Trim(), width))
        {
            lines.Add(new ReceiptDrawLine(chunk, fontSize, Alignment: ReceiptLineAlignment.Center));
        }
    }

    /// <summary>تقسيم النص لعرض السطر — العنوان الطويل بيتكسر بدل ما يتقطع.</summary>
    public static IEnumerable<string> Wrap(string text, int width)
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
        return string.IsNullOrWhiteSpace(tax) ? null : $"الرقم الضريبي: {tax.Trim()}";
    }

    private static string? ResolveRegistryLine(CompanyProfileDto profile, BranchDto? branch)
    {
        var registry = string.IsNullOrWhiteSpace(profile.CommercialRegistrationNo)
            ? branch?.CommercialRegistrationNo
            : profile.CommercialRegistrationNo;
        return string.IsNullOrWhiteSpace(registry) ? null : $"السجل التجاري: {registry.Trim()}";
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
