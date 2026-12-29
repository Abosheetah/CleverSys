using CleverSys.App.Services.Printing;
using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.Printing;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// تخطيط الريسيت المطبوع عبر الدرايفر: نفس الترتيب والمحتوى اللي بيتطبع في المسار النصي،
/// بس كسطور جاهزة للرسم — من غير أي اتصال بطابعة.
/// </summary>
public class ReceiptDriverLayoutTests
{
    private static readonly DateTime DocumentDate = new(2026, 9, 28, 14, 30, 0);

    private static ReceiptDocumentData Document() =>
        new(
            new List<KeyValuePair<string, decimal>>
            {
                new("شامبو × 2", 40m),
                new("مياه × 1", 15m),
            },
            DocumentDate,
            "أحمد علي",
            60m,
            5m,
            null,
            55m,
            "نقدي",
            60m,
            5m);

    private static PrintJobDto Job(bool isReprint = false) =>
        TestData.PrintJob(number: "SALE-100", docType: ReceiptDocumentType.SaleReceipt, isReprint: isReprint);

    private static IReadOnlyList<ReceiptDrawLine> Layout(
        CompanyProfileDto? profile = null,
        ReceiptDocumentData? document = null,
        bool isReprint = false,
        BranchDto? branch = null) =>
        ReceiptDriverLayout.Build(
            Job(isReprint),
            TestData.ReceiptTemplate(showCustomer: true),
            profile ?? TestData.CompanyProfile(),
            branch ?? TestData.Branch(),
            document ?? Document());

    [Fact]
    public void Build_StartsWithShopNameAsBigCenteredLine()
    {
        var lines = Layout();

        Assert.Equal("شركة النور", lines[0].Text);
        Assert.True(lines[0].FontSize >= 12f);
        Assert.True(lines[0].Bold);
        Assert.Equal(ReceiptLineAlignment.Center, lines[0].Alignment);
    }

    [Fact]
    public void Build_OrdersHeaderDocumentItemsTotalsFooter()
    {
        var lines = Layout();
        var text = string.Join("\n", lines.Select(l => $"{l.Text}|{l.LeftText}"));

        var name = text.IndexOf("شركة النور", StringComparison.Ordinal);
        var address = text.IndexOf("شارع النصر", StringComparison.Ordinal);
        var tax = text.IndexOf("الرقم الضريبي", StringComparison.Ordinal);
        var docType = text.IndexOf("إيصال بيع", StringComparison.Ordinal);
        var number = text.IndexOf("SALE-100", StringComparison.Ordinal);
        var customer = text.IndexOf("العميل", StringComparison.Ordinal);
        var item = text.IndexOf("شامبو", StringComparison.Ordinal);
        var total = text.IndexOf("المستحق", StringComparison.Ordinal);
        var thanks = text.IndexOf("شكر", StringComparison.Ordinal);

        Assert.True(name >= 0 && address > name);
        Assert.True(tax > address);
        Assert.True(docType > tax);
        Assert.True(number > docType);
        Assert.True(customer > number);
        Assert.True(item > customer);
        Assert.True(total > item);
        Assert.True(thanks > total);
    }

    [Fact]
    public void Build_PrintsLabelRightAndAmountLeft()
    {
        var lines = Layout();
        var numberLine = lines.First(l => l.Text == "الرقم:");
        Assert.Equal("SALE-100", numberLine.LeftText);

        var totalLine = lines.First(l => l.Text == "المستحق");
        Assert.Equal("55.00", totalLine.LeftText);
        Assert.True(totalLine.Bold);
        Assert.True(totalLine.FontSize > 10f);

        Assert.Contains(lines, l => l.Text == "شامبو × 2" && l.LeftText == "40.00");
        Assert.Contains(lines, l => l.Text == "الدفع:" && l.LeftText == "نقدي");
        Assert.Contains(lines, l => l.Text == "الباقي:" && l.LeftText == "5.00");
    }

    [Fact]
    public void Build_OmitsEmptyCompanyFields()
    {
        var minimal = new CompanyProfileDto(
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

        // الفرع كمان لازم يكون فاضي من الرقم الضريبي وجهة الاتصال، وإلا بيتطبعوا هم كمان
        // (الدرايفر بياخد رقم الفرع لو رقم الشركة فاضي — وده سلوك مقصود).
        var emptyBranch = TestData.Branch(taxReg: null, withContact: false, header: "فرع صغير");

        // مستند فاضي كذلك: العميل والإجماليات مش موجودة، فما لازمش يطلع لهم سطر بعنوان فاضي.
        var emptyDocument = new ReceiptDocumentData(new List<KeyValuePair<string, decimal>>(), DocumentDate);

        var text = string.Join("\n", Layout(profile: minimal, document: emptyDocument, branch: emptyBranch).Select(l => l.Text));

        Assert.Contains("محل صغير", text);
        Assert.DoesNotContain("الرقم الضريبي", text);
        Assert.DoesNotContain("السجل التجاري", text);
        Assert.DoesNotContain("العميل", text);
        Assert.DoesNotContain("المستحق", text);
        Assert.DoesNotContain("الباقي", text);
    }

    [Fact]
    public void Build_MarksReprint()
    {
        var lines = Layout(isReprint: true);

        Assert.Contains(lines, l => l.Text == "إعادة طباعة");
    }

    [Fact]
    public void Build_PrintsThanksOnce()
    {
        var lines = Layout();

        Assert.Equal(1, lines.Count(l => l.Text.Contains("شكر", StringComparison.Ordinal)));
    }

    [Fact]
    public void Wrap_SplitsLongTextOnWordBoundaries()
    {
        var chunks = ReceiptDriverLayout.Wrap("شارع النصر - خلف البنك - الجيزة - الجيزة", 20).ToList();

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, chunk => Assert.True(chunk.Length <= 20));
    }

    [Fact]
    public void Build_IncludesRulesBetweenSections()
    {
        var lines = Layout();

        Assert.True(lines.Count(l => l.IsRule) >= 3, "المفروض فيه خطوط فاصلة بين الترويسة والمستند والأصناف والإجماليات.");
    }
}
