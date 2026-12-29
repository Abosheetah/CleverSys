using System.Globalization;
using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Printing.Dtos;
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
    /// <summary>اسم طابعة الريسيت (اختياري) — فاضي = الطابعة الافتراضية في ويندوز.</summary>
    public const string ReceiptPrinterEnvironmentVariable = "CLEVER_RECEIPT_PRINTER";

    /// <summary>إعداد طابعة الريسيت المحلي (ملف JSON) — مش في قاعدة البيانات.</summary>
    private static readonly IReceiptPrinterSetting ReceiptPrinterSetting = new ReceiptPrinterSetting();

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReceiptPrintWorker> _logger;
    private static readonly byte[] CutCommand = { 0x1D, 0x56, 0x42, 0x00 };

    private readonly IEscPosReceiptEncoder _encoder;
    private readonly IRawPrinterTransport _transport;
    private readonly IBarcodeLabelPrinter _labelPrinter;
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
        IBarcodeLabelPrinter labelPrinter,
        IReceiptDriverPrinter driverPrinter,
        IReceiptImageRenderer imageRenderer)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _encoder = encoder;
        _transport = transport;
        _labelPrinter = labelPrinter;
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

        var pending = await sender.Send(new GetPendingPrintJobsQuery(), ct);
        if (!pending.IsSuccess)
        {
            return;
        }

        var queue = pending.Value.QueuedOrProcessing;
        for (var i = 0; i < Math.Min(queue.Count, 3); i++)
        {
            await ProcessJobAsync(sender, renderer, queue[i], ct);
        }
    }

    private async Task ProcessJobAsync(ISender sender, IReceiptRenderer renderer, PrintJobDto job, CancellationToken ct)
    {
        try
        {
            await sender.Send(new StartPrintJobCommand(job.Id), ct);

            var directory = Path.Combine(FileSystem.AppDataDirectory, "Prints");
            Directory.CreateDirectory(directory);

            if (job.PrintJobType == PrintJobType.BarcodeLabel)
            {
                await ProcessBarcodeLabelJobAsync(sender, job, directory, ct);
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
                        await SavePayloadAsync(directory, job, rasterPayload, ct);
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
            await SavePayloadAsync(directory, job, payload, ct);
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

    /// <summary>
    /// نسخة من البايتات اللي اتبعتت للطابعة — نفس فكرة ملفات الملصقات (.zpl/.tspl).
    /// من غيرها أي مشكلة ريسيت بتتشخص بالتخمين، لأن الـlogs مش بتتحفظ في ملف.
    /// </summary>
    private static Task SavePayloadAsync(string directory, PrintJobDto job, byte[] payload, CancellationToken ct) =>
        File.WriteAllBytesAsync(
            Path.Combine(directory, $"{Sanitize(job.DocumentNumber)}_{job.Id:N}.escpos"),
            payload,
            ct);

    private async Task ProcessBarcodeLabelJobAsync(ISender sender, PrintJobDto job, string directory, CancellationToken ct)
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

        // اختيار المستخدم من شاشة «إعدادات الطابعة» (تاب الملصقات) بيسجل معرّف PrinterConfiguration
        // مش اسم طابعة، عشان المقاس والدقة والهوامش تفضل مع الطابعة.
        var localSelection = ReceiptPrinterSetting.GetPrinterName(PrintKinds.Barcode);
        Guid? localPrinterId = Guid.TryParse(localSelection, out var parsedPrinterId) ? parsedPrinterId : null;

        var printerId = job.PrinterConfigurationId ?? localPrinterId ?? template.PrinterConfigurationId;
        if (printerId is null)
        {
            throw new InvalidOperationException("لا توجد طابعة مربوطة بقالب الملصق.");
        }

        var printerResult = await sender.Send(new GetPrinterConfigurationQuery(printerId.Value), ct);
        if (!printerResult.IsSuccess)
        {
            throw new InvalidOperationException("لا يمكن استكمال إعدادات الطابعة للملصقات.");
        }

        var content = await BuildLabelContentAsync(sender, job, template, ct);

        // الإرسال الفعلي للطابعة المثبتة — أي استثناء بيطلع للـcatch اللي تحت
        // فيتسجّل LastError وتفضل المهمة قابلة لإعادة المحاولة من قائمة الطباعة.
        var outcome = _labelPrinter.Print(job, template, printerResult.Value!, content);

        // نسخة تشخيصية من نفس الأوامر اللي اتبعتت — بتفيد لو الطابعة طبعت غلط.
        try
        {
            var extension = string.Equals(outcome.Language, "TSPL", StringComparison.OrdinalIgnoreCase) ? ".tspl" : ".zpl";
            var path = Path.Combine(directory, $"{Sanitize(job.DocumentNumber)}_{job.Id:N}{extension}");
            await File.WriteAllBytesAsync(path, outcome.Payload, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "تعذّر حفظ نسخة من أوامر الملصق للمهمة {JobId}.", job.Id);
        }

        await sender.Send(new CompletePrintJobCommand(job.Id), ct);
        _logger.LogInformation(
            "طُبعت مهمة الملصقات {JobId} على الطابعة {Printer} ({Language}، {Mode})",
            job.Id,
            outcome.PrinterName,
            outcome.Language,
            outcome.UsedGraphic ? "نص كصورة + باركود أصلي" : "نص أصلي");
    }

    /// <summary>
    /// حقول الملصق من الصنف المرتبط بالمهمة: الاسم والسعر وتاريخ الانتهاء والمخزن.
    /// لو المهمة مش لصنف (كيان تاني) بنطبع الباركود لوحده بدل ما نفشل المهمة.
    /// </summary>
    private static async Task<LabelContent> BuildLabelContentAsync(
        ISender sender,
        PrintJobDto job,
        LabelTemplateDto template,
        CancellationToken ct)
    {
        var barcode = string.IsNullOrWhiteSpace(job.BarcodeValue) ? job.DocumentNumber : job.BarcodeValue!;

        var itemResult = await sender.Send(new GetItemQuery(job.DocumentId), ct);
        if (!itemResult.IsSuccess || itemResult.Value is null)
        {
            // قالب مفيهوش أي حقل نصي = ملصق باركود بس، وده اختيار المستخدم في القالب.
            if (!HasTextFields(template.FieldOrder))
            {
                return new LabelContent(barcode);
            }

            // القالب فيه حقول نصية وبيانات الصنف مجتش: ملصق بباركود بس ومن غير اسم وسعر
            // أسوأ من مهمة فاشلة برسالة واضحة، فبنفشل ونقول السبب بدل ما نطبع ناقص بسكوت.
            throw new InvalidOperationException(
                "تعذّر تجهيز بيانات الصنف للملصق: بيانات الصنف مجتش (الصنف مش موجود أو مش مقروء). "
                + "المهمة اتلغت بدل ما تتطبع من غير اسم وسعر — راجع الصنف في شاشة الأصناف وحاول تاني.");
        }

        var item = itemResult.Value;
        var price = item.FinalSellingPrice ?? item.DefaultSellingPrice;

        // تاريخ الانتهاء المطبوع يتبع الدفعة اللي المستخدم اختارها (أو أقرب صلاحية افتراضيًا).
        // لو بيانات الدفعات مش متاحة، بنرجع لتاريخ صلاحية الصنف بدل ما نفشل الملصق.
        var lotExpiry = await ResolveLotExpiryAsync(sender, job, ct);
        var stock = item.Stocks.FirstOrDefault(s => s.Quantity > 0) ?? item.Stocks.FirstOrDefault();

        return new LabelContent(
            barcode,
            Name: item.Name,
            Price: price > 0 ? price.ToString("N2", CultureInfo.CurrentCulture) : null,
            Expiry: (lotExpiry ?? item.ExpiryDate)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Warehouse: stock?.WarehouseName,
            // مفيش حقل «موقع» في بيانات الصنف أو المخزن لحد دلوقتي — بنسيبه فاضي بدل ما نطبع قيمة غلط.
            Location: null);
    }

    /// <summary>صلاحية الدفعة المختارة (أو أقرب صلاحية) من طبقات التكلفة.</summary>
    private static async Task<DateOnly?> ResolveLotExpiryAsync(ISender sender, PrintJobDto job, CancellationToken ct)
    {
        try
        {
            var content = await sender.Send(
                new GetLabelContentQuery(job.DocumentId, "Item", job.PreferredLotNumber),
                ct);

            return content.IsSuccess ? content.Value?.ExpiryDate : null;
        }
        catch (Exception)
        {
            // الدفعات مش أساس لطباعة الملصق — بنكمل بتاريخ صلاحية الصنف.
            return null;
        }
    }

    /// <summary>هل القالب فيه أي حقل نصي (غير الباركود) في ترتيب حقوله؟</summary>
    private static bool HasTextFields(string fieldOrder) =>
        fieldOrder
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(field => !string.Equals(field, "barcode", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// اسم الطابعة: المثبت على المهمة، وإلا أول طابعة مفعّلة في إعدادات الطباعة، وإلا null (الافتراضية في ويندوز).
    /// </summary>
    private static Task<string?> ResolvePrinterNameAsync(ISender sender, PrintJobDto job, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(job.PrinterName))
        {
            return Task.FromResult<string?>(job.PrinterName);
        }

        // إعداد طابعات الملصقات مالوش علاقة بالريسيت. الترتيب: إعداد محلي في ملف ← افتراضية ويندوز.
        // (CLEVER_RECEIPT_PRINTER لسه شغال كتجاوز للدعم الفني.)
        var local = ReceiptPrinterSetting.GetPrinterName();
        var fromEnvironment = Environment.GetEnvironmentVariable(ReceiptPrinterEnvironmentVariable)?.Trim();
        return Task.FromResult(ReceiptPrinterResolver.Resolve(null, () => local ?? fromEnvironment));
    }

    private static string Sanitize(string value) =>
        value.Length == 0 ? "receipt" : new string(value.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
}

