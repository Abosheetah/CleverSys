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
}
