using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Printing;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// منطق الأعمال لطابور الطباعة — آلة حالات: Queued → Processing → Printed / Failed(→Retry).
///
/// كانت كل معالجات الطباعة (22 معالجاً) عند 0% تغطية، وهي أكثر وحدة بلا تغطية في
/// المشروع. الاختبارات هنا تمرّ عبر الطبقة الكاملة (MediatR + EF + SQL) وتثبّت أيضاً
/// أن الانتقالات غير الشرعية تبقى مرفوضة على مستوى المعالج لا الكيان فقط.
///
/// دلالة العدّاد: <c>Attempts</c> يزيد في MarkFailed فقط — مهمة أكملت من Queued
/// مباشرة تبقى Attempts = 0 (طُبعت من أول محاولة ناجحة بلا فشل مسجَّل).
/// </summary>
[Collection("db")]
public sealed class PrintJobCommandTests(TestFixture fixture)
{
    /// <summary>
    /// يُنشئ مهمة طباعة مباشرة في قاعدة البيانات بحالة معروفة، عبر الانتقالات الشرعية فقط.
    /// </summary>
    private static async Task<PrintJob> SeedJobAsync(
        IServiceScope scope,
        PrintJobStatus status,
        int failures = 0)
    {
        var jobs = scope.ServiceProvider.GetRequiredService<IRepository<PrintJob>>();
        var templates = scope.ServiceProvider.GetRequiredService<IRepository<ReceiptTemplate>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var template = await templates.Query().AsNoTracking().FirstAsync();

        var job = PrintJob.Create(
            ReceiptDocumentType.SaleReceipt,
            Guid.NewGuid(),
            $"DOC-{Guid.NewGuid():N}"[..20],
            template.Id,
            template.Version,
            profileId: null,
            profileLayoutVersion: 1,
            branchId: null,
            branchLayoutVersion: 1,
            copies: 1,
            printerName: null,
            isReprint: false,
            reprintOfJobId: null);

        // الوصول إلى الحالة المطلوبة عبر الانتقالات الشرعية فقط
        if (status is PrintJobStatus.Processing or PrintJobStatus.Printed)
        {
            job.MarkProcessing();
        }
        if (status == PrintJobStatus.Printed)
        {
            job.MarkPrinted();
        }
        if (status == PrintJobStatus.Failed)
        {
            job.MarkProcessing();
            job.MarkFailed("خطأ اختباري مبدئي");
        }

        for (var i = 0; i < failures; i++)
        {
            if (job.Status == PrintJobStatus.Queued)
            {
                job.MarkProcessing();
            }
            job.MarkFailed($"خطأ تكرار {i + 1}");
        }

        jobs.Add(job);
        await unitOfWork.SaveChangesAsync();
        return job;
    }

    // ── المسار السعيد ──

    [Fact]
    public async Task StartThenComplete_MovesJobFromQueuedToPrinted()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var jobs = scope.ServiceProvider.GetRequiredService<IRepository<PrintJob>>();

        var job = await SeedJobAsync(scope, PrintJobStatus.Queued);

        var started = await sender.Send(new StartPrintJobCommand(job.Id));
        Assert.True(started.IsSuccess, started.Error);
        Assert.Equal(PrintJobStatus.Processing, started.Value!.Status);

        var completed = await sender.Send(new CompletePrintJobCommand(job.Id));
        Assert.True(completed.IsSuccess, completed.Error);
        Assert.Equal(PrintJobStatus.Printed, completed.Value!.Status);

        var stored = await jobs.Query().AsNoTracking().FirstAsync(j => j.Id == job.Id);
        Assert.Equal(PrintJobStatus.Printed, stored.Status);
        Assert.NotNull(stored.PrintedAt);
        Assert.Equal(0, stored.Attempts);
    }

    [Fact]
    public async Task CompleteQueuedJob_DirectlyMarksItPrinted()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var job = await SeedJobAsync(scope, PrintJobStatus.Queued);

        var completed = await sender.Send(new CompletePrintJobCommand(job.Id));

        Assert.True(completed.IsSuccess, completed.Error);
        Assert.Equal(PrintJobStatus.Printed, completed.Value!.Status);
        // لا MarkFailed حدث — العدّاد بلا فشل مسجَّل
        Assert.Equal(0, completed.Value.Attempts);
    }

    [Fact]
    public async Task FailJob_RecordsNormalizedErrorAndCountsAttempt()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var jobs = scope.ServiceProvider.GetRequiredService<IRepository<PrintJob>>();

        var job = await SeedJobAsync(scope, PrintJobStatus.Queued);

        var failed = await sender.Send(new FailPrintJobCommand(job.Id, "  الطابعة غير متصلة  "));

        Assert.True(failed.IsSuccess, failed.Error);
        Assert.Equal(PrintJobStatus.Failed, failed.Value!.Status);
        Assert.Equal(1, failed.Value.Attempts);

        var stored = await jobs.Query().AsNoTracking().FirstAsync(j => j.Id == job.Id);
        Assert.Equal("الطابعة غير متصلة", stored.LastError);
    }

    [Fact]
    public async Task RetryFailedJob_ReturnsItToQueued_WithoutResettingAttempts()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var job = await SeedJobAsync(scope, PrintJobStatus.Failed);

        var retried = await sender.Send(new RetryPrintJobCommand(job.Id));

        Assert.True(retried.IsSuccess, retried.Error);
        Assert.Equal(PrintJobStatus.Queued, retried.Value!.Status);
        Assert.Equal(1, retried.Value.Attempts);
    }

    // ── الانتقالات المرفوضة (حراسة القواعد عبر المعالج) ──

    [Fact]
    public async Task StartPrintedJob_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var job = await SeedJobAsync(scope, PrintJobStatus.Printed);

        var result = await sender.Send(new StartPrintJobCommand(job.Id));

        Assert.False(result.IsSuccess);
        Assert.Equal("لا يمكن إعادة معالجة مهمة طُبعت بالفعل.", result.Error);
    }

    [Fact]
    public async Task FailPrintedJob_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var job = await SeedJobAsync(scope, PrintJobStatus.Printed);

        var result = await sender.Send(new FailPrintJobCommand(job.Id, "محاولة إفشال"));

        Assert.False(result.IsSuccess);
        Assert.Equal("لا يمكن إفشال مهمة طُبعت بالفعل.", result.Error);
    }

    [Fact]
    public async Task FailedJob_StaysFailedUntilLegalTransition()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var jobs = scope.ServiceProvider.GetRequiredService<IRepository<PrintJob>>();

        var job = await SeedJobAsync(scope, PrintJobStatus.Queued);
        await sender.Send(new FailPrintJobCommand(job.Id, "فشل"));

        var stored = await jobs.Query().AsNoTracking().FirstAsync(j => j.Id == job.Id);
        Assert.Equal(PrintJobStatus.Failed, stored.Status);
        Assert.NotEqual(PrintJobStatus.Printed, stored.Status);
    }

    [Fact]
    public async Task RetryQueuedOrPrintedJob_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var queued = await SeedJobAsync(scope, PrintJobStatus.Queued);
        var first = await sender.Send(new RetryPrintJobCommand(queued.Id));
        Assert.False(first.IsSuccess);
        Assert.Equal("يمكن إعادة المحاولة للمهام الفاشلة فقط.", first.Error);

        var printed = await SeedJobAsync(scope, PrintJobStatus.Printed);
        var second = await sender.Send(new RetryPrintJobCommand(printed.Id));
        Assert.False(second.IsSuccess);
        Assert.Equal("يمكن إعادة المحاولة للمهام الفاشلة فقط.", second.Error);
    }

    [Fact]
    public async Task RetryJobThatExhaustedAttempts_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // استنفاد المحاولات: ثلاث دورات فشل كاملة (MarkFailed × MaxAttempts = 3)
        var job = await SeedJobAsync(scope, PrintJobStatus.Queued);
        for (var i = 0; i < PrintJob.MaxAttempts; i++)
        {
            await sender.Send(new FailPrintJobCommand(job.Id, $"فشل {i + 1}"));
            if (i < PrintJob.MaxAttempts - 1)
            {
                var r = await sender.Send(new RetryPrintJobCommand(job.Id));
                Assert.True(r.IsSuccess, r.Error);
            }
        }

        var result = await sender.Send(new RetryPrintJobCommand(job.Id));

        Assert.False(result.IsSuccess);
        Assert.Equal($"المهمة استنفدت محاولاتها ({PrintJob.MaxAttempts}).", result.Error);
    }

    // ── المهام غير الموجودة ──

    [Fact]
    public async Task OperationsOnMissingJob_FailWithClearMessage()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var missing = Guid.NewGuid();

        var start = await sender.Send(new StartPrintJobCommand(missing));
        Assert.False(start.IsSuccess);
        Assert.Equal("مهمة الطباعة غير موجودة.", start.Error);

        var complete = await sender.Send(new CompletePrintJobCommand(missing));
        Assert.False(complete.IsSuccess);
        Assert.Equal("مهمة الطباعة غير موجودة.", complete.Error);

        var fail = await sender.Send(new FailPrintJobCommand(missing, "خطأ"));
        Assert.False(fail.IsSuccess);
        Assert.Equal("مهمة الطباعة غير موجودة.", fail.Error);

        var retry = await sender.Send(new RetryPrintJobCommand(missing));
        Assert.False(retry.IsSuccess);
        Assert.Equal("مهمة الطباعة غير موجودة.", retry.Error);
    }

    // ── إعادة الطباعة (النسخ الأصلية) ──

    [Fact]
    public async Task Reprint_FromPrintedOriginal_LinksToOriginal()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var extra = scope.ServiceProvider.GetRequiredService<IRepository<PrintJob>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var templates = scope.ServiceProvider.GetRequiredService<IRepository<ReceiptTemplate>>();

        var template = await templates.Query().AsNoTracking().FirstAsync();
        var documentId = Guid.NewGuid();
        var original = PrintJob.Create(
            ReceiptDocumentType.SaleReceipt,
            documentId,
            "S-REPRINT-1",
            template.Id,
            template.Version,
            profileId: null,
            profileLayoutVersion: 1,
            branchId: null,
            branchLayoutVersion: 1,
            copies: 2,
            printerName: "Printer-A",
            isReprint: false,
            reprintOfJobId: null);
        original.MarkProcessing();
        original.MarkPrinted();
        extra.Add(original);
        await unitOfWork.SaveChangesAsync();

        var result = await sender.Send(new ReprintPrintJobCommand(
            ReceiptDocumentType.SaleReceipt,
            documentId,
            original.Id,
            PrinterName: null));

        Assert.True(result.IsSuccess, result.Error);
        Assert.True(result.Value!.IsReprint);
        Assert.Equal(original.Id, result.Value.ReprintOfJobId);
        Assert.Equal(original.Copies, result.Value.Copies);
        Assert.Equal("Printer-A", result.Value.PrinterName);
        Assert.Equal(PrintJobStatus.Queued, result.Value.Status);
    }

    [Fact]
    public async Task Reprint_WithMismatchedDocument_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var job = await SeedJobAsync(scope, PrintJobStatus.Printed);

        var result = await sender.Send(new ReprintPrintJobCommand(
            ReceiptDocumentType.SaleReceipt,
            Guid.NewGuid(),          // مستند مختلف عن الأصلي
            job.Id,
            PrinterName: null));

        Assert.False(result.IsSuccess);
        Assert.Equal("الطباعة الأصلية غير موجودة.", result.Error);
    }

    [Fact]
    public async Task Reprint_ForMissingOriginal_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new ReprintPrintJobCommand(
            ReceiptDocumentType.SaleReceipt,
            Guid.NewGuid(),
            Guid.NewGuid(),
            PrinterName: null));

        Assert.False(result.IsSuccess);
        Assert.Equal("الطباعة الأصلية غير موجودة.", result.Error);
    }
}
