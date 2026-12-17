using CleverSys.Application.Features.CompanyProfile;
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
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReceiptPrintWorker> _logger;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;
    private volatile bool _started;

    public ReceiptPrintWorker(IServiceScopeFactory scopeFactory, ILogger<ReceiptPrintWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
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
            var extension = isPdf ? "pdf" : "txt";
            var path = Path.Combine(directory, $"{Sanitize(job.DocumentNumber)}_{job.Id:N}.{extension}");

            var bytes = isPdf
                ? renderer.BuildA4Pdf(job, template, profile, branch, lines)
                : renderer.BuildThermalText(job, template, profile, branch, lines);
            await File.WriteAllBytesAsync(path, bytes, ct);

            await sender.Send(new CompletePrintJobCommand(job.Id), ct);
            _logger.LogInformation("طُبعت المهمة {JobId} → {Path}", job.Id, path);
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

        // محتوى الملصق: الاسم والسعر من الصنف، والدفعة والصلاحية من المخزون
        // (أقرب صلاحية افتراضياً، أو الدفعة التي اختارها المستخدم).
        var contentResult = await sender.Send(
            new GetLabelContentQuery(job.DocumentId, "Item", job.PreferredLotNumber),
            ct);

        var content = contentResult.IsSuccess && contentResult.Value is { } labelContent
            ? new LabelContent(labelContent.Name, labelContent.Price, labelContent.ExpiryDate, labelContent.LotNumber)
            : null;

        var bytes = zplBuilder.BuildZpl(
            template,
            printerResult.Value!,
            job.BarcodeValue ?? job.DocumentNumber,
            job.Copies,
            content);
        var path = Path.Combine(directory, $"{Sanitize(job.DocumentNumber)}_{job.Id:N}.zpl");
        await File.WriteAllBytesAsync(path, bytes, ct);

        await sender.Send(new CompletePrintJobCommand(job.Id), ct);
        _logger.LogInformation("طُبعت مهمة الملصقات {JobId} → {Path}", job.Id, path);
    }

    private static string Sanitize(string value) =>
        value.Length == 0 ? "receipt" : new string(value.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
}
