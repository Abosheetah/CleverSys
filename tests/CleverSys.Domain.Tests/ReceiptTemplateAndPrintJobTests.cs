using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

public sealed class ReceiptTemplateTests
{
    [Fact]
    public void Create_Thermal58_ConfiguresEscPosAndPaperWidth()
    {
        var template = ReceiptTemplate.Create("إيصال حراري 58مم", ReceiptTemplateType.Thermal58);

        Assert.Equal(ReceiptEncoding.EscPos, template.Encoding);
        Assert.Equal(58, template.PaperWidthMm);
        Assert.Equal(42, template.MaxCharsPerLine);
        Assert.Equal(1, template.Version);
        Assert.True(template.IsActive);
    }

    [Fact]
    public void Create_A4TaxInvoice_ConfiguresPdfAndPaperWidth()
    {
        var template = ReceiptTemplate.Create("فاتورة ضريبية A4", ReceiptTemplateType.A4TaxInvoice);

        Assert.Equal(ReceiptEncoding.Pdf, template.Encoding);
        Assert.Equal(210, template.PaperWidthMm);
    }

    [Fact]
    public void Create_EmptyName_Throws()
    {
        Assert.Throws<ArgumentException>(() => ReceiptTemplate.Create("  ", ReceiptTemplateType.Thermal80));
    }

    [Fact]
    public void Create_WithDocumentTypes_FiltersEnabledDocuments()
    {
        var template = ReceiptTemplate.Create("قالب الإيصالات", ReceiptTemplateType.Thermal80,
            enabledDocumentTypes: ReceiptDocumentType.SaleReceipt | ReceiptDocumentType.SalesReturn);

        Assert.True(template.Supports(ReceiptDocumentType.SaleReceipt));
        Assert.True(template.Supports(ReceiptDocumentType.SalesReturn));
        Assert.False(template.Supports(ReceiptDocumentType.CreditNote));
    }

    [Fact]
    public void Supports_None_IsAlwaysFalse_EvenWhenMaskedIn()
    {
        var template = ReceiptTemplate.Create("قالب", ReceiptTemplateType.Thermal80, ReceiptDocumentType.All);

        Assert.False(template.Supports(ReceiptDocumentType.None));
    }

    [Fact]
    public void ConfigureLayout_InvalidCopies_Throws()
    {
        var template = ReceiptTemplate.Create("قالب", ReceiptTemplateType.Thermal80);

        Assert.Throws<ArgumentException>(() => template.ConfigureLayout(true, true, true, true, true, true, true, true, copies: 0));
    }

    [Fact]
    public void ConfigureLayout_UpdatesTogglesAndBumpsVersion()
    {
        var template = ReceiptTemplate.Create("قالب", ReceiptTemplateType.Thermal80);

        template.ConfigureLayout(showLogo: false, showQr: false, showCashier: true, showCustomer: false,
            showTender: false, showFooter: false, showExchangeRate: false, isRtl: false, copies: 2);

        Assert.False(template.ShowLogo);
        Assert.False(template.ShowQr);
        Assert.True(template.ShowCashier);
        Assert.False(template.IsRtl);
        Assert.Equal(2, template.Copies);
        Assert.Equal(2, template.Version);
    }

    [Fact]
    public void ActivateAndDeactivate_DocumentTypes_ReflectedInSupports()
    {
        var template = ReceiptTemplate.Create("قالب", ReceiptTemplateType.Thermal80,
            enabledDocumentTypes: ReceiptDocumentType.SaleReceipt);

        template.ActivateFor(ReceiptDocumentType.CreditNote);
        template.DeactivateFor(ReceiptDocumentType.SaleReceipt);

        Assert.False(template.Supports(ReceiptDocumentType.SaleReceipt));
        Assert.True(template.Supports(ReceiptDocumentType.CreditNote));
    }
}

public sealed class PrintJobTests
{
    private static readonly Guid TemplateId = Guid.NewGuid();
    private static readonly Guid ProfileId = Guid.NewGuid();

    private static PrintJob CompletedJob()
    {
        var job = PrintJob.Create(
            ReceiptDocumentType.SaleReceipt, Guid.NewGuid(), "SALE-001",
            TemplateId, templateVersion: 1, ProfileId, profileLayoutVersion: 1);
        job.MarkProcessing();
        job.MarkPrinted();
        return job;
    }

    [Fact]
    public void Create_ValidJob_IsQueuedWithCopies()
    {
        var job = PrintJob.Create(ReceiptDocumentType.SaleReceipt, Guid.NewGuid(), "SALE-001",
            TemplateId, 1, ProfileId, 1, copies: 2, printerName: "Kitchen-1");

        Assert.Equal(PrintJobStatus.Queued, job.Status);
        Assert.Equal(2, job.Copies);
        Assert.Equal("Kitchen-1", job.PrinterName);
        Assert.False(job.IsReprint);
    }

    [Fact]
    public void Create_NoneDocumentType_Throws()
    {
        Assert.Throws<ArgumentException>(() => PrintJob.Create(ReceiptDocumentType.None, Guid.NewGuid(), "SALE-001",
            TemplateId, 1, ProfileId, 1));
    }

