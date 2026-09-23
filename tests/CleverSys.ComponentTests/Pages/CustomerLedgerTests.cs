using Bunit;
using CleverSys.App.Components.Pages;
using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.CustomerLedgerModule;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class CustomerLedgerTests
{
    private static readonly Guid CustomerId = Guid.NewGuid();

    private static void WithLedger(Mock<ISender> sender, CustomerLedgerDto ledger, CustomerSummaryDto summary)
    {
        sender.Returns<GetCustomerLedgerQuery, CustomerLedgerDto>(ledger);
        sender.Returns<GetCustomerSummaryQuery, CustomerSummaryDto>(summary);
    }

    private static IRenderedComponent<CustomerLedger> Render(
        BunitContext ctx,
        Mock<ISender> sender,
        CustomerLedgerDto? ledger = null,
        CustomerSummaryDto? summary = null)
    {
        WithLedger(sender,
            ledger ?? TestData.CustomerLedger(),
            summary ?? TestData.CustomerSummary());
        return ctx.Render<CustomerLedger>(p => p.Add(x => x.CustomerId, CustomerId));
    }

    [Fact]
    public void Ledger_ShowsSummaryCards_Entries_AndOpeningRow()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        var invoice = TestData.LedgerEntry(
            reference: "INV-9", description: "فاتورة بيع", type: LedgerEntryType.Invoice,
            debit: 1500m, runningBalance: 4500m);
        var payment = TestData.LedgerEntry(
            reference: "PAY-3", description: "سند قبض", type: LedgerEntryType.Payment,
            credit: 500m, runningBalance: 4000m, reconciled: true);

        var ledger = TestData.CustomerLedger("أحمد", 3000m, new[] { invoice, payment }, 4000m);
        var summary = TestData.CustomerSummary(1500m, 500m, 4000m);

        using var cut = Render(ctx, sender, ledger, summary);

        Assert.Contains("الرصيد الافتتاحي", cut.Markup);
        Assert.Contains("INV-9", cut.Markup);
        Assert.Contains("PAY-3", cut.Markup);
        Assert.Contains(1500m.ToString("N2"), cut.Markup);
        Assert.Contains(500m.ToString("N2"), cut.Markup);
        Assert.Contains(4000m.ToString("N2"), cut.Markup);
        Assert.Contains("مدين (+)", cut.Markup);
        Assert.Contains("دائن (-)", cut.Markup);
        Assert.Contains("مسوى", cut.Markup);
        sender.Verify(m => m.Send(It.IsAny<GetCustomerLedgerQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        sender.Verify(m => m.Send(It.IsAny<GetCustomerSummaryQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Ledger_EmptyEntries_ShowsNoDataMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        using var cut = Render(ctx, sender, TestData.CustomerLedger(entries: []));

        Assert.Contains("لا توجد حركات في الفترة المحددة", cut.Markup);
    }

    [Fact]
    public void Ledger_OpenPaymentWizard_ShowsAndClosesModal()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        using var cut = Render(ctx, sender);

        cut.FindAll("button").First(b => b.TextContent.Contains("تسجيل سداد")).Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".modal-panel")));
        Assert.Contains("تأكيد السداد", cut.Markup);
        Assert.Contains("لا توجد فواتير مفتوحة", cut.Markup);

        cut.Find(".modal-close").Click();
        cut.WaitForAssertion(() => Assert.Equal(0, cut.FindAll(".modal-panel").Count));
    }

    [Fact]
    public void Ledger_PrintStatementPdf_ShowsSuccessMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        sender.Returns<GetCompanyProfileQuery, CompanyProfileBundleDto>(
            TestData.CompanyProfileBundle());

        using var cut = Render(ctx, sender);

        Assert.Contains("طباعة PDF (A5)", cut.Markup);

        cut.FindAll("button").First(b => b.TextContent.Contains("طباعة PDF")).Click();
        cut.WaitForAssertion(() => Assert.Contains("تم إنشاء كشف الحساب", cut.Markup));
    }
}