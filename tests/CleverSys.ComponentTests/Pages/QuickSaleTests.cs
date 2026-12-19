using Bunit;
using CleverSys.Application.Features.Customers;
using CleverSys.Application.Features.CompanyProfile;
using CleverSys.Application.Features.Items;
using CleverSys.Application.Features.Lookups;using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.Printing;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class QuickSaleTests
{
    private static void BaseSetup(
        Mock<ISender> sender,
        LookupsDto? lookups = null,
        params ItemListItemDto[] products) =>
        sender
            .Returns<GetLookupsQuery, LookupsDto>(lookups ?? TestData.SingleWarehouse())
            .Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(TestData.PageOf(new List<CustomerListItemDto>()))
            .Returns<ListItemsQuery, PagedResult<ItemListItemDto>>(TestData.PageOf(products.ToList()));

    private static ItemDto SetupWithProduct(Mock<ISender> sender, LookupsDto? lookups = null, params CustomerListItemDto[] customers)
    {
        var id = Guid.NewGuid();
        var item = TestData.Item(id: id);
        sender
            .Returns<GetLookupsQuery, LookupsDto>(lookups ?? TestData.SingleWarehouse())
            .Returns<ListItemsQuery, PagedResult<ItemListItemDto>>(TestData.PageOf(new List<ItemListItemDto> { TestData.ItemListItem(id: id) }))
            .Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(TestData.PageOf(customers.ToList()))
            .Returns<GetItemQuery, ItemDto>(item)
            .Returns<GetItemBatchQuery, ItemBatchInfoDto?>(null)
            .Returns<GetCompanyProfileQuery, CompanyProfileBundleDto>(TestData.CompanyProfileBundle());
        return item;
    }

    [Fact]
    public async Task QuickSale_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<LookupsDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Setup(m => m.Send(It.IsAny<GetLookupsQuery>(), It.IsAny<CancellationToken>())).Returns(gate.Task);
                s.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(TestData.PageOf(new List<CustomerListItemDto>()));
                s.Returns<ListItemsQuery, PagedResult<ItemListItemDto>>(TestData.PageOf(new List<ItemListItemDto>()));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<LookupsDto>.Success(TestData.SingleWarehouse()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.NotNull(cut.Find(".pos-shell"));
    }

    [Fact]
    public void QuickSale_InitialRender_PopulatesProductsAndAutoSelectsSingleWarehouse()
    {
        var lookups = TestData.SingleWarehouse();
        var item = TestData.ItemListItem(name: "مياه", code: "2001", sellPrice: 15m);
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => BaseSetup(s, lookups, item));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        Assert.Equal("1 صنف", cut.Find(".pos-bar .badge-info").TextContent);
        var card = cut.Find(".pos-card");
        Assert.Contains("مياه", card.TextContent);
        Assert.Contains("2001", card.TextContent);
        Assert.Equal("15.00 ج.م.", cut.Find(".product-price").TextContent);
        Assert.DoesNotContain("ToString", card.TextContent);

        Assert.Equal(lookups.Warehouses[0].Id.ToString(), cut.FindAll("select.form-control")[0].GetAttribute("value"));
        Assert.Equal("Cash", cut.FindAll("select.form-control")[1].GetAttribute("value"));
        Assert.Contains("المدفوع", cut.Find(".ticket-totals").TextContent);
    }

    [Fact]
    public void QuickSale_AddProduct_AddsLineUpdatesSubTotalAndEnablesSave()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => SetupWithProduct(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        Assert.Equal("شامبو", cut.Find(".tl-name").TextContent);
        Assert.Equal("20.00 ج.م.", cut.Find(".money-total").TextContent);
        Assert.Contains("20.00 ج.م.", cut.Find(".ticket-totals").TextContent);
        Assert.Null(cut.Find(".btn-sale").GetAttribute("disabled"));

        cut.FindAll(".qty-btn")[1].Click();
        cut.WaitForAssertion(() => Assert.Contains("40.00 ج.م.", cut.Find(".ticket-totals").TextContent));
    }

    [Fact]
    public void QuickSale_SelectProduct_ReturnsFocusToSearchBox()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => SetupWithProduct(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        Assert.Contains(
            ctx.JSInterop.Invocations,
            i => i.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void QuickSale_RemoveLine_RestoresEmptyTicket()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => SetupWithProduct(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.Find(".tl-remove").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-empty")));
        Assert.NotNull(cut.Find(".btn-sale").GetAttribute("disabled"));
    }

    [Fact]
    public void QuickSale_ItemLoadFailure_ShowsError()
    {
        var productId = Guid.NewGuid();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                BaseSetup(s, null, TestData.ItemListItem(id: productId));
                s.Fails<GetItemQuery, ItemDto>("الصنف غير موجود.");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.Contains("الصنف غير موجود.", cut.Find(".alert-error").TextContent));
    }

    [Fact]
    public void QuickSale_CreditSaveWithoutCustomer_ShowsValidationErrorAndSendsNothing()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => SetupWithProduct(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.FindAll("select.form-control")[1].Change("Credit");
        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("select.form-control").Count));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Contains("البيع الآجل يتطلب اختيار عميل.", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreateSalesInvoiceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void QuickSale_ExpiredBatch_WarnsBeforeSavingAndSendsConfirmation()
    {
        ItemDto item = null!;
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                item = SetupWithProduct(s);
                s.Returns<CreateSalesInvoiceCommand, SalesInvoiceDto>(TestData.SalesInvoiceDto());
                s.Setup(x => x.Send(It.IsAny<GetItemBatchQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(Result<ItemBatchInfoDto?>.Success(new ItemBatchInfoDto(
                        DateTime.Today.AddDays(-40),
                        10m,
                        5m,
                        DateOnly.FromDateTime(DateTime.Today.AddDays(-2)),
                        "LOT-EXPIRED")));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.WaitForAssertion(() => Assert.Contains("منتهية الصلاحية", cut.Markup));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Contains("بضاعة منتهية الصلاحية في التذكرة", cut.Markup));
        sender.Verify(m => m.Send(It.IsAny<CreateSalesInvoiceCommand>(), It.IsAny<CancellationToken>()), Times.Never);

        cut.FindAll("button").First(b => b.TextContent.Contains("أكد البيع من دفعة منتهية")).Click();
        cut.WaitForAssertion(() => sender.Verify(
            m => m.Send(It.Is<CreateSalesInvoiceCommand>(c => c.AllowExpiredLots && c.Items.Count == 1 && c.Items[0].ItemId == item.Id),
                It.IsAny<CancellationToken>()),
            Times.Once));
    }

    [Fact]
    public void QuickSale_CreditSave_SendsCommandAndStaysOnScreen()
    {
        var lookups = TestData.SingleWarehouse();
        var customer = TestData.Customer();
        ItemDto item = null!;
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                item = SetupWithProduct(s, lookups, customer);
                s.Returns<CreateSalesInvoiceCommand, SalesInvoiceDto>(TestData.SalesInvoiceDto());
            });
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        cut.FindAll("select.form-control")[1].Change("Credit");
        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("select.form-control").Count));

        cut.FindAll("select.form-control")[2].Change(customer.Id.ToString());
        cut.Find("input.tt-paid").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "5" });
        cut.WaitForAssertion(() => Assert.Equal("15.00 ج.م.", cut.Find(".tt-due .num").TextContent));
        Assert.DoesNotContain("ToString", cut.Find(".ticket-totals").TextContent);

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Equal("http://localhost/", nav.Uri));
        Assert.Contains("تم حفظ الفاتورة", cut.Find(".alert-success").TextContent);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-empty")));

        sender.Verify(m => m.Send(It.Is<CreateSalesInvoiceCommand>(c =>
            c.CustomerId == customer.Id
            && c.PaymentType == PaymentType.Credit
            && c.WarehouseId == lookups.Warehouses[0].Id
            && c.PaidAmount == 5m
            && c.Items.Count == 1
            && c.Items[0].ItemId == item.Id
            && c.Items[0].Quantity == 1
            && c.Items[0].DefaultPrice == 20m
            && c.Items[0].FinalPrice == 20m), It.IsAny<CancellationToken>()), Times.Once);
    }

