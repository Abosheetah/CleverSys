using Bunit;
using CleverSys.App.Components.Pages;
using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.SupplierLedgerModule;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class SupplierLedgerTests
{
    private static readonly Guid SupplierId = Guid.NewGuid();

    private static void WithLedger(Mock<ISender> sender, SupplierLedgerDto ledger, SupplierSummaryDto summary)
    {
        sender.Returns<GetSupplierLedgerQuery, SupplierLedgerDto>(ledger);
        sender.Returns<GetSupplierSummaryQuery, SupplierSummaryDto>(summary);
    }

    private static IRenderedComponent<SupplierLedger> Render(
        BunitContext ctx,
        Mock<ISender> sender,
        SupplierLedgerDto? ledger = null,
        SupplierSummaryDto? summary = null)
    {
        WithLedger(sender,
            ledger ?? TestData.SupplierLedger(),
            summary ?? TestData.SupplierSummary());
        return ctx.Render<SupplierLedger>(p => p.Add(x => x.SupplierId, SupplierId));
    }

    [Fact]
    public void Ledger_ShowsSummaryCards_Entries_AndOpeningRow()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        var invoice = TestData.LedgerEntry(
            reference: "PUR-9", description: "فاتورة مشتريات", type: LedgerEntryType.Invoice,
            credit: 1500m, runningBalance: -1500m);
        var payment = TestData.LedgerEntry(
            reference: "PAY-3", description: "سند صرف", type: LedgerEntryType.Payment,
            debit: 500m, runningBalance: -1000m, reconciled: true);

        var ledger = TestData.SupplierLedger("مؤسسة الهدى", 0m, new[] { invoice, payment }, -1000m);
        var summary = TestData.SupplierSummary(1500m, 500m, -1000m);

        using var cut = Render(ctx, sender, ledger, summary);

        Assert.Contains("الرصيد الافتتاحي", cut.Markup);
        Assert.Contains("PUR-9", cut.Markup);
        Assert.Contains("PAY-3", cut.Markup);
        Assert.Contains(1500m.ToString("N2"), cut.Markup);
        Assert.Contains(500m.ToString("N2"), cut.Markup);
        Assert.Contains((-1000m).ToString("N2"), cut.Markup);
        Assert.Contains("إجمالي المشتريات (دائن)", cut.Markup);
        Assert.Contains("إجمالي المدفوعات (مدين)", cut.Markup);
        Assert.Contains("مسوى", cut.Markup);
        sender.Verify(m => m.Send(It.IsAny<GetSupplierLedgerQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        sender.Verify(m => m.Send(It.IsAny<GetSupplierSummaryQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Ledger_EmptyEntries_ShowsNoDataMessage()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var _ = ctx;

        using var cut = Render(ctx, sender, TestData.SupplierLedger(entries: []));

        Assert.Contains("لا توجد حركات في الفترة المحددة", cut.Markup);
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