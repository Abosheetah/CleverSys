using Bunit;
using CleverSys.Application.Features.Printing;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class PrintQueueTests
{
    private static IRenderedComponent<CleverSys.App.Components.Pages.PrintQueue> Render(
        BunitContext ctx,
        Action<Mock<ISender>>? sender = null) =>
        ctx.Render<CleverSys.App.Components.Pages.PrintQueue>();

    [Fact]
    public async Task Queue_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<PendingPrintJobsDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Setup(m => m.Send(It.IsAny<GetPendingPrintJobsQuery>(), It.IsAny<CancellationToken>()))
                 .Returns(gate.Task);
                s.Returns<GetRecentPrintedJobsQuery, IReadOnlyList<PrintJobDto>>(new List<PrintJobDto>());
            });
        using var cut = Render(ctx);

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<PendingPrintJobsDto>.Success(TestData.PendingPrintJobs()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Equal(3, cut.FindAll(".form-row-card").Count);
    }

    [Fact]
    public void Queue_RendersQueuedFailedAndRecentTables()
    {
        var queued = TestData.PrintJob(number: "SALE-100", status: PrintJobStatus.Queued, printerName: "EPSON-TM88");
        var processing = TestData.PrintJob(number: "SALE-101", documentId: Guid.NewGuid(), status: PrintJobStatus.Processing, branchId: Guid.NewGuid());
        var failed = TestData.PrintJob(number: "SALE-102", documentId: Guid.NewGuid(), status: PrintJobStatus.Failed, attempts: 1, lastError: "انتهت مهلة الطابعة");
        var recent = TestData.PrintJob(number: "SALE-100", documentId: Guid.NewGuid(), status: PrintJobStatus.Printed, printedAt: new DateTime(2026, 9, 14, 11, 0, 0), isReprint: true);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetPendingPrintJobsQuery, PendingPrintJobsDto>(
                    TestData.PendingPrintJobs(new List<PrintJobDto> { queued, processing }, new List<PrintJobDto> { failed }));
                s.Returns<GetRecentPrintedJobsQuery, IReadOnlyList<PrintJobDto>>(new List<PrintJobDto> { recent });
            });
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".form-row-card").Count));
        var cards = cut.FindAll(".form-row-card");

        Assert.Equal("2", cards[0].QuerySelector(".badge-info")!.TextContent.Trim());
        Assert.Equal(2, cards[0].QuerySelectorAll("tbody tr").Count);
        Assert.Contains("SALE-100", cards[0].TextContent);
        Assert.Contains("SALE-101", cards[0].TextContent);
        Assert.Contains("مجدولة", cards[0].TextContent);
        Assert.Contains("قيد الطباعة", cards[0].TextContent);

        Assert.Equal("1", cards[1].QuerySelector(".badge-info")!.TextContent.Trim());
        Assert.Contains("SALE-102", cards[1].TextContent);
        Assert.Contains("انتهت مهلة الطابعة", cards[1].TextContent);
        Assert.Contains("1 / 3", cards[1].TextContent);

        Assert.Equal("1", cards[2].QuerySelector(".badge-info")!.TextContent.Trim());
        Assert.Contains("SALE-100", cards[2].TextContent);
        Assert.Contains("إعادة طباعة", cards[2].TextContent);
        Assert.Contains("2026-09-14 11:00:00", cards[2].TextContent);
    }

    [Fact]
    public void Queue_EmptyState_ShowsEmptyMessages()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetPendingPrintJobsQuery, PendingPrintJobsDto>(TestData.PendingPrintJobs());
                s.Returns<GetRecentPrintedJobsQuery, IReadOnlyList<PrintJobDto>>(new List<PrintJobDto>());
            });
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".form-row-card").Count));
        Assert.Contains("لا توجد مهمات قيد المعالجة.", cut.FindAll(".form-row-card")[0].TextContent);
        Assert.Contains("لا توجد مهمات فاشلة.", cut.FindAll(".form-row-card")[1].TextContent);
        Assert.Contains("لا توجد مهمات مطبوعة بعد.", cut.FindAll(".form-row-card")[2].TextContent);
    }

    [Fact]
    public void Queue_LoadFailure_ShowsError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Fails<GetPendingPrintJobsQuery, PendingPrintJobsDto>("تعذر الوصول إلى قائمة الطباعة.");
                s.Returns<GetRecentPrintedJobsQuery, IReadOnlyList<PrintJobDto>>(new List<PrintJobDto>());
            });
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Contains("تعذر الوصول إلى قائمة الطباعة.", cut.Find(".alert-error").TextContent));
    }

    [Fact]
    public void Queue_RetryFailedJob_SendsRetryCommandAndRefreshes()
    {
        var failed = TestData.PrintJob(number: "SALE-102", documentId: Guid.NewGuid(), status: PrintJobStatus.Failed, attempts: 2, lastError: "خطأ طباعة");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetPendingPrintJobsQuery, PendingPrintJobsDto>(
                    TestData.PendingPrintJobs(failed: new List<PrintJobDto> { failed }));
                s.Returns<GetRecentPrintedJobsQuery, IReadOnlyList<PrintJobDto>>(new List<PrintJobDto>());
                s.Returns<RetryPrintJobCommand, PrintJobDto>(failed);
            });
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".form-row-card").Count));
        cut.FindAll(".form-row-card")[1].QuerySelector("button.btn-outline")!.Click();

        sender.Verify(m => m.Send(It.Is<RetryPrintJobCommand>(c => c.JobId == failed.Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Queue_ReprintRecentJob_SendsReprintCommand()
    {
        var recent = TestData.PrintJob(number: "SALE-100", documentId: Guid.NewGuid(), status: PrintJobStatus.Printed, printedAt: new DateTime(2026, 9, 14, 11, 0, 0));
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetPendingPrintJobsQuery, PendingPrintJobsDto>(TestData.PendingPrintJobs());
                s.Returns<GetRecentPrintedJobsQuery, IReadOnlyList<PrintJobDto>>(new List<PrintJobDto> { recent });
                s.Returns<ReprintPrintJobCommand, PrintJobDto>(recent);
            });
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".form-row-card").Count));
        cut.FindAll(".form-row-card")[2].QuerySelector("button.btn-outline")!.Click();

        sender.Verify(m => m.Send(It.Is<ReprintPrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.SaleReceipt
            && c.DocumentId == recent.DocumentId
            && c.OriginalJobId == recent.Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Queue_RefreshButton_RefetchesPendingJobs()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetPendingPrintJobsQuery, PendingPrintJobsDto>(TestData.PendingPrintJobs());
                s.Returns<GetRecentPrintedJobsQuery, IReadOnlyList<PrintJobDto>>(new List<PrintJobDto>());
            });
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".form-row-card").Count));
        cut.FindAll(".actions-row button.btn-outline")[0].Click();

        sender.Verify(m => m.Send(It.Is<GetPendingPrintJobsQuery>(_ => true), It.IsAny<CancellationToken>()), Times.AtLeast(2));
    }
}
