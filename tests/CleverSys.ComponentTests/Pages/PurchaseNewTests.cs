using Bunit;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Lookups;
using CleverSys.Application.Features.Purchases;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class PurchaseNewTests
{
    private static void BaseSetup(
        Mock<ISender> sender,
        LookupsDto? lookups = null,
        params ItemListItemDto[] products) =>
        sender
            .Returns<GetLookupsQuery, LookupsDto>(lookups ?? TestData.Lookups())
            .Returns<ListItemsQuery, PagedResult<ItemListItemDto>>(TestData.PageOf(products.ToList()));

    private static ItemDto SetupWithProduct(Mock<ISender> sender, LookupsDto? lookups = null)
    {
        var id = Guid.NewGuid();
        var item = TestData.Item(id: id);
        sender
            .Returns<GetLookupsQuery, LookupsDto>(lookups ?? TestData.Lookups())
            .Returns<ListItemsQuery, PagedResult<ItemListItemDto>>(TestData.PageOf(new List<ItemListItemDto> { TestData.ItemListItem(id: id) }))
            .Returns<GetItemQuery, ItemDto>(item);
        return item;
    }

    [Fact]
    public async Task PurchaseNew_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<LookupsDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Setup(m => m.Send(It.IsAny<GetLookupsQuery>(), It.IsAny<CancellationToken>())).Returns(gate.Task);
                s.Returns<ListItemsQuery, PagedResult<ItemListItemDto>>(TestData.PageOf(new List<ItemListItemDto>()));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.PurchaseNew>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<LookupsDto>.Success(TestData.Lookups()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find(".pos-shell"));
    }

    [Fact]
    public void PurchaseNew_InitialRender_PopulatesSupplierAndWarehouseSelects()
    {
        var lookups = TestData.Lookups();
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, lookups));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.PurchaseNew>();

        var selects = cut.FindAll("select.form-control");
        Assert.Equal(3, selects.Count);

        Assert.Equal("", selects[0].GetAttribute("value"));
        Assert.Equal(lookups.Warehouses[0].Id.ToString(), selects[1].GetAttribute("value"));
        Assert.Equal("Cash", selects[2].GetAttribute("value"));

        Assert.StartsWith("2", cut.Find("input[type=date]").GetAttribute("value"));
    }

    [Fact]
    public void PurchaseNew_AddProduct_AddsLineWithPurchaseCost()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => SetupWithProduct(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.PurchaseNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        Assert.Equal("شامبو", cut.Find(".tl-name").TextContent);
        Assert.Equal("10.00 ج.م.", cut.Find(".money-total").TextContent);
        Assert.Contains("10.00 ج.م.", cut.Find(".ticket-totals").TextContent);
        Assert.Null(cut.Find(".btn-sale").GetAttribute("disabled"));
    }

    [Fact]
    public void PurchaseNew_SaveWithoutSupplier_ShowsValidationErrorAndSendsNothing()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => SetupWithProduct(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.PurchaseNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Contains("اختر المورد أولاً.", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreatePurchaseInvoiceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void PurchaseNew_SaveWithSupplierButNoWarehouse_ShowsValidationError()
    {
        var lookups = TestData.Lookups(warehouses: new());
        var supplier = lookups.Suppliers[0];
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => SetupWithProduct(s, lookups));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.PurchaseNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        cut.FindAll("select.form-control")[0].Change(supplier.Id.ToString());

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Contains("اختر المخزن أولاً.", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreatePurchaseInvoiceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void PurchaseNew_CashSave_SendsCommandAndNavigatesToPurchases()
    {
        var lookups = TestData.Lookups();
        var supplier = lookups.Suppliers[0];
        var warehouse = lookups.Warehouses[0];
        ItemDto item = null!;
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                item = SetupWithProduct(s, lookups);
                s.Returns<CreatePurchaseInvoiceCommand, PurchaseInvoiceDto>(TestData.PurchaseInvoiceDto());
            },
            user: u => u.AuthenticateAs());
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.PurchaseNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        cut.FindAll("select.form-control")[0].Change(supplier.Id.ToString());

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Equal("http://localhost/purchases", nav.Uri));

        sender.Verify(m => m.Send(It.Is<CreatePurchaseInvoiceCommand>(c =>
            c.SupplierId == supplier.Id
            && c.WarehouseId == warehouse.Id
            && c.PaymentType == PaymentType.Cash
            && c.CreatedByUserId == user.Object.UserId
            && c.PaidAmount == 10m
            && c.Notes == null
            && c.Items.Count == 1
            && c.Items[0].ItemId == item.Id
            && c.Items[0].Quantity == 1
            && c.Items[0].UnitCost == 10m), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void PurchaseNew_CreditPaidAboveTotal_ShowsValidationError()
    {
        var lookups = TestData.Lookups();
        var supplier = lookups.Suppliers[0];
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => SetupWithProduct(s, lookups));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.PurchaseNew>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        cut.FindAll("select.form-control")[0].Change(supplier.Id.ToString());
        cut.FindAll("select.form-control")[2].Change("Credit");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("input.tt-paid")));
        cut.Find("input.tt-paid").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "20" });
        cut.WaitForAssertion(() => Assert.Equal("-10.00 ج.م.", cut.Find(".tt-due .num").TextContent));
        Assert.DoesNotContain("ToString", cut.Find(".ticket-totals").TextContent);

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Contains("المقدَّم لا يمكن أن يتجاوز الإجمالي.", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreatePurchaseInvoiceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