[Fact]
    public void QuickSale_InstallmentSaveWithoutCustomer_ShowsValidationError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => SetupWithProduct(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.FindAll("select.form-control")[1].Change("Installment");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("input[type=number]")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Contains("البيع بالتقسيط يتطلب اختيار عميل.", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreateSalesInvoiceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void QuickSale_InstallmentSave_SendsInstallmentCountAndDownPayment()
    {
        var lookups = TestData.SingleWarehouse();
        var customer = TestData.Customer();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                SetupWithProduct(s, lookups, customer);
                s.Returns<CreateSalesInvoiceCommand, SalesInvoiceDto>(TestData.SalesInvoiceDto());
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.FindAll("select.form-control")[1].Change("Installment");
        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("select.form-control").Count));
        cut.FindAll("select.form-control")[2].Change(customer.Id.ToString());
        cut.Find("input.tt-paid").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "5" });
        cut.WaitForAssertion(() => Assert.Equal("15.00 ج.م.", cut.Find(".tt-due .num").TextContent));
        Assert.Contains("(مموَّل)", cut.Find(".tt-due").TextContent);

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Contains("تم حفظ الفاتورة", cut.Find(".alert-success").TextContent));

        sender.Verify(m => m.Send(It.Is<CreateSalesInvoiceCommand>(c =>
            c.CustomerId == customer.Id
            && c.PaymentType == PaymentType.Installment
            && c.WarehouseId == lookups.Warehouses[0].Id
            && c.InstallmentCount == 2
            && c.DownPayment == 5m
            && c.PaidAmount == 5m), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void QuickSale_CashSave_SendsCommandWithNullCustomerAndStaysOnScreen()
    {
        var lookups = TestData.SingleWarehouse();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                SetupWithProduct(s, lookups);
                s.Returns<CreateSalesInvoiceCommand, SalesInvoiceDto>(TestData.SalesInvoiceDto());
            });
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Equal("http://localhost/", nav.Uri));
        Assert.Contains("تم حفظ الفاتورة", cut.Find(".alert-success").TextContent);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-empty")));

        sender.Verify(m => m.Send(It.Is<CreateSalesInvoiceCommand>(c =>
            c.CustomerId == null
            && c.PaymentType == PaymentType.Cash
            && c.WarehouseId == lookups.Warehouses[0].Id
            && c.PaidAmount == 20m), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void QuickSale_SaveWithoutWarehouse_ShowsValidationError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => SetupWithProduct(s, TestData.Lookups(warehouses: new())));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));

        cut.Find(".btn-sale").Click();
        cut.WaitForAssertion(() => Assert.Contains("اختر المخزن أولاً.", cut.Find(".alert-error").TextContent));
        sender.Verify(m => m.Send(It.IsAny<CreateSalesInvoiceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void QuickSale_SearchTyping_FiltersItemsImmediately()
    {
        var water = TestData.ItemListItem(name: "مياه", code: "2001", sellPrice: 15m);
        var juice = TestData.ItemListItem(name: "عصير", code: "2002", sellPrice: 10m);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetLookupsQuery, LookupsDto>(TestData.SingleWarehouse());
                s.Returns<ListCustomersQuery, PagedResult<CustomerListItemDto>>(TestData.PageOf(new List<CustomerListItemDto>()));
                s.Setup(m => m.Send(It.IsAny<ListItemsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync((ListItemsQuery q, CancellationToken _) =>
                     Result<PagedResult<ItemListItemDto>>.Success(TestData.PageOf(
                         new[] { water, juice }
                             .Where(i => q.Search == null || i.Name.Contains(q.Search, StringComparison.OrdinalIgnoreCase))
                             .ToList())));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".pos-card").Count));

        cut.Find("input.toolbar-search-input").Input("م");
        cut.WaitForAssertion(() =>
        {
            var cards = cut.FindAll(".pos-card");
            Assert.Single(cards);
            Assert.Contains("مياه", cards[0].TextContent);
        });

        sender.Verify(m => m.Send(It.Is<ListItemsQuery>(q => q.Search == "م"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void QuickSale_AutoPrint_SavesAndEnqueuesSaleReceiptJob()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                SetupWithProduct(s);
                s.Returns<CreateSalesInvoiceCommand, SalesInvoiceDto>(TestData.SalesInvoiceDto());
                s.Returns<EnqueuePrintJobCommand, PrintJobDto>(TestData.PrintJob());
                s.Returns<GetCompanyProfileQuery, CompanyProfileBundleDto>(
                    TestData.CompanyProfileBundle(profile: TestData.CompanyProfile(trigger: PrintTrigger.AutoPrint)));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        cut.Find(".btn-sale").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم حفظ الفاتورة", cut.Find(".alert-success").TextContent));
        Assert.Contains("أُضيفت مهمة الطباعة إلى قائمة الانتظار.", cut.Find(".alert-success").TextContent);
        Assert.DoesNotContain("طباعة الإيصال", cut.Markup);

        sender.Verify(m => m.Send(It.Is<EnqueuePrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.SaleReceipt
            && !c.IsReprint), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void QuickSale_ManualOnly_SavesWithoutEnqueueingPrint()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                SetupWithProduct(s);
                s.Returns<CreateSalesInvoiceCommand, SalesInvoiceDto>(TestData.SalesInvoiceDto());
                s.Returns<GetCompanyProfileQuery, CompanyProfileBundleDto>(
                    TestData.CompanyProfileBundle(profile: TestData.CompanyProfile(trigger: PrintTrigger.ManualOnly)));
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        cut.Find(".btn-sale").Click();

        cut.WaitForAssertion(() => Assert.Contains("تم حفظ الفاتورة", cut.Find(".alert-success").TextContent));
        Assert.DoesNotContain("أُضيفت مهمة الطباعة", cut.Find(".alert-success").TextContent);
        Assert.DoesNotContain("طباعة الإيصال", cut.Markup);
        sender.Verify(m => m.Send(It.IsAny<EnqueuePrintJobCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void QuickSale_PromptBeforePrint_ShowsPromptAndPrintsOnClick()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                SetupWithProduct(s);
                s.Returns<CreateSalesInvoiceCommand, SalesInvoiceDto>(TestData.SalesInvoiceDto());
                s.Returns<EnqueuePrintJobCommand, PrintJobDto>(TestData.PrintJob());
            });
        using var cut = ctx.Render<CleverSys.App.Components.Pages.QuickSale>();

        cut.Find(".pos-card").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".ticket-line")));
        cut.Find(".btn-sale").Click();

        cut.WaitForAssertion(() =>
            Assert.NotNull(cut.FindAll("button.btn-sale").FirstOrDefault(b => b.TextContent.Contains("طباعة الإيصال"))));
        sender.Verify(m => m.Send(It.IsAny<EnqueuePrintJobCommand>(), It.IsAny<CancellationToken>()), Times.Never);

        cut.FindAll("button.btn-sale").First(b => b.TextContent.Contains("طباعة الإيصال")).Click();
        cut.WaitForAssertion(() => Assert.Contains("أُضيفت مهمة الطباعة إلى قائمة الانتظار.", cut.Find(".alert-success").TextContent));
        sender.Verify(m => m.Send(It.Is<EnqueuePrintJobCommand>(c =>
            c.DocumentType == ReceiptDocumentType.SaleReceipt
            && !c.IsReprint), It.IsAny<CancellationToken>()), Times.Once);
    }
}
