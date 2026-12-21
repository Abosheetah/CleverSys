using CleverSys.Application.Features.Printing;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class BarcodePrintIntegrationTests(TestFixture fixture)
{
    [Fact]
    public async Task Preview_UsesProvidedBarcodeValue()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = await context.LabelTemplates.FirstAsync(t => t.IsActive);
        var entityId = Guid.NewGuid();

        var result = await sender.Send(new GetBarcodePrintPreviewQuery(
            entityId,
            "Item",
            template.Id,
            BarcodeValue: "62910"));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal("62910", result.Value!.BarcodeValue);
        Assert.StartsWith("data:image/svg+xml", result.Value.BarcodeImageDataUri);
        Assert.Contains("<rect", Uri.UnescapeDataString(result.Value.BarcodeImageDataUri));
    }

    [Fact]
    public async Task Enqueue_CreatesBarcodePrintJobWithProvidedValue()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = await context.LabelTemplates.FirstAsync(t => t.IsActive);
        var entityId = Guid.NewGuid();

        var result = await sender.Send(new EnqueueBarcodePrintCommand(
            entityId,
            "Item",
            "62910",
            template.Id));

        Assert.True(result.IsSuccess, result.Error);
        var job = await context.PrintJobs.SingleAsync(j => j.Id == result.Value!.Id);
        Assert.Equal(PrintJobType.BarcodeLabel, job.PrintJobType);
        Assert.Equal("62910", job.BarcodeValue);
        Assert.Equal(template.Id, job.LabelTemplateId);

        context.PrintJobs.Remove(job);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// مسار الفشل: إرسال الملصق بيرمي استثناء ⇒ المهمة فاشلة بـLastError ظاهر في قائمة الطباعة
    /// وتفضل قابلة لإعادة المحاولة (بدون تصفير عدد المحاولات).
    /// </summary>
    [Fact]
    public async Task FailedLabelJob_RecordsLastError_AndStaysRetryable()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = await context.LabelTemplates.FirstAsync(t => t.IsActive);

        var created = await sender.Send(new EnqueueBarcodePrintCommand(
            Guid.NewGuid(),
            "Item",
            "62910",
            template.Id));
        Assert.True(created.IsSuccess, created.Error);

        var started = await sender.Send(new StartPrintJobCommand(created.Value!.Id));
        Assert.True(started.IsSuccess, started.Error);

        var failed = await sender.Send(new FailPrintJobCommand(
            created.Value.Id,
            "الطابعة «Zebra ZD230» غير مثبتة على الجهاز — اختر طابعة من القائمة في إعدادات ملصقات الباركود."));
        Assert.True(failed.IsSuccess, failed.Error);
        Assert.Equal(PrintJobStatus.Failed, failed.Value!.Status);
        Assert.False(string.IsNullOrWhiteSpace(failed.Value.LastError));

        var retried = await sender.Send(new RetryPrintJobCommand(created.Value.Id));
        Assert.True(retried.IsSuccess, retried.Error);
        Assert.Equal(PrintJobStatus.Queued, retried.Value!.Status);
        Assert.Equal(1, retried.Value.Attempts);

        var job = await context.PrintJobs.SingleAsync(j => j.Id == created.Value.Id);
        context.PrintJobs.Remove(job);
        await context.SaveChangesAsync();
    }
}

