using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.CustomerLedgerModule;
using CleverSys.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CleverSys.App.Services;

/// <summary>
/// توليد PDF عربي (A5) لكشف حساب العميل بتصميم متوافق مع هوية التطبيق —
/// ترويسة بيانات المؤسسة + حركات الحساب مع الرصيد التراكمي.
/// </summary>
public interface ICustomerStatementPdfExporter
{
    byte[] BuildPdf(CustomerLedgerDto ledger, CompanyProfileDto profile, DateTime fromDate, DateTime toDate);
}

public sealed class CustomerStatementPdfExporter : ICustomerStatementPdfExporter
{
    private const string FontFamily = "Tahoma";

    // لوحة الهوية البصرية للتطبيق (app.css) — تركواز معدني + حبر + خطوط فاتحة.
    private const string Ink = "#1F2937";
    private const string InkDark = "#111827";
    private const string InkMuted = "#6B7280";
    private const string Teal = "#00A896";
    private const string TealDark = "#0E7C70";
    private const string TealSoft = "#E6F4F1";
    private const string Zebra = "#F8F9FA";
    private const string Hairline = "#E5E7EB";
    private const string Paper = "#FFFFFF";

    public CustomerStatementPdfExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] BuildPdf(CustomerLedgerDto ledger, CompanyProfileDto profile, DateTime fromDate, DateTime toDate)
    {
        var totalDebit = ledger.Entries.Sum(e => e.Debit);
        var totalCredit = ledger.Entries.Sum(e => e.Credit);
        var companyName = ResolveName(profile);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(11);
                page.PageColor(Paper);
                page.DefaultTextStyle(TextStyle.Default.FontFamily(FontFamily).FontSize(8).FontColor(Ink));
                page.ContentFromRightToLeft();

                page.Header().Column(header =>
                {
                    header.Item().Row(row =>
                    {
                        row.RelativeItem(2.5f).Column(identity =>
                        {
                            if (profile.StandardLogo?.Content is { Length: > 0 } logoBytes)
                            {
                                identity.Item().AlignRight().Height(16).Image(logoBytes);
                            }

                            identity.Item().Text(companyName)
                                .FontFamily(FontFamily).FontSize(15).Bold().FontColor(InkDark);

                            identity.Item().PaddingTop(1).Text(BuildIdentityLines(profile))
                                .FontFamily(FontFamily).FontSize(7).FontColor(InkMuted);

                            var contactLine = BuildContactLine(profile);
                            if (!string.IsNullOrWhiteSpace(contactLine))
                            {
                                identity.Item().PaddingTop(1).Text(contactLine)
                                    .FontFamily(FontFamily).FontSize(7).FontColor(InkMuted);
                            }
                        });

                        row.RelativeItem(2.5f).PaddingRight(6).Border(1).BorderColor(Hairline)
                            .Padding(7).Column(meta =>
                        {
                            meta.Item().AlignCenter().Text("كشف حساب العميل")
                                .FontFamily(FontFamily).FontSize(12).Bold().FontColor(TealDark);
                            meta.Item().PaddingTop(3).AlignCenter().Text($"الفترة: {fromDate:dd/MM/yyyy} إلى {toDate:dd/MM/yyyy}")
                                .FontFamily(FontFamily).FontSize(7.5f);
                            meta.Item().AlignCenter().Text($"تاريخ الطباعة: {DateTime.Now:dd/MM/yyyy HH:mm}")
                                .FontFamily(FontFamily).FontSize(7).FontColor(InkMuted);
                        });
                    });

                    header.Item().PaddingTop(5).LineHorizontal(1.5f).LineColor(Teal);
                });

                page.Content().Column(content =>
                {
                    content.Item().PaddingTop(8).Background(TealSoft).Padding(7).Row(summary =>
                    {
                        summary.RelativeItem(2f).Column(col =>
                        {
                            col.Item().Text("العميل").FontFamily(FontFamily).FontSize(7).FontColor(InkMuted);
                            col.Item().Text(ledger.CustomerName)
                                .FontFamily(FontFamily).FontSize(10).Bold().FontColor(InkDark);
                        });
                        summary.RelativeItem().Column(col =>
                        {
                            col.Item().AlignCenter().Text("الرصيد الافتتاحي").FontFamily(FontFamily).FontSize(7).FontColor(InkMuted);
                            col.Item().AlignCenter().Text(Fmt(ledger.OpeningBalance))
                                .FontFamily(FontFamily).FontSize(9.5f).Bold();
                        });
                        summary.RelativeItem().Column(col =>
                        {
                            col.Item().AlignCenter().Text("عدد الحركات").FontFamily(FontFamily).FontSize(7).FontColor(InkMuted);
                            col.Item().AlignCenter().Text(ledger.Entries.Count.ToString("N0"))
                                .FontFamily(FontFamily).FontSize(9.5f).Bold();
                        });
                    });

                    content.Item().PaddingTop(9).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(20);
                            cols.ConstantColumn(18);
                            cols.RelativeColumn(2f);
                            cols.ConstantColumn(21);
                            cols.ConstantColumn(21);
                            cols.ConstantColumn(24);
                        });

                        table.Header(h =>
                        {
                            HeaderCell(h.Cell(), "التاريخ");
                            HeaderCell(h.Cell(), "المرجع");
                            HeaderCell(h.Cell(), "البيان");
                            HeaderCell(h.Cell(), "مدين", center: true);
                            HeaderCell(h.Cell(), "دائن", center: true);
                            HeaderCell(h.Cell(), "الرصيد", center: true);
                        });

                        BodyCell(table.Cell(), "—", center: true);
                        BodyCell(table.Cell(), "—", center: true);
                        BodyCell(table.Cell(), "الرصيد الافتتاحي", bold: true);
                        BodyCell(table.Cell(), "—", center: true);
                        BodyCell(table.Cell(), "—", center: true);
                        BodyCell(table.Cell(), Fmt(ledger.OpeningBalance), center: true, bold: true);

                        var index = 0;
                        foreach (var entry in ledger.Entries)
                        {
                            var stripe = index++ % 2 == 1 ? Zebra : null;
                            BodyCell(table.Cell(), entry.TransactionDate.ToString("dd/MM/yyyy"), center: true, background: stripe);
                            BodyCell(table.Cell(), entry.ReferenceNumber, center: true, background: stripe);
                            BodyCell(table.Cell(), entry.Description, background: stripe);
                            BodyCell(table.Cell(), entry.Debit > 0 ? Fmt(entry.Debit) : "—", center: true, background: stripe);
                            BodyCell(table.Cell(), entry.Credit > 0 ? Fmt(entry.Credit) : "—", center: true, background: stripe);
                            BodyCell(table.Cell(), Fmt(entry.RunningBalance), center: true, bold: true, background: stripe);
                        }

                        CellSummary(table.Cell().ColumnSpan(3), "الإجمالي", background: TealSoft);
                        CellSummary(table.Cell(), Fmt(totalDebit), center: true, background: TealSoft);
                        CellSummary(table.Cell(), Fmt(totalCredit), center: true, background: TealSoft);
                        CellSummary(table.Cell(), Fmt(ledger.FinalBalance), center: true, bold: true, background: TealDark, color: Paper);
                    });

                    content.Item().PaddingTop(10).Background(TealDark).Padding(7).Row(band =>
                    {
                        band.RelativeItem().AlignRight().AlignMiddle().Text("الرصيد النهائي للسداد")
                            .FontFamily(FontFamily).FontSize(9).Bold().FontColor(Paper);
                        band.RelativeItem().AlignCenter().AlignMiddle().Text(ledger.FinalBalance >= 0 ? "مدين (يستحق)" : "دائن (لصالح العميل)")
                            .FontFamily(FontFamily).FontSize(7.5f).FontColor("#BAE6DF");
                        band.RelativeItem().AlignCenter().AlignMiddle().Text($"{Fmt(ledger.FinalBalance)} ج.م")
                            .FontFamily(FontFamily).FontSize(13).Bold().FontColor(Paper);
                    });
                });

                page.Footer().Column(footerCol =>
                {
                    footerCol.Item().LineHorizontal(0.8f).LineColor(Teal);
                    footerCol.Item().PaddingTop(4).Row(footer =>
                {
                    var legalFooter = string.Join("  •  ", profile.LegalFooters.Select(f => f.Text));
                    footer.RelativeItem(2f).AlignRight().Text(legalFooter)
                        .FontFamily(FontFamily).FontSize(6.5f).FontColor(InkMuted);
                    footer.RelativeItem().AlignCenter().Text(text =>
                    {
                        text.DefaultTextStyle(TextStyle.Default.FontFamily(FontFamily).FontSize(7).FontColor(InkMuted));
                        text.Span("صفحة ");
                        text.CurrentPageNumber();
                        text.Span(" من ");
                        text.TotalPages();
                    });
                    footer.RelativeItem().AlignLeft().Text("مُصدَّر آليًا من CleverSys")
                        .FontFamily(FontFamily).FontSize(6.5f).FontColor(InkMuted);
                });
                });
            });
        }).GeneratePdf();
    }

    private static string ResolveName(CompanyProfileDto profile) =>
        profile.Names.FirstOrDefault(n => n.Language == profile.PrimaryLanguage)?.Text
        ?? profile.Names.FirstOrDefault()?.Text
        ?? string.Empty;

    private static string BuildIdentityLines(CompanyProfileDto profile)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(profile.TaxRegistrationNumber))
        {
            parts.Add($"الرقم الضريبي: {profile.TaxRegistrationNumber}");
        }

        if (!string.IsNullOrWhiteSpace(profile.CommercialRegistrationNo))
        {
            parts.Add($"س.ت: {profile.CommercialRegistrationNo}");
        }

        return string.Join("   ", parts);
    }

    private static string BuildContactLine(CompanyProfileDto profile)
    {
        var parts = new List<string>();
        if (profile.Contact is not null)
        {
            if (!string.IsNullOrWhiteSpace(profile.Contact.Phone))
            {
                parts.Add($"هاتف: {profile.Contact.Phone}");
            }

            if (!string.IsNullOrWhiteSpace(profile.Contact.Mobile))
            {
                parts.Add($"موبايل: {profile.Contact.Mobile}");
            }

            if (!string.IsNullOrWhiteSpace(profile.Contact.Address))
            {
                parts.Add(profile.Contact.Address);
            }
        }

        if (profile.Address is not null)
        {
            var addressLine = string.Join("، ", new[]
            {
                profile.Address.Line1,
                profile.Address.Line2,
                profile.Address.City,
                profile.Address.Governorate
            }.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (!string.IsNullOrWhiteSpace(addressLine))
            {
                parts.Add(addressLine);
            }
        }

        return string.Join("  •  ", parts);
    }

    private static string Fmt(decimal value) => value.ToString("N2");

    private static void HeaderCell(QuestPDF.Infrastructure.IContainer cell, string text, bool center = false) =>
        cell.BorderBottom(1f).BorderColor(Teal).Background(TealSoft).Padding(3.5f)
            .Element(c => center ? c.AlignCenter() : c.AlignRight())
            .Text(text).FontFamily(FontFamily).FontSize(7.5f).Bold().FontColor(InkDark);

    private static void BodyCell(
        QuestPDF.Infrastructure.IContainer cell,
        string text,
        bool center = false,
        bool bold = false,
        string? background = null)
    {
        var styled = cell.BorderBottom(0.4f).BorderColor(Hairline).Padding(3);
        if (background is not null)
        {
            styled = styled.Background(background);
        }

        var textBlock = styled.Element(c => center ? c.AlignCenter() : c.AlignRight())
            .Text(text).FontFamily(FontFamily).FontSize(7.5f).FontColor(Ink);
        if (bold)
        {
            textBlock.Bold();
        }
    }

    private static void CellSummary(
        QuestPDF.Infrastructure.IContainer cell,
        string text,
        bool center = false,
        bool bold = false,
        string? background = null,
        string? color = null)
    {
        var styled = cell.BorderTop(1.2f).BorderColor(Hairline).Padding(3.5f);
        if (background is not null)
        {
            styled = styled.Background(background);
        }

        var textBlock = styled.Element(c => center ? c.AlignCenter() : c.AlignRight())
            .Text(text).FontFamily(FontFamily).FontSize(7.5f);
        if (bold)
        {
            textBlock = textBlock.Bold();
        }

        textBlock.FontColor(color ?? Ink);
    }
}