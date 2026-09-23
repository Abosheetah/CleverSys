using System.Text;
using CleverSys.App.Services.Printing;
using CleverSys.Application.Features.Printing;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;

namespace CleverSys.ComponentTests.Services;

public class ReceiptRendererTests
{
    private readonly ReceiptRenderer _renderer = new();

    private static string ThermalText(
        ReceiptRenderer renderer,
        ReceiptDocumentType docType = ReceiptDocumentType.SaleReceipt,
        bool showCustomer = true,
        string printerName = "EPSON-TM88") =>
        Encoding.UTF8.GetString(renderer.BuildThermalText(
            CreateJob(docType: docType, printerName: printerName),
            TestData.ReceiptTemplate(showCustomer: showCustomer),
            TestData.CompanyProfile(taxReg: "123-456-789"),
            TestData.Branch(),
            new List<KeyValuePair<string, decimal>> { new("شامبو", 40m), new("مياه", 15m) }));

    private static PrintJobDto CreateJob(
        Guid? id = null,
        string number = "SALE-100",
        ReceiptDocumentType docType = ReceiptDocumentType.SaleReceipt,
        string? printerName = null,
        bool isReprint = false,
        Guid? branchId = null) =>
        TestData.PrintJob(id: id, number: number, docType: docType, printerName: printerName, isReprint: isReprint, branchId: branchId);

    [Fact]
    public void Thermal_Build_ContainsCompanyNameTaxAndDocumentHeader()
    {
        var text = ThermalText(_renderer);

        Assert.Contains("شركة النور", text);
        Assert.Contains("الرقم الضريبي: 123-456-789", text);
        Assert.Contains("إيصال بيع", text);
        Assert.Contains("SALE-100", text);
        Assert.Contains("الطابعة", text);
        Assert.Contains("EPSON-TM88", text);
    }

    [Fact]
    public void Thermal_Build_ContainsBranchNameAndCustomHeader()
    {
        var text = ThermalText(_renderer);

        Assert.Contains("فرع المهندسين", text);
        Assert.Contains("فرع المهندسين — ت:", text);
    }

    [Fact]
    public void Thermal_Build_RendersLinesOnlyWhenShowCustomer()
    {
        var withLines = ThermalText(_renderer, showCustomer: true);
        Assert.Contains("شامبو", withLines);
        Assert.Contains("مياه", withLines);

        var withoutLines = ThermalText(_renderer, showCustomer: false);
        Assert.DoesNotContain("شامبو", withoutLines);
        Assert.DoesNotContain("مياه", withoutLines);
    }

    [Fact]
    public void Thermal_Build_ContainsLegalFooterAndCopies()
    {
        var text = ThermalText(_renderer);

        Assert.Contains("شكراً لتعاملكم معنا", text);
        Assert.Contains("العدد", text);
        Assert.Contains("1", text);
    }

    [Fact]
    public void Thermal_Build_Reprint_IsMarked()
    {
        var text = Encoding.UTF8.GetString(_renderer.BuildThermalText(
            CreateJob(isReprint: true),
            TestData.ReceiptTemplate(),
            TestData.CompanyProfile(),
            TestData.Branch(),
            null));

        Assert.Contains("إعادة طباعة", text);
    }

    [Fact]
    public void Thermal_Build_EndsWithEscapeCutCommand()
    {
        const string cutCommand = "\u001D\u0056\u0042\u0000";
        var text = ThermalText(_renderer);
        Assert.EndsWith(cutCommand, text.TrimEnd('\r', '\n'));
    }

    [Fact]
    public void Thermal_Build_Thermal80_UsesWiderSeparator()
    {
        var text = Encoding.UTF8.GetString(_renderer.BuildThermalText(
            CreateJob(),
            TestData.ReceiptTemplate(type: ReceiptTemplateType.Thermal80, paperWidthMm: 80),
            TestData.CompanyProfile(),
            TestData.Branch(),
            null));

        var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        var separator = lines.First(line => line.Length > 0 && line.TrimEnd('\r').All(c => c == '='));
        Assert.Equal(44, separator.TrimEnd('\r').Length);
    }

    [Fact]
    public void Thermal_NoLines_NeverRendersLineSection()
    {
        var text = Encoding.UTF8.GetString(_renderer.BuildThermalText(
            CreateJob(),
            TestData.ReceiptTemplate(showCustomer: true),
            TestData.CompanyProfile(),
            TestData.Branch(),
            new List<KeyValuePair<string, decimal>>()));

        Assert.DoesNotContain("شامبو", text);
    }

    [Fact]
    public void A4TaxInvoice_Build_ReturnsValidPdfBytes()
    {
        var pdf = _renderer.BuildA4Pdf(
            CreateJob(),
            TestData.ReceiptTemplate(type: ReceiptTemplateType.A4TaxInvoice, encoding: ReceiptEncoding.Pdf, paperWidthMm: 210),
            TestData.CompanyProfile(),
            TestData.Branch(),
            new List<KeyValuePair<string, decimal>> { new("شامبو", 40m) });

        Assert.NotEmpty(pdf);
        Assert.True(pdf.Length > 1000, "PDF المولّد قصير جداً — قد يكون غير مكتمل.");
        Assert.Equal((byte)'%', pdf[0]);
        Assert.Equal((byte)'P', pdf[1]);
    }

    [Fact]
    public void A4Simplified_Build_ReturnsNonEmptyPdf()
    {
        var pdf = _renderer.BuildA4Pdf(
            CreateJob(),
            TestData.ReceiptTemplate(type: ReceiptTemplateType.A4Simplified, encoding: ReceiptEncoding.Pdf, paperWidthMm: 210),
            TestData.CompanyProfile(),
            TestData.Branch(),
            null);

        Assert.NotEmpty(pdf);
    }
}