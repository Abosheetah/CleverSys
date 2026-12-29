using System.Text;
using CleverSys.App.Services.Printing;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using Xunit;

namespace CleverSys.ComponentTests.Services;

/// <summary>
/// إرسال ملصق الباركود: المهمة ما تتعلّمش «مطبوعة» غير لما الإرسال للطابعة ينجح،
/// والفشل لازم يطلع كاستثناء عشان العامل يسجّل LastError وتفضل المهمة قابلة لإعادة المحاولة.
/// </summary>
public class BarcodeLabelPrinterTests
{
    private readonly FakeTransport _transport = new();
    private readonly FakePrinterProvider _printers = new();
    private readonly FakeImageRenderer _imageRenderer = new();
    private readonly LabelZplBuilder _zplBuilder = new();
    private readonly LabelTsplBuilder _tsplBuilder = new();

    [Fact]
    public void Print_SendsPayloadOnce_ToTheInstalledQueue()
    {
        // الاسم المحفوظ مختلف في حالة الحروف — لازم يتطابق مع الطابور المثبت الحقيقي
        var printer = TestData.PrinterConfiguration(name: "zebra zd230");
        var content = new LabelContent("629100000001", Name: "لبن جهينة ١ لتر");

        var outcome = Printer().Print(Job(), TestData.LabelTemplate(), printer, content);

        var send = Assert.Single(_transport.Sends);
        Assert.Equal("Zebra ZD230", send.Printer);
        Assert.Equal("Zebra ZD230", outcome.PrinterName);
        Assert.NotEmpty(send.Payload);
        Assert.Contains("CleverSys label", send.DocumentName);
    }

    [Fact]
    public void Print_WhenSendThrows_ExceptionEscapesSoTheJobIsMarkedFailed()
    {
        _transport.FailWith = new InvalidOperationException("الطابعة غير متصلة");

        var printer = TestData.PrinterConfiguration(name: "Zebra ZD230");
        var content = new LabelContent("629100000001", Name: "Milk 1L");

        var error = Assert.Throws<InvalidOperationException>(
            () => Printer().Print(Job(), TestData.LabelTemplate(), printer, content));

        Assert.Equal("الطابعة غير متصلة", error.Message);
        // محاولة إرسال واحدة، ومفيش أي إشارة نجاح للعامل
        Assert.Single(_transport.Sends);
    }

    [Fact]
    public void Print_WhenPrinterIsNotInstalled_ThrowsAndSendsNothing()
    {
        var printer = TestData.PrinterConfiguration(name: "Ghost Printer");
        var content = new LabelContent("629100000001", Name: "Milk 1L");

        var error = Assert.Throws<InvalidOperationException>(
            () => Printer().Print(Job(), TestData.LabelTemplate(), printer, content));

        Assert.Contains("Ghost Printer", error.Message);
        Assert.Empty(_transport.Sends);
    }

    [Fact]
    public void Print_WithArabicName_SendsBitmapInsteadOfTextFields()
    {
        _imageRenderer.Result = new LabelBitmap(8, 1, new byte[] { 0x80 });

        var printer = TestData.PrinterConfiguration(name: "Zebra ZD230");
        var content = new LabelContent("629100000001", Name: "لبن جهينة ١ لتر", Price: "12.50");

        var outcome = Printer().Print(Job(), TestData.LabelTemplate(), printer, content);

        Assert.True(outcome.UsedGraphic);
        Assert.Equal(1, _imageRenderer.Calls);

        var zpl = Encoding.UTF8.GetString(Assert.Single(_transport.Sends).Payload);
        Assert.Contains("^GFA,1,1,1,80", zpl);
        // الباركود بيفضل أمر ZPL أصلي
        Assert.Contains("^BCN", zpl);
        // ومفيش حقول نصية ZPL (هي اللي كانت بتطلع العربي مقطّع)
        Assert.DoesNotContain("^A0N", zpl);
    }

    [Fact]
    public void Print_WithoutArabic_SendsZplTextFields()
    {
        var printer = TestData.PrinterConfiguration(name: "Zebra ZD230");
        var content = new LabelContent("629100000001", Name: "Milk 1L", Price: "12.50");

        var outcome = Printer().Print(Job(), TestData.LabelTemplate(), printer, content);

        Assert.False(outcome.UsedGraphic);
        Assert.Equal(0, _imageRenderer.Calls);

        var zpl = Encoding.UTF8.GetString(Assert.Single(_transport.Sends).Payload);
        Assert.Contains("^A0N", zpl);
        Assert.Contains("^FDMilk 1L^FS", zpl);
        Assert.Contains("^FD12.50^FS", zpl);
        Assert.DoesNotContain("^GFA", zpl);
    }

    [Fact]
    public void Print_QrCode_UsesErrorCorrectionPrefix()
    {
        var printer = TestData.PrinterConfiguration(name: "Zebra ZD230");
        var content = new LabelContent("1001");
        var template = TestData.LabelTemplate(barcodeType: BarcodeSymbology.QRCode);

        Printer().Print(Job(), template, printer, content);

        var zpl = Encoding.UTF8.GetString(Assert.Single(_transport.Sends).Payload);
        Assert.Contains("^BQN,2,2", zpl);
        Assert.Contains("^FDQA,1001^FS", zpl);
    }

