using Bunit;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Components;

public class BarcodePrintModalTests
{
    [Fact]
    public void Modal_Visible_UsesProvidedBarcodeValueForPreview()
    {
        var entityId = Guid.NewGuid();
        var template = TestData.LabelTemplate();
        var preview = new BarcodePrintPreviewDto(
            entityId,
            "Item",
            "62910",
            template,
            1,
            "data:image/svg+xml,%3Csvg%3E%3Crect/%3E%3C/svg%3E");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(new[] { template })
                         .Returns<GetBarcodePrintPreviewQuery, BarcodePrintPreviewDto>(preview));

        using var cut = ctx.Render<CleverSys.App.Components.BarcodePrintModal>(p => p
            .Add(x => x.Visible, true)
            .Add(x => x.EntityType, "Item")
            .Add(x => x.EntityId, entityId)
            .Add(x => x.BarcodeValue, "62910"));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".barcode-preview img")));
        Assert.Equal("62910", cut.Find(".barcode-preview-code").TextContent);
        sender.Verify(m => m.Send(It.Is<GetBarcodePrintPreviewQuery>(q =>
            q.EntityId == entityId && q.BarcodeValue == "62910"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Modal_Print_UsesProvidedBarcodeValue()
    {
        var entityId = Guid.NewGuid();
        var template = TestData.LabelTemplate();
        var preview = new BarcodePrintPreviewDto(
            entityId,
            "Item",
            "62910",
            template,
            1,
            "data:image/svg+xml,%3Csvg%3E%3Crect/%3E%3C/svg%3E");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(new[] { template })
                         .Returns<GetBarcodePrintPreviewQuery, BarcodePrintPreviewDto>(preview)
                         .Returns<EnqueueBarcodePrintCommand, PrintJobDto>(TestData.PrintJob()));

        using var cut = ctx.Render<CleverSys.App.Components.BarcodePrintModal>(p => p
            .Add(x => x.Visible, true)
            .Add(x => x.EntityType, "Item")
            .Add(x => x.EntityId, entityId)
            .Add(x => x.BarcodeValue, "62910"));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".barcode-preview img")));
        cut.Find(".modal-foot .btn-primary").Click();

        sender.Verify(m => m.Send(It.Is<EnqueueBarcodePrintCommand>(q =>
            q.EntityId == entityId && q.BarcodeValue == "62910"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Modal_ImageFailure_ShowsErrorInsteadOfEmptyPreview()
    {
        var template = TestData.LabelTemplate();
        var (ctx, _, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(new[] { template })
                         .Fails<GetBarcodePrintPreviewQuery, BarcodePrintPreviewDto>("قيمة الباركود غير صالحة."));

        using var cut = ctx.Render<CleverSys.App.Components.BarcodePrintModal>(p => p
            .Add(x => x.Visible, true)
            .Add(x => x.EntityType, "Item")
            .Add(x => x.EntityId, Guid.NewGuid())
            .Add(x => x.BarcodeValue, "ABC"));

        cut.WaitForAssertion(() => Assert.Contains("قيمة الباركود غير صالحة.", cut.Find(".alert-error").TextContent));
    }
}
