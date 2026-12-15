using Bunit;
using CleverSys.Application.Features.ReceiptTemplates;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class ReceiptTemplatesSettingsTests
{
    [Fact]
    public async Task Templates_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<IReadOnlyList<ReceiptTemplateDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<ListReceiptTemplatesQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ReceiptTemplatesSettings>();

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<IReadOnlyList<ReceiptTemplateDto>>.Success(
            new List<ReceiptTemplateDto> { TestData.ReceiptTemplate() }));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Single(cut.FindAll(".form-row-card"));
    }

    [Fact]
    public void Templates_LoadFailure_ShowsError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<ListReceiptTemplatesQuery, IReadOnlyList<ReceiptTemplateDto>>("تعذر تحميل القوالب."));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ReceiptTemplatesSettings>();

        cut.WaitForAssertion(() => Assert.Contains("تعذر تحميل القوالب.", cut.Find(".alert-error").TextContent));
    }

    [Fact]
    public void Templates_RendersAllCards_WithNameWidthAndRegions()
    {
        var thermal = TestData.ReceiptTemplate(
            name: "إيصال حراري 58 مم",
            type: ReceiptTemplateType.Thermal58,
            paperWidthMm: 58,
            maxCharsPerLine: 32);
        var a4 = TestData.ReceiptTemplate(
            name: "فاتورة ضريبية A4",
            type: ReceiptTemplateType.A4TaxInvoice,
            encoding: ReceiptEncoding.Pdf,
            paperWidthMm: 210,
            maxCharsPerLine: 100,
            enabledDocs: (long)ReceiptDocumentType.SaleReceipt);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<ListReceiptTemplatesQuery, IReadOnlyList<ReceiptTemplateDto>>(
                new List<ReceiptTemplateDto> { thermal, a4 }));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ReceiptTemplatesSettings>();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".form-row-card").Count));

        var first = cut.FindAll(".form-row-card")[0];
        Assert.Contains("إيصال حراري 58 مم", first.TextContent);
        Assert.Contains("حراري 58 مم", first.TextContent);
        Assert.Contains("58 مم", first.TextContent);
        Assert.Contains("بيانات العميل", first.TextContent);
        Assert.Contains("المدفوع والمتبقي", first.TextContent);

        var second = cut.FindAll(".form-row-card")[1];
        Assert.Contains("فاتورة ضريبية A4", second.TextContent);
        Assert.Contains("210 مم", second.TextContent);
    }

    [Fact]
    public void Templates_Save_SendsUpdateCommandShowsSuccess()
    {
        var template = TestData.ReceiptTemplate();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListReceiptTemplatesQuery, IReadOnlyList<ReceiptTemplateDto>>(
                    new List<ReceiptTemplateDto> { template });
                s.Returns<UpdateReceiptTemplateCommand, ReceiptTemplateDto>(template);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ReceiptTemplatesSettings>();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".form-row-card")));
        var card = cut.Find(".form-row-card");

        card.QuerySelectorAll("input")[0].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "إيصال مطور" });
        card.QuerySelector(".form-actions .btn-primary")!.Click();

        cut.WaitForAssertion(() => Assert.Contains("تم حفظ القالب.", card.QuerySelector(".form-actions .form-msg")!.TextContent));
        sender.Verify(m => m.Send(It.Is<UpdateReceiptTemplateCommand>(c =>
            c.Id == template.Id
            && c.Name == "إيصال مطور"
            && c.Copies == template.Copies
            && c.IsActive == template.IsActive), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Templates_SaveFailure_ShowsServerError()
    {
        var template = TestData.ReceiptTemplate();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListReceiptTemplatesQuery, IReadOnlyList<ReceiptTemplateDto>>(
                    new List<ReceiptTemplateDto> { template });
                s.Fails<UpdateReceiptTemplateCommand, ReceiptTemplateDto>("اسم القالب مطلوب.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ReceiptTemplatesSettings>();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".form-row-card")));
        var card = cut.Find(".form-row-card");

        card.QuerySelector(".form-actions .btn-primary")!.Click();

        cut.WaitForAssertion(() => Assert.Contains("اسم القالب مطلوب.", card.QuerySelector(".form-actions .form-msg")!.TextContent));
    }

    [Fact]
    public void Templates_ToggleDocument_UpdatesEnabledTypes()
    {
        var template = TestData.ReceiptTemplate(enabledDocs: (long)ReceiptDocumentType.SaleReceipt);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<ListReceiptTemplatesQuery, IReadOnlyList<ReceiptTemplateDto>>(
                    new List<ReceiptTemplateDto> { template });
                s.Returns<UpdateReceiptTemplateCommand, ReceiptTemplateDto>(template);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ReceiptTemplatesSettings>();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".form-row-card")));
        var card = cut.Find(".form-row-card");

        var checkboxes = card.QuerySelectorAll(".perm-grid input[type=checkbox]");
        var salesReturnBox = checkboxes[1];
        Assert.Null(salesReturnBox.GetAttribute("checked"));
        salesReturnBox.Change(true);

        cut.Find(".form-row-card").QuerySelector(".form-actions .btn-primary")!.Click();

        cut.WaitForAssertion(() => Assert.Contains("تم حفظ القالب.",
            cut.Find(".form-row-card").QuerySelector(".form-actions .form-msg")!.TextContent));
        sender.Verify(m => m.Send(It.Is<UpdateReceiptTemplateCommand>(c =>
            (c.EnabledDocumentTypes & (long)ReceiptDocumentType.SaleReceipt) == (long)ReceiptDocumentType.SaleReceipt
            && (c.EnabledDocumentTypes & (long)ReceiptDocumentType.SalesReturn) == (long)ReceiptDocumentType.SalesReturn), It.IsAny<CancellationToken>()), Times.Once);
    }
}