    [Fact]
    public void Print_TsplPrinter_SendsTsplCommandsInsteadOfZpl()
    {
        var printer = TestData.PrinterConfiguration(
            name: "Xprinter XP-235B", connectionType: "TSPL", labelWidth: 56, labelHeight: 40);
        var content = new LabelContent("629100000001", Name: "Milk 1L", Price: "12.50");

        var outcome = Printer().Print(Job(), TestData.LabelTemplate(), printer, content);

        Assert.Equal("TSPL", outcome.Language);
        var tspl = Encoding.ASCII.GetString(Assert.Single(_transport.Sends).Payload);
        Assert.StartsWith("SIZE 56 mm,40 mm", tspl);
        Assert.Contains("CLS", tspl);
        Assert.Contains("BARCODE", tspl);
        // مفيش أي أمر ZPL في المسار الجديد
        Assert.DoesNotContain("^XA", tspl);
        Assert.DoesNotContain("^FD", tspl);
    }

    [Fact]
    public void Print_TsplPrinter_WithArabic_SendsBitmapInsteadOfText()
    {
        _imageRenderer.Result = new LabelBitmap(8, 2, new byte[] { 0x80, 0x00 });

        var printer = TestData.PrinterConfiguration(
            name: "Xprinter XP-235B", connectionType: "TSPL", labelWidth: 56, labelHeight: 40);
        var content = new LabelContent("629100000001", Name: "لبن جهينة ١ لتر", Price: "12.50");

        var outcome = Printer().Print(Job(), TestData.LabelTemplate(), printer, content);

        Assert.True(outcome.UsedGraphic);
        var tspl = Encoding.ASCII.GetString(Assert.Single(_transport.Sends).Payload);
        // عرض الصورة 56 بايت = عرض الملصق المعلن في SIZE (448 نقطة)
        Assert.Contains("BITMAP 0,", tspl);
        Assert.Contains(",56,2,0,", tspl);
        Assert.Contains("BARCODE", tspl);
        Assert.DoesNotContain("TEXT ", tspl);
    }

    [Fact]
    public void Print_ZplPrinter_StillSendsZpl()
    {
        var printer = TestData.PrinterConfiguration(name: "Zebra ZD230", connectionType: "ZPL");
        var content = new LabelContent("629100000001", Name: "Milk 1L");

        var outcome = Printer().Print(Job(), TestData.LabelTemplate(), printer, content);

        Assert.Equal("ZPL", outcome.Language);
        var zpl = Encoding.UTF8.GetString(Assert.Single(_transport.Sends).Payload);
        Assert.Contains("^XA", zpl);
        Assert.DoesNotContain("SIZE ", zpl);
    }

    private BarcodeLabelPrinter Printer() =>
        new(_zplBuilder, _tsplBuilder, _imageRenderer, _transport, _printers, new FakeLabelDisplayOptions());

    private static PrintJobDto Job(int copies = 1) => new(
        Guid.NewGuid(),
        ReceiptDocumentType.None,
        Guid.NewGuid(),
        "629100000001",
        Guid.NewGuid(),
        1,
        null,
        1,
        null,
        1,
        copies,
        null,
        false,
        null,
        PrintJobStatus.Queued,
        0,
        null,
        null,
        DateTime.UtcNow,
        PrintJobType.BarcodeLabel,
        "629100000001",
        Guid.NewGuid(),
        Guid.NewGuid());

    private sealed class FakeTransport : IRawPrinterTransport
    {
        public List<(string? Printer, byte[] Payload, string DocumentName)> Sends { get; } = new();

        public Exception? FailWith { get; set; }

        public string Send(string? preferredPrinterName, byte[] payload, string documentName)
        {
            Sends.Add((preferredPrinterName, payload, documentName));
            if (FailWith is not null)
            {
                throw FailWith;
            }

            return preferredPrinterName ?? "default";
        }
    }

    private sealed class FakePrinterProvider : IInstalledPrinterProvider
    {
        public List<string> Installed { get; } = new() { "Zebra ZD230", "HP LaserJet M404", "Xprinter XP-235B" };

        public IReadOnlyList<string> GetInstalledPrinters() => Installed;

        public string? Resolve(string? configuredName) =>
            Installed.FirstOrDefault(p => string.Equals(p, configuredName?.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private sealed class FakeImageRenderer : ILabelImageRenderer
    {
        public int Calls { get; private set; }

        public LabelDisplayOptions? LastDisplay { get; private set; }

        public LabelBitmap? Result { get; set; }

        public LabelBitmap? Render(
            LabelContent content,
            LabelTemplateDto template,
            PrinterConfigurationDto printer,
            LabelDisplayOptions? display = null)
        {
            Calls++;
            LastDisplay = display;
            return Result;
        }
    }

    /// <summary>خيارات عرض ثابتة — من غير قراءة إعدادات الجهاز (اللي بتلمس GDI/COM).</summary>
    private sealed class FakeLabelDisplayOptions : ILabelDisplayOptionsProvider
    {
        public LabelDisplayOptions Get() => new();
    }
}