    [Fact]
    public void Create_InvalidCopies_Throws()
    {
        Assert.Throws<ArgumentException>(() => PrintJob.Create(ReceiptDocumentType.SaleReceipt, Guid.NewGuid(), "SALE-001",
            TemplateId, 1, ProfileId, 1, copies: 6));
    }

    [Fact]
    public void PrintFlow_QueuedToProcessingToPrinted_SetsPrintedAt()
    {
        var job = PrintJob.Create(ReceiptDocumentType.SaleReceipt, Guid.NewGuid(), "SALE-001",
            TemplateId, 1, ProfileId, 1);

        job.MarkProcessing();
        job.MarkPrinted();

        Assert.Equal(PrintJobStatus.Printed, job.Status);
        Assert.NotNull(job.PrintedAt);
    }

    [Fact]
    public void MarkPrinted_WithoutProcessing_Throws()
    {
        var job = PrintJob.Create(ReceiptDocumentType.SaleReceipt, Guid.NewGuid(), "SALE-001",
            TemplateId, 1, ProfileId, 1);

        Assert.Throws<InvalidOperationException>(() => job.MarkPrinted());
    }

    [Fact]
    public void MarkProcessing_AfterPrinted_Throws()
    {
        var job = CompletedJob();

        Assert.Throws<InvalidOperationException>(() => job.MarkProcessing());
    }

    [Fact]
    public void MarkFailed_IncrementsAttempts_SetsError()
    {
        var job = PrintJob.Create(ReceiptDocumentType.SaleReceipt, Guid.NewGuid(), "SALE-001",
            TemplateId, 1, ProfileId, 1);

        job.MarkProcessing();
        job.MarkFailed("الطابعة غير متصلة");

        Assert.Equal(PrintJobStatus.Failed, job.Status);
        Assert.Equal(1, job.Attempts);
        Assert.Equal("الطابعة غير متصلة", job.LastError);
    }

    [Fact]
    public void Retry_FailedJob_ReturnsToQueued()
    {
        var job = PrintJob.Create(ReceiptDocumentType.SaleReceipt, Guid.NewGuid(), "SALE-001",
            TemplateId, 1, ProfileId, 1);
        job.MarkProcessing();
        job.MarkFailed("خطأ مؤقت");

        job.Retry();

        Assert.Equal(PrintJobStatus.Queued, job.Status);
        Assert.Equal(1, job.Attempts);
    }

    [Fact]
    public void Retry_ExhaustedAttempts_Throws()
    {
        var job = PrintJob.Create(ReceiptDocumentType.SaleReceipt, Guid.NewGuid(), "SALE-001",
            TemplateId, 1, ProfileId, 1);

        for (var i = 0; i < PrintJob.MaxAttempts; i++)
        {
            job.MarkProcessing();
            job.MarkFailed($"محاولة {i + 1}");
        }

        Assert.Throws<InvalidOperationException>(() => job.Retry());
    }

    [Fact]
    public void Retry_OnPrintedJob_Throws()
    {
        var job = CompletedJob();

        Assert.Throws<InvalidOperationException>(() => job.Retry());
    }

    [Fact]
    public void SetEnabledDocumentTypes_None_Throws()
    {
        var template = ReceiptTemplate.Create("حراري 58", ReceiptTemplateType.Thermal58);

        Assert.Throws<ArgumentException>(
            () => template.SetEnabledDocumentTypes(ReceiptDocumentType.None));
    }

    [Fact]
    public void SetEnabledDocumentTypes_LimitsToKnownBits()
    {
        var template = ReceiptTemplate.Create("حراري 58", ReceiptTemplateType.Thermal58);

        template.SetEnabledDocumentTypes(ReceiptDocumentType.SaleReceipt | ReceiptDocumentType.SalesReturn);

        Assert.True(template.Supports(ReceiptDocumentType.SaleReceipt));
        Assert.True(template.Supports(ReceiptDocumentType.SalesReturn));
        Assert.False(template.Supports(ReceiptDocumentType.CustomerPayment));
    }

    [Fact]
    public void Create_WithBranchSnapshot_StoresBranchVersion()
    {
        var job = PrintJob.Create(
            ReceiptDocumentType.SaleReceipt,
            Guid.NewGuid(),
            "INV-1",
            Guid.NewGuid(),
            3,
            Guid.NewGuid(),
            4,
            branchId: Guid.NewGuid(),
            branchLayoutVersion: 2);

        Assert.Equal(2, job.BranchLayoutVersion);
        Assert.NotNull(job.BranchId);
    }

    [Fact]
    public void Create_BranchSnapshotDefaults_WhenOmitted()
    {
        var job = PrintJob.Create(
            ReceiptDocumentType.SaleReceipt,
            Guid.NewGuid(),
            "INV-1",
            Guid.NewGuid(),
            3,
            null,
            4);

        Assert.Null(job.BranchId);
        Assert.Equal(1, job.BranchLayoutVersion);
    }
}