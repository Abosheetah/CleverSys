using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.CustomerLedgerModule;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using QuestColors = QuestPDF.Helpers.Colors;

namespace CleverSys.App.Services;

/// <summary>
/// توليد PDF عربي (A5) لكشف حساب العميل — ترويسة بيانات المؤسسة + حركات الحساب مع الرصيد التراكمي.
/// </summary>
public interface ICustomerStatementPdfExporter
{
    byte[] BuildPdf(CustomerLedgerDto ledger, CompanyProfileDto profile, DateTime fromDate, DateTime toDate);
}

public sealed class CustomerStatementPdfExporter : ICustomerStatementPdfExporter
{
    private const string FontFamily = "Tahoma";

    public CustomerStatementPdfExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] BuildPdf(CustomerLedgerDto ledger, CompanyProfileDto profile, DateTime fromDate, DateTime toDate)
    {
        var openingDebit = ledger.Entries.Sum(e => e.Debit);
        var openingCredit = ledger.Entries.Sum(e => e.Credit);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(12);
                page.PageColor(QuestColors.White);
                page.DefaultTextStyle(TextStyle.Default.FontFamily(FontFamily).FontSize(8));
                page.ContentFromRightToLeft();

                page.Header().Column(header =>
                {
                    if (profile.StandardLogo?.Content is { Length: > 0 } logoBytes)
                    {
                        header.Item().AlignCenter().Height(20).Image(logoBytes);
                    }

                    header.Item().AlignCenter().Text(ResolveName(profile))
                        .FontFamily(FontFamily).FontSize(16).Bold();

                    if (!string.IsNullOrWhiteSpace(profile.TaxRegistrationNumber))
                    {
                        header.Item().AlignCenter().Text($"الرقم الضريبي: {profile.TaxRegistrationNumber}")
                            .FontFamily(FontFamily).FontSize(8).FontColor(QuestColors.Grey.Darken2);
                    }

                    if (!string.IsNullOrWhiteSpace(profile.CommercialRegistrationNo))
                    {
                        header.Item().AlignCenter().Text($"رقم السجل التجاري: {profile.CommercialRegistrationNo}")
                            .FontFamily(FontFamily).FontSize(8).FontColor(QuestColors.Grey.Darken2);
                    }

                    var contactParts = new List<string>();
                    if (profile.Contact is not null)
                    {
                        if (!string.IsNullOrWhiteSpace(profile.Contact.Phone))
                        {
                            contactParts.Add($"هاتف: {profile.Contact.Phone}");
                        }

                        if (!string.IsNullOrWhiteSpace(profile.Contact.Mobile))
                        {
                            contactParts.Add($"موبايل: {profile.Contact.Mobile}");
                        }

                        if (!string.IsNullOrWhiteSpace(profile.Contact.Address))
                        {
                            contactParts.Add(profile.Contact.Address);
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
                            contactParts.Add(addressLine);
                        }
                    }

                    if (contactParts.Count > 0)
                    {
                        header.Item().AlignCenter().Text(string.Join("  •  ", contactParts))
                            .FontFamily(FontFamily).FontSize(7).FontColor(QuestColors.Grey.Darken1);
                    }

                    header.Item().PaddingTop(4).AlignCenter().Text("كشف حساب العميل")
                        .FontFamily(FontFamily).FontSize(12).Bold();
                    header.Item().PaddingBottom(5).LineHorizontal(1f).LineColor(QuestColors.Blue.Darken3);
                });

                page.Content().Column(content =>
                {
                    content.Item().PaddingTop(3).Row(row =>
                    {
                        row.RelativeItem().Text($"العميل: {ledger.CustomerName}")
                            .FontFamily(FontFamily).FontSize(9).Bold();
                        row.RelativeItem().AlignCenter().Text($"الفترة: {fromDate:yyyy-MM-dd} إلى {toDate:yyyy-MM-dd}")
                            .FontFamily(FontFamily).FontSize(8);
                        row.RelativeItem().AlignRight().Text($"الرصيد الافتتاحي: {Fmt(ledger.OpeningBalance)}")
                            .FontFamily(FontFamily).FontSize(8);
                    });

                    content.Item().PaddingTop(8).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(23);
                            cols.ConstantColumn(20);
                            cols.RelativeColumn(2f);
                            cols.ConstantColumn(24);
                            cols.ConstantColumn(24);
                            cols.ConstantColumn(27);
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

                        foreach (var entry in ledger.Entries)
                        {
                            BodyCell(table.Cell(), entry.TransactionDate.ToString("dd/MM/yyyy"), center: true);
                            BodyCell(table.Cell(), entry.ReferenceNumber, center: true);
                            BodyCell(table.Cell(), entry.Description);
                            BodyCell(table.Cell(), entry.Debit > 0 ? Fmt(entry.Debit) : "—", center: true);
                            BodyCell(table.Cell(), entry.Credit > 0 ? Fmt(entry.Credit) : "—", center: true);
                            BodyCell(table.Cell(), Fmt(entry.RunningBalance), center: true, bold: true);
                        }

                        BodyCell(table.Cell().ColumnSpan(3), "الإجمالي", bold: true, background: true);
                        BodyCell(table.Cell(), Fmt(openingDebit), center: true, bold: true, background: true);
                        BodyCell(table.Cell(), Fmt(openingCredit), center: true, bold: true, background: true);
                        BodyCell(table.Cell(), Fmt(ledger.FinalBalance), center: true, bold: true, background: true);
                    });

                    content.Item().PaddingTop(6).AlignRight().Text($"الرصيد النهائي المستحق: {Fmt(ledger.FinalBalance)}")
                        .FontFamily(FontFamily).FontSize(9).Bold();
                });

                page.Footer().PaddingTop(6).Row(row =>
                {
                    row.RelativeItem().AlignLeft().Text($"تاريخ الطباعة: {DateTime.Now:yyyy-MM-dd HH:mm}")
                        .FontFamily(FontFamily).FontSize(7).FontColor(QuestColors.Grey.Darken1);
                    row.RelativeItem().AlignCenter().Text(text =>
                    {
                        text.DefaultTextStyle(TextStyle.Default.FontFamily(FontFamily).FontSize(7).FontColor(QuestColors.Grey.Darken1));
                        text.Span("صفحة ");
                        text.CurrentPageNumber();
                        text.Span(" من ");
                        text.TotalPages();
                    });
                    row.RelativeItem().AlignRight().Text(string.Join("، ", profile.LegalFooters.Select(f => f.Text)))
                        .FontFamily(FontFamily).FontSize(7).FontColor(QuestColors.Grey.Darken1);
                });
            });
        }).GeneratePdf();
    }

    private static string ResolveName(CompanyProfileDto profile) =>
        profile.Names.FirstOrDefault(n => n.Language == profile.PrimaryLanguage)?.Text
        ?? profile.Names.FirstOrDefault()?.Text
        ?? string.Empty;

    private static string Fmt(decimal value) => value.ToString("N2");

    private static QuestPDF.Fluent.TextBlockDescriptor HeaderCell(
        QuestPDF.Infrastructure.IContainer cell, string text, bool center = false) =>
        cell.BorderBottom(0.8f).Padding(3).Background(QuestColors.Blue.Darken3)
            .Element(c => center ? c.AlignCenter() : c.AlignRight())
            .Text(text).FontFamily(FontFamily).FontSize(7.5f).Bold().FontColor(QuestColors.White);

    private static QuestPDF.Fluent.TextBlockDescriptor BodyCell(
        QuestPDF.Infrastructure.IContainer cell, string text, bool center = false, bool bold = false, bool background = false)
    {
        var styled = cell.BorderBottom(0.4f).Padding(3);
        if (background)
        {
            styled = styled.Background(QuestColors.Grey.Lighten3);
        }

        var textBlock = styled.Element(c => center ? c.AlignCenter() : c.AlignRight())
            .Text(text).FontFamily(FontFamily).FontSize(7.5f);
        return bold ? textBlock.Bold() : textBlock;
    }
}