using System.Text;
using CleverSys.App.Services.Printing;
using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.Printing;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;

namespace CleverSys.ComponentTests.Services;

public class ReceiptRendererTests
{
    private const string DoubleHeightOn = "\u001B\u0021\u0010";
    private const string FontReset = "\u001B\u0021\u0000";
    private const string CutCommand = "\u001D\u0056\u0042\u0000";

    private readonly ReceiptRenderer _renderer = new();

    private static readonly DateTime DocumentDate = new(2026, 9, 28, 14, 30, 0);

    private static ReceiptDocumentData Document(params (string Name, decimal Amount)[] lines) =>
        new(lines.Select(l => new KeyValuePair<string, decimal>(l.Name, l.Amount)).ToList(), DocumentDate);

    private static ReceiptDocumentData DocumentWithTotals() =>
        new(
            new List<KeyValuePair<string, decimal>> { new("شامبو × 2", 40m), new("مياه × 1", 15m) },
            DocumentDate,
            "أحمد علي",
            60m,
            5m,
            null,
            55m,
            "نقدي",
            60m,
            5m);

    private static string ThermalText(
        ReceiptRenderer renderer,
        ReceiptDocumentType docType = ReceiptDocumentType.SaleReceipt,
        bool showCustomer = true,
        string printerName = "EPSON-TM88",
        CompanyProfileDto? profile = null,
        ReceiptDocumentData? document = null,
        BranchDto? branch = null) =>
        Encoding.UTF8.GetString(renderer.BuildThermalText(
            CreateJob(docType: docType, printerName: printerName),
            TestData.ReceiptTemplate(showCustomer: showCustomer),
            profile ?? TestData.CompanyProfile(taxReg: "123-456-789"),
            branch ?? TestData.Branch(),
            document ?? Document(("شامبو", 40m), ("مياه", 15m))));

    private static PrintJobDto CreateJob(
        Guid? id = null,
        string number = "SALE-100",
        ReceiptDocumentType docType = ReceiptDocumentType.SaleReceipt,
        string? printerName = null,
        bool isReprint = false,
        Guid? branchId = null) =>
        TestData.PrintJob(id: id, number: number, docType: docType, printerName: printerName, isReprint: isReprint, branchId: branchId);

    /// <summary>ملف شركة فاضي من كل حقل اختياري — لاختبار إن الريسيت ما يطلعش سطور فاضية.</summary>
    private static CompanyProfileDto MinimalProfile() =>
        new(
            Guid.NewGuid(),
            "ar",
            new List<string> { "ar" },
            new List<LocalizedTextDto> { new("ar", "محل صغير") },
            new List<LocalizedTextDto>(),
            new List<LocalizedTextDto>(),
            string.Empty,
            null,
            null,
            false,
            null,
            null,
            null,
            null,
            null,
            new PrintConfigurationDto(PrintTrigger.PromptBeforePrint, ReceiptTemplateType.Thermal58, 1),
            1);

    [Fact]
    public void Thermal_Build_PutsShopNameFirstInDoubleHeight()
    {
        var text = ThermalText(_renderer);

        var nameIndex = text.IndexOf("شركة النور", StringComparison.Ordinal);
        Assert.True(nameIndex > 0);
        Assert.Contains(DoubleHeightOn, text[..nameIndex]);
        Assert.Contains(FontReset, text);
    }

    [Fact]
    public void Thermal_Build_PrintsAddressPhoneTaxAndRegistry()
    {
        var text = ThermalText(_renderer);

        Assert.Contains("شارع النصر", text);
        // أرقام الفرع الأول وبعدها أرقام المحل — مفيش رقم بيضيع (كان الفرع بيحل محل المحل).
        Assert.Contains("ت: 02 / 01000000000 / 0233333333", text);
        Assert.Contains("الرقم الضريبي: 123-456-789", text);
        Assert.Contains("السجل التجاري: CR-001", text);
    }

