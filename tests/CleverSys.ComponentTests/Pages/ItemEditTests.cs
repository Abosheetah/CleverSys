using Bunit;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Lookups;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class ItemEditTests
{
    private static void WithData(Mock<ISender> sender, ItemDto item)
    {
        sender.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
        sender.Returns<GetItemQuery, ItemDto>(item);
        sender.Returns<UpdateItemCommand, ItemDto>(item);
    }

    [Fact]
    public void ItemEdit_LoadFailure_ShowsErrorAndNoForm()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetLookupsQuery, LookupsDto>(TestData.Lookups());
                s.Fails<GetItemQuery, ItemDto>("الصنف غير موجود.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemEdit>(
            p => p.Add(c => c.Id, Guid.NewGuid()));

        Assert.Contains("الصنف غير موجود", cut.Find(".inline-msg.error").TextContent);
        Assert.Empty(cut.FindAll(".form-row-card"));
    }

    [Fact]
    public void ItemEdit_LoadedItem_ShowsReadOnlyCodeAndName()
    {
        var item = TestData.Item(name: "شامبو", code: "1001");
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemEdit>(
            p => p.Add(c => c.Id, item.Id));

        Assert.Equal("1001", cut.Find("#item-code").GetAttribute("value"));
        Assert.True(cut.Find("#item-code").HasAttribute("readonly"));
        Assert.Equal("شامبو", cut.Find("#item-name").GetAttribute("value"));
        Assert.DoesNotContain("رصيد افتتاحي", cut.Markup);
    }

    [Fact]
    public void ItemEdit_UnitsHaveNoRemoveButton()
    {
        var item = TestData.Item();
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemEdit>(
            p => p.Add(c => c.Id, item.Id));

        var unitsCard = cut.FindAll(".form-row-card")
            .First(c => c.TextContent.Contains("وحدات"));
        Assert.DoesNotContain("إزالة", unitsCard.TextContent);
    }

    [Fact]
    public void ItemEdit_SaveSuccess_SendsUpdateItemCommandWithIds()
    {
        var barcodeId = Guid.NewGuid();
        var item = TestData.Item(
            barcodes: new() { new ItemBarcodeDto(barcodeId, "6291001", true, null, null) });
        var unitOfMeasureId = item.Units[0].UnitOfMeasureId;
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemEdit>(
            p => p.Add(c => c.Id, item.Id));

        cut.Find("#item-name").TriggerEvent("oninput",
            new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "شامبو جديد" });
        cut.Find(".actions-row button").Click();

        sender.Verify(m => m.Send(It.Is<UpdateItemCommand>(c =>
            c.Id == item.Id
            && c.Name == "شامبو جديد"
            && c.Units.Count > 0
            && c.Units.Any(u => u.UnitOfMeasureId == unitOfMeasureId)
            && c.Barcodes.Count == 1
            && c.Barcodes.Any(b => b.Id == barcodeId)
            && c.Barcodes.All(b => b.Id.HasValue)), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("تم حفظ التعديلات", cut.Markup);
    }

    [Fact]
    public void ItemEdit_SaveSuccess_PutsBaseUnitFirstInCommand()
    {
        var barcodeId = Guid.NewGuid();
        var item = TestData.Item(
            barcodes: new() { new ItemBarcodeDto(barcodeId, "6291002", true, null, null) },
            units: new[]
            {
                TestData.ItemUnit(conversion: 2m),
                TestData.ItemUnit(conversion: 1m),
            });
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => WithData(s, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ItemEdit>(
            p => p.Add(c => c.Id, item.Id));

        cut.Find(".actions-row button").Click();

        sender.Verify(m => m.Send(It.Is<UpdateItemCommand>(c =>
            c.Units.Count == 2 && c.Units[0].ConversionFactor == 1m), It.IsAny<CancellationToken>()), Times.Once);
    }
}
