using Bunit;
using CleverSys.Application.Features.Printing;
using CleverSys.Application.Features.Printing.Dtos;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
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
        var printer = TestData.PrinterConfiguration();
        var template = TestData.LabelTemplate(printerConfigurationId: printer.Id);
        var preview = new BarcodePrintPreviewDto(
            entityId,
            "Item",
            "62910",
            template,
            1,
            "data:image/svg+xml,%3Csvg%3E%3Crect/%3E%3C/svg%3E");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(new[] { template })
                         .Returns<GetPrinterConfigurationQuery, PrinterConfigurationDto>(printer)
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
        var printer = TestData.PrinterConfiguration();
        var template = TestData.LabelTemplate(printerConfigurationId: printer.Id);
        var preview = new BarcodePrintPreviewDto(
            entityId,
            "Item",
            "62910",
            template,
            1,
            "data:image/svg+xml,%3Csvg%3E%3Crect/%3E%3C/svg%3E");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(new[] { template })
                         .Returns<GetPrinterConfigurationQuery, PrinterConfigurationDto>(printer)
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
        var printer = TestData.PrinterConfiguration();
        var template = TestData.LabelTemplate(printerConfigurationId: printer.Id);
        var (ctx, _, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(new[] { template })
                         .Returns<GetPrinterConfigurationQuery, PrinterConfigurationDto>(printer)
                         .Fails<GetBarcodePrintPreviewQuery, BarcodePrintPreviewDto>("قيمة الباركود غير صالحة."));

        using var cut = ctx.Render<CleverSys.App.Components.BarcodePrintModal>(p => p
            .Add(x => x.Visible, true)
            .Add(x => x.EntityType, "Item")
            .Add(x => x.EntityId, Guid.NewGuid())
            .Add(x => x.BarcodeValue, "ABC"));

        cut.WaitForAssertion(() => Assert.Contains("قيمة الباركود غير صالحة.", cut.Find(".alert-error").TextContent));
    }

    // —— زر الطباعة ما يبقاش ميّت: أي سبب بيمنع الطباعة بيتقال بالعربي والزر يفضل قابل للضغط ——

    [Fact]
    public void Modal_NoActiveTemplate_PrintStaysClickableAndExplainsInArabic()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(
                Array.Empty<LabelTemplateDto>()));

        using var cut = ctx.Render<CleverSys.App.Components.BarcodePrintModal>(p => p
            .Add(x => x.Visible, true)
            .Add(x => x.EntityType, "Item")
            .Add(x => x.EntityId, Guid.NewGuid())
            .Add(x => x.BarcodeValue, "62910"));

        cut.WaitForAssertion(() => Assert.Contains("مفيش قالب ملصق مفعّل", cut.Markup));

        var printButton = cut.Find(".modal-foot .btn-primary");
        Assert.False(printButton.HasAttribute("disabled"));
        printButton.Click();

        // مفيش إرسال لمهمة طباعة، والسبب ظاهر في نفس النافذة.
        sender.Verify(m => m.Send(It.IsAny<EnqueueBarcodePrintCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Contains("مفيش قالب ملصق مفعّل", cut.Markup);
        Assert.Contains("settings/barcode-print", cut.Markup);
    }

    [Fact]
    public void Modal_TemplateWithoutPrinter_ExplainsAndDoesNotEnqueue()
    {
        var entityId = Guid.NewGuid();
        var template = TestData.LabelTemplate(printerConfigurationId: null);
        var preview = new BarcodePrintPreviewDto(
            entityId, "Item", "62910", template, 1,
            "data:image/svg+xml,%3Csvg%3E%3Crect/%3E%3C/svg%3E");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(new[] { template })
                         .Returns<GetBarcodePrintPreviewQuery, BarcodePrintPreviewDto>(preview));

        using var cut = ctx.Render<CleverSys.App.Components.BarcodePrintModal>(p => p
            .Add(x => x.Visible, true)
            .Add(x => x.EntityType, "Item")
            .Add(x => x.EntityId, entityId)
            .Add(x => x.BarcodeValue, "62910"));

        cut.WaitForAssertion(() => Assert.Contains("مش مربوط بطابعة", cut.Markup));

        var printButton = cut.Find(".modal-foot .btn-primary");
        Assert.False(printButton.HasAttribute("disabled"));
        printButton.Click();

        sender.Verify(m => m.Send(It.IsAny<EnqueueBarcodePrintCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Contains("مش مربوط بطابعة", cut.Markup);
    }

    [Fact]
    public void Modal_PrinterNotInstalled_ExplainsAndDoesNotEnqueue()
    {
        var entityId = Guid.NewGuid();
        var printer = TestData.PrinterConfiguration(name: "طابعة ملصقات افتراضية");
        var template = TestData.LabelTemplate(printerConfigurationId: printer.Id);
        var preview = new BarcodePrintPreviewDto(
            entityId, "Item", "62910", template, 1,
            "data:image/svg+xml,%3Csvg%3E%3Crect/%3E%3C/svg%3E");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(new[] { template })
                         .Returns<GetPrinterConfigurationQuery, PrinterConfigurationDto>(printer)
                         .Returns<GetBarcodePrintPreviewQuery, BarcodePrintPreviewDto>(preview),
            installedPrinters: new FakeInstalledPrinterProvider { ResolveAnyName = false });

        using var cut = ctx.Render<CleverSys.App.Components.BarcodePrintModal>(p => p
            .Add(x => x.Visible, true)
            .Add(x => x.EntityType, "Item")
            .Add(x => x.EntityId, entityId)
            .Add(x => x.BarcodeValue, "62910"));

        // رَナー الـCI بطيء في أول رسم؛ المهلة الافتراضية (ثانية) مش كفاية.
        cut.WaitForAssertion(() => Assert.Contains("مش مثبتة على الجهاز", cut.Markup), TimeSpan.FromSeconds(15));

        cut.Find(".modal-foot .btn-primary").Click();

        sender.Verify(m => m.Send(It.IsAny<EnqueueBarcodePrintCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Contains("مش مثبتة على الجهاز", cut.Markup);
    }

    [Fact]
    public void Modal_UserWithoutBarcodePrintPermission_SeesArabicReason()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetLabelTemplatesQuery, IReadOnlyList<LabelTemplateDto>>(
                Array.Empty<LabelTemplateDto>()),
            user: u => u.AuthenticateAs(role: UserRole.Cashier, permissions: SystemPermission.Items));

        using var cut = ctx.Render<CleverSys.App.Components.BarcodePrintModal>(p => p
            .Add(x => x.Visible, true)
            .Add(x => x.EntityType, "Item")
            .Add(x => x.EntityId, Guid.NewGuid())
            .Add(x => x.BarcodeValue, "62910"));

        cut.WaitForAssertion(() => Assert.Contains("ملصقات الباركود", cut.Markup));

        var printButton = cut.Find(".modal-foot .btn-primary");
        Assert.False(printButton.HasAttribute("disabled"));
        printButton.Click();

        sender.Verify(m => m.Send(It.IsAny<EnqueueBarcodePrintCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