    [Fact]
    public void Thermal_Build_OrdersHeaderThenDocumentThenItemsThenTotals()
    {
        var text = ThermalText(_renderer, document: DocumentWithTotals());

        var name = text.IndexOf("شركة النور", StringComparison.Ordinal);
        var address = text.IndexOf("شارع النصر", StringComparison.Ordinal);
        var tax = text.IndexOf("الرقم الضريبي", StringComparison.Ordinal);
        var docType = text.IndexOf("إيصال بيع", StringComparison.Ordinal);
        var number = text.IndexOf("SALE-100", StringComparison.Ordinal);
        var customer = text.IndexOf("العميل", StringComparison.Ordinal);
        var item = text.IndexOf("شامبو", StringComparison.Ordinal);
        var total = text.IndexOf("المستحق", StringComparison.Ordinal);
        var thanks = text.IndexOf("شكر", StringComparison.Ordinal);

        Assert.True(name >= 0 && address > name, "اسم المحل لازم ييجي قبل العنوان");
        Assert.True(tax > address, "البيانات الضريبية بعد العنوان");
        Assert.True(docType > tax, "نوع المستند بعد الترويسة");
        Assert.True(number > docType, "رقم الفاتورة بعد نوع المستند");
        Assert.True(customer > number, "العميل بعد الرقم");
        Assert.True(item > customer, "الأصناف بعد العميل");
        Assert.True(total > item, "الإجمالي بعد الأصناف");
        Assert.True(thanks > total, "الشكر في الآخر");
    }

    [Fact]
    public void Thermal_Build_DoesNotPrintPrinterNameOrCopies()
    {
        var text = ThermalText(_renderer);

        Assert.DoesNotContain("الطابعة", text);
        Assert.DoesNotContain("EPSON-TM88", text);
        Assert.DoesNotContain("العدد", text);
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
    public void Thermal_Build_PrintsTotalsPaymentAndChange()
    {
        var text = ThermalText(_renderer, document: DocumentWithTotals());

        Assert.Contains("الإجمالي", text);
        Assert.Contains("60.00", text);
        Assert.Contains("الخصم", text);
        Assert.Contains("5.00", text);
        Assert.Contains("المستحق", text);
        Assert.Contains("55.00", text);
        Assert.Contains("الدفع", text);
        Assert.Contains("نقدي", text);
        Assert.Contains("المدفوع", text);
        Assert.Contains("الباقي", text);
    }

    [Fact]
    public void Thermal_Build_OmitsEmptyCompanyFields()
    {
        // فرع بلا بيانات ضريبية ولا اتصال ولا هيدر: الاختبار عن حقول ملف الشركة الفاضية،
        // وأي بيانات من الفرع كانت هتظهر في الريسيت وتخرب الفحص.
        var bareBranch = TestData.Branch(name: "فرع ١", header: string.Empty, taxReg: null, withContact: false);
        var text = ThermalText(_renderer, profile: MinimalProfile(), document: Document(), branch: bareBranch);

        Assert.Contains("محل صغير", text);
        Assert.DoesNotContain("الرقم الضريبي", text);
        Assert.DoesNotContain("السجل التجاري", text);
        Assert.DoesNotContain("ت:", text);
        Assert.DoesNotContain("العميل", text);
        Assert.DoesNotContain("المستحق", text);
        Assert.DoesNotContain("الباقي", text);
    }

    [Fact]
    public void Thermal_Build_PrintsThankYouOnce()
    {
        var withFooter = ThermalText(_renderer);
        Assert.Equal(1, CountOccurrences(withFooter, "شكر"));

        var withoutFooter = ThermalText(_renderer, profile: MinimalProfile());
        Assert.Contains("شكرًا لتعاملكم معنا", withoutFooter);
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    [Fact]
    public void Thermal_Build_Reprint_IsMarked()
    {
        var text = Encoding.UTF8.GetString(_renderer.BuildThermalText(
            CreateJob(isReprint: true),
            TestData.ReceiptTemplate(),
            TestData.CompanyProfile(),
            TestData.Branch(),
            Document()));

        Assert.Contains("إعادة طباعة", text);
    }

    [Fact]
    public void Thermal_Build_EndsWithEscapeCutCommand()
    {
        var text = ThermalText(_renderer);
        Assert.EndsWith(CutCommand, text.TrimEnd('\r', '\n'));
    }

    [Fact]
    public void Thermal_Build_Thermal80_UsesWiderSeparator()
    {
        var text = Encoding.UTF8.GetString(_renderer.BuildThermalText(
            CreateJob(),
            TestData.ReceiptTemplate(type: ReceiptTemplateType.Thermal80, paperWidthMm: 80),
            TestData.CompanyProfile(),
            TestData.Branch(),
            Document()));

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
            new ReceiptDocumentData(new List<KeyValuePair<string, decimal>>(), DocumentDate)));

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
            Document(("شامبو", 40m)));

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
            Document());

        Assert.NotEmpty(pdf);
    }
}
