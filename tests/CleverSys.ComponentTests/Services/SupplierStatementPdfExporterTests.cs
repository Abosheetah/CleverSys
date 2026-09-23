using CleverSys.App.Services;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using Xunit;

namespace CleverSys.ComponentTests.Services;

public class SupplierStatementPdfExporterTests
{
    [Fact]
    public void BuildPdf_ProducesValidPdfBytes()
    {
        var exporter = new SupplierStatementPdfExporter();

        var bytes = exporter.BuildPdf(
            TestData.SupplierLedger("مؤسسة الهدى", -3000m, new[]
            {
                TestData.LedgerEntry(reference: "PUR-9", description: "فاتورة مشتريات", type: LedgerEntryType.Invoice,
                    credit: 1500m, runningBalance: -4500m),
                TestData.LedgerEntry(reference: "PAY-3", description: "سند صرف", type: LedgerEntryType.Payment,
                    debit: 500m, runningBalance: -4000m, reconciled: true)
            }, -4000m),
            TestData.CompanyProfile(name: "شركة النور", taxReg: "123-456-789"),
            new DateTime(2026, 1, 1),
            new DateTime(2026, 1, 31));

        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 1000, "PDF should contain substantial content.");
        Assert.True(
            bytes.Length >= 4
            && bytes[0] == 0x25
            && bytes[1] == 0x50
            && bytes[2] == 0x44
            && bytes[3] == 0x46,
            "Output must start with the %PDF magic header.");
    }
}