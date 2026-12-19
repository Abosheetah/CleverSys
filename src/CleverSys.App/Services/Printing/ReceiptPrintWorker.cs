using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.ReceiptTemplates;
using CleverSys.Application.Features.Sales;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// عامل الطباعة — يستهلك مهمات الطباعة المجدولة ويُنتج ملفات الإيصالات (حراري/A4)
/// أسفل مجلد Prints في بيانات التطبيق، ثم يُحرّك المهمة إلى مطبوعة/فاشلة.
/// يستعمل نطاقاً جديداً لكل دورة حتى لا يبقى أي DbContext عالقاً.
/// </summary>
public interface IReceiptPrintWorker
{
    void Start();
}

public sealed class ReceiptPrintWorker : IReceiptPrintWorker
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReceiptPrintWorker> _logger;
    private static readonly byte[] CutCommand = { 0x1D, 0x56, 0x42, 0x00 };

    private readonly IEscPosReceiptEncoder _encoder;
    private readonly IRawPrinterTransport _transport;
    private readonly IReceiptDriverPrinter _driverPrinter;
    private readonly IReceiptImageRenderer _imageRenderer;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;
    private volatile bool _started;

    public ReceiptPrintWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<ReceiptPrintWorker> logger,
        IEscPosReceiptEncoder encoder,
        IRawPrinterTransport transport,
        IReceiptDriverPrinter driverPrinter,
        IReceiptImageRenderer imageRenderer)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _encoder = encoder;
        _transport = transport;
        _driverPrinter = driverPrinter;
        _imageRenderer = imageRenderer;
    }

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _loop = Task.Run(() => RunAsync(_cts.Token));
    }

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await ProcessCycleAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "دورة معالجة الطباعة فشلت — سيُعاد الاقتراع بعد قليل.");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), ct);
        }
    }

    private async Task ProcessCycleAsync(CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var renderer = scope.ServiceProvider.GetRequiredService<IReceiptRenderer>();
        var zplBuilder = scope.ServiceProvider.GetRequiredService<ILabelZplBuilder>();

        var pending = await sender.Send(new GetPendingPrintJobsQuery(), ct);
        if (!pending.IsSuccess)
        {
            return;
        }

        var queue = pending.Value.QueuedOrProcessing;
        for (var i = 0; i < Math.Min(queue.Count, 3); i++)
        {
            await ProcessJobAsync(sender, renderer, zplBuilder, queue[i], ct);
        }
    }

    private async Task ProcessJobAsync(ISender sender, IReceiptRenderer renderer, ILabelZplBuilder zplBuilder, PrintJobDto job, CancellationToken ct)
    {
        try
        {
            await sender.Send(new StartPrintJobCommand(job.Id), ct);

            var directory = Path.Combine(FileSystem.AppDataDirectory, "Prints");
            Directory.CreateDirectory(directory);

            if (job.PrintJobType == PrintJobType.BarcodeLabel)
            {
                await ProcessBarcodeLabelJobAsync(sender, zplBuilder, job, directory, ct);
                return;
            }

            var templateResult = await sender.Send(new GetReceiptTemplateQuery(job.TemplateId), ct);
            var profileResult = await sender.Send(new GetCompanyProfileQuery(), ct);

            if (!templateResult.IsSuccess || !profileResult.IsSuccess)
            {
                throw new InvalidOperationException("لا يمكن استكمال بيانات القالب/الشركة للطباعة.");
            }

            var template = templateResult.Value!;
            var profile = profileResult.Value!.Profile;
            var branch = profileResult.Value!.Branches.FirstOrDefault(b => b.Id == job.BranchId);
            var lines = await ReceiptDocumentLines.ResolveAsync(sender, job, ct);
            var isPdf = template.TemplateType is ReceiptTemplateType.A4TaxInvoice or ReceiptTemplateType.A4Simplified;

            if (isPdf)
            {
                // A4 لسه بيتولّد PDF في مجلد Prints — إرسال الـ PDF للطابعة خارج نطاق التعديل الحالي.
                var pdfPath = Path.Combine(directory, $"{Sanitize(job.DocumentNumber)}_{job.Id:N}.pdf");
                await File.WriteAllBytesAsync(pdfPath, renderer.BuildA4Pdf(job, template, profile, branch, lines), ct);
                await sender.Send(new CompletePrintJobCommand(job.Id), ct);
                _logger.LogInformation("أُنشئ ملف A4 للمهمة {JobId} → {Path}", job.Id, pdfPath);
                return;
            }

            // حراري: بنحوّل النص لبايتات ESC/POS بترميز عربي وبنبعتها خام للطابعة.
            // المهمة ما بتتعلّمش «مطبوعة» إلا بعد ما الإرسال ينجح — أي استثناء بيروح لـ FailPrintJobCommand تحت.
            // الافتراضي: الريسيت بيترسم صورة بنص عربي متصل ويتبعت كصورة نقطية (GS v 0)،
            // لأن طابعات ESC/POS غالباً مش بتشكّل العربي في الوضع الخام.
            // الدرايفر والإرسال الخام مسارات احتياطية لو الرسم فشل.
            var printerName = await ResolvePrinterNameAsync(sender, job, ct);
            var mode = ReceiptPrintingOptions.Resolve();

            if (mode == ReceiptPrintMode.Image)
            {
                try
                {
                    var png = _imageRenderer.BuildPng(job, template, profile, branch, lines);
                    var image = PngImage.Decode(png);
                    if (image.Luminance.Any(value => value < 128))
                    {
                        var rasterPayload = EscPosRasterEncoder.WrapForPrinter(EscPosRasterEncoder.EncodeRaster(image));
                        var imageTarget = _transport.Send(printerName, rasterPayload, $"CleverSys {job.DocumentNumber}");
                        await sender.Send(new CompletePrintJobCommand(job.Id), ct);
                        _logger.LogInformation(
                            "طُبعت المهمة {JobId} كصورة على الطابعة {Printer}", job.Id, imageTarget);
                        return;
                    }

                    _logger.LogWarning("صورة الريسيت للمهمة {JobId} طلعت فاضية — سيتم الإرسال الخام.", job.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "تعذّر تجهيز الريسيت كصورة للمهمة {JobId} — سيتم الإرسال الخام.", job.Id);
                }
            }

            if (mode == ReceiptPrintMode.Driver)
            {
                var layout = ReceiptDriverLayout.Build(job, template, profile, branch, lines);
                if (_driverPrinter.TryPrint(printerName, layout, out var driverError))
                {
                    _transport.Send(printerName, CutCommand, $"CleverSys {job.DocumentNumber} cut");
                    await sender.Send(new CompletePrintJobCommand(job.Id), ct);
                    _logger.LogInformation(
                        "طُبعت المهمة {JobId} عبر درايفر ويندوز على الطابعة {Printer}", job.Id, printerName);
                    return;
                }

                _logger.LogWarning(
                    "تعذّرت الطباعة عبر الدرايفر للمهمة {JobId} ({Error}) — سيتم الإرسال الخام.", job.Id, driverError);
            }

            var thermalText = System.Text.Encoding.UTF8.GetString(
                renderer.BuildThermalText(job, template, profile, branch, lines));
            var payload = _encoder.Encode(thermalText);
            var printedOn = _transport.Send(printerName, payload, $"CleverSys {job.DocumentNumber}");

            await sender.Send(new CompletePrintJobCommand(job.Id), ct);
            _logger.LogInformation("طُبعت المهمة {JobId} على الطابعة {Printer}", job.Id, printedOn);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "مهمة الطباعة {JobId} فشلت.", job.Id);
            await sender.Send(new FailPrintJobCommand(job.Id, ex.Message), ct);
        }
    }

    private async Task ProcessBarcodeLabelJobAsync(ISender sender, ILabelZplBuilder zplBuilder, PrintJobDto job, string directory, CancellationToken ct)
    {
        if (job.LabelTemplateId is null)
        {
            throw new InvalidOperationException("لا يوجد قالب ملصق مربوط بالمهمة.");
        }

        var templateResult = await sender.Send(new GetLabelTemplateQuery(job.LabelTemplateId.Value), ct);
        if (!templateResult.IsSuccess)
        {
            throw new InvalidOperationException("قالب الملصق المرتبط غير موجود.");
        }

        var template = templateResult.Value!;
        var printerId = job.PrinterConfigurationId ?? template.PrinterConfigurationId;
        if (printerId is null)
        {
            throw new InvalidOperationException("لا توجد طابعة مربوطة بقالب الملصق.");
        }

        var printerResult = await sender.Send(new GetPrinterConfigurationQuery(printerId.Value), ct);
        if (!printerResult.IsSuccess)
        {
            throw new InvalidOperationException("لا يمكن استكمال إعدادات الطابعة للملصقات.");
        }

        var bytes = zplBuilder.BuildZpl(template, printerResult.Value!, job.BarcodeValue ?? job.DocumentNumber, job.Copies);
        var path = Path.Combine(directory, $"{Sanitize(job.DocumentNumber)}_{job.Id:N}.zpl");
        await File.WriteAllBytesAsync(path, bytes, ct);

        await sender.Send(new CompletePrintJobCommand(job.Id), ct);
        _logger.LogInformation("طُبعت مهمة الملصقات {JobId} → {Path}", job.Id, path);
    }

    /// <summary>
    /// اسم الطابعة: المثبت على المهمة، وإلا أول طابعة مفعّلة في إعدادات الطباعة، وإلا null (الافتراضية في ويندوز).
    /// </summary>
    private static async Task<string?> ResolvePrinterNameAsync(ISender sender, PrintJobDto job, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(job.PrinterName))
        {
            return job.PrinterName;
        }

        var printers = await sender.Send(new GetPrinterConfigurationsQuery(), ct);
        if (printers.IsSuccess && printers.Value is { Count: > 0 } configured)
        {
            return configured[0].Name;
        }

        return null;
    }

    private static string Sanitize(string value) =>
        value.Length == 0 ? "receipt" : new string(value.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
}
