using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Installments;
using CleverSys.Application.Features.Notifications;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class InstallmentNotificationsAndReportTests(TestFixture fixture)
{
    private static int _invoiceSeq;
    [Fact]
    public async Task RefreshNotifications_CreatesReminderForTheUpcomingInstallmentAndIsIdempotent()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // نافذة ٤٥ يوم: أول قسط بيقع دايمًا جواها، مهما كان يوم تشغيل الاختبار
        // (آخر الشهر بيزحزح أول قسط يوم أو اتنين، والنص بيتغير معاه).
        await sender.Send(new UpdateNotificationSettingsCommand(45, false, null, null));
        var (planId, soldId) = await CreateInstallmentInvoice(scope, sender);

        var first = await sender.Send(new RefreshNotificationsCommand());
        Assert.True(first.IsSuccess, first.Error);
        Assert.True(first.Value >= 1);

        var notifications = scope.ServiceProvider.GetRequiredService<IRepository<Notification>>();
        var items = await notifications.Query()
            .Where(n => n.InstallmentPlanId == planId && !n.IsDeleted)
            .OrderBy(n => n.InstallmentSequence)
            .ToListAsync();

        // القسط الأول ليه إشعار واحد بس، والتاني ممكن يبقى جوه النافذة كمان — بنختبر الأول.
        var firstReminders = items.Where(n => n.InstallmentSequence == 1).ToList();
        Assert.Single(firstReminders);
        // نص الإشعار بيتغير حسب قرب الميعاد (النهاردة/غدًا/مستحق يوم) — اللي ثابت إنه عن القسط الأول.
        Assert.Contains("قسط رقم 1", firstReminders[0].Message);
        Assert.Equal(soldId, firstReminders[0].SalesInvoiceId);

        await sender.Send(new RefreshNotificationsCommand());
        Assert.Equal(
            1,
            await notifications.Query().CountAsync(n => n.InstallmentPlanId == planId && !n.IsDeleted && n.InstallmentSequence == 1));
    }

    [Fact]
    public async Task RefreshNotifications_LeadDaysSetting_ExtendsWindow()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await sender.Send(new UpdateNotificationSettingsCommand(1, false, null, null));
        var (planId, _) = await CreateInstallmentInvoice(scope, sender);

        await sender.Send(new RefreshNotificationsCommand());

        var longer = await sender.Send(new UpdateNotificationSettingsCommand(45, false, null, null));
        Assert.True(longer.IsSuccess, longer.Error);

        var second = await sender.Send(new RefreshNotificationsCommand());
        Assert.True(second.IsSuccess, second.Error);
        Assert.True(second.Value >= 1);

        var notifications = scope.ServiceProvider.GetRequiredService<IRepository<Notification>>();
        var items = await notifications.Query().Where(n => n.InstallmentPlanId == planId && !n.IsDeleted)
            .OrderBy(n => n.InstallmentSequence).ToListAsync();
        Assert.Equal(2, items.Count);
        Assert.Contains("مستحق يوم", items[1].Message);
        Assert.Equal(2, items[1].InstallmentSequence);
    }

    [Fact]
    public async Task MarkReadAndDelete_ManagePersistedNotifications()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // نافذة واسعة عشان فيه إشعار مضمون مهما كان تاريخ تشغيل الاختبار.
        await sender.Send(new UpdateNotificationSettingsCommand(45, false, null, null));
        var (planId, _) = await CreateInstallmentInvoice(scope, sender);
        await sender.Send(new RefreshNotificationsCommand());

        var notifications = scope.ServiceProvider.GetRequiredService<IRepository<Notification>>();
        var notification = await notifications.Query()
            .Where(n => n.InstallmentPlanId == planId && !n.IsDeleted)
            .OrderBy(n => n.InstallmentSequence)
            .FirstAsync();

        var markRead = await sender.Send(new MarkNotificationReadCommand(notification.Id));
        Assert.True(markRead.IsSuccess, markRead.Error);

        var persisted = await notifications.GetByIdAsync(notification.Id);
        Assert.NotNull(persisted);
        Assert.True(persisted!.IsRead);

        var list = await sender.Send(new GetNotificationsQuery());
        Assert.True(list.IsSuccess, list.Error);
        Assert.Contains(list.Value!.Items, n => n.Id == notification.Id && n.IsRead);

        var delete = await sender.Send(new DeleteNotificationCommand(notification.Id));
        Assert.True(delete.IsSuccess, delete.Error);
        // الإشعار المحذوف بيختفي، والإشعارات التانية بتفضل زي ما هي.
        Assert.Equal(
            0,
            await notifications.Query().CountAsync(n => n.Id == notification.Id && !n.IsDeleted));
        Assert.DoesNotContain(
            await notifications.Query().Where(n => n.InstallmentPlanId == planId && !n.IsDeleted).ToListAsync(),
            n => n.Id == notification.Id);
    }

    [Fact]
    public async Task InstallmentDueReport_ReturnsUnpaidInRange_ExcludesPaidAndOutside()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var (planId, soldId) = await CreateInstallmentInvoice(scope, sender);

        var wide = await sender.Send(new GetInstallmentDueReportQuery(DateTime.Today, DateTime.Today.AddMonths(3)));
        Assert.True(wide.IsSuccess, wide.Error);
        var wideRows = wide.Value!.Items.Where(x => x.PlanId == planId).ToList();
        Assert.Equal(2, wideRows.Count);
        Assert.All(wideRows, r => Assert.Equal("مستحق", r.Status));
        Assert.All(wideRows, r => Assert.Equal(45m, r.Remaining));
        Assert.Contains(wideRows, r => r.Sequence == 1 && r.CustomerName == "عميل تقسيط" && r.InvoiceNumber.StartsWith("S-"));

        var todayOnly = await sender.Send(new GetInstallmentDueReportQuery(DateTime.Today, DateTime.Today));
        Assert.True(todayOnly.IsSuccess, todayOnly.Error);
        Assert.DoesNotContain(todayOnly.Value!.Items, x => x.PlanId == planId);

        var payFirst = await sender.Send(new RecordInstallmentPaymentCommand(planId, 1, 45m, PaymentMethod.Card));
        Assert.True(payFirst.IsSuccess, payFirst.Error);

        var afterPay = await sender.Send(new GetInstallmentDueReportQuery(DateTime.Today, DateTime.Today.AddMonths(3)));
        var rowsAfter = afterPay.Value!.Items.Where(x => x.PlanId == planId).ToList();
        var row = Assert.Single(rowsAfter);
        Assert.Equal(2, row.Sequence);
        Assert.Equal(45m, row.Remaining);
        Assert.Equal(45m, row.Amount);
    }

    private async Task<(Guid PlanId, Guid SalesInvoiceId)> CreateInstallmentInvoice(
        IServiceScope scope, ISender sender)
    {
        var seq = Interlocked.Increment(ref _invoiceSeq);

        await sender.Send(new OpenShiftCommand(fixture.AdminUserId, OpeningBalance: 0m));

        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, $"CUS-INST-NOTIF-{seq}", "شركة تقسيط", "عميل تقسيط");
        customers.Add(customer);

        var item = Item.Create($"INST-NOTIF-{seq}", "صنف تقسيط", 10m, 100m);
        item.AddUnit(piece.Id, 1, 10m, 100m);
        item.AddStock(warehouse.Id, openingQuantity: 50m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var startDate = DateTime.Today.AddMonths(-1).AddDays(1);
        var sold = await sender.Send(new CreateSalesInvoiceCommand(
            startDate,
            CustomerId: customer.Id,
            WarehouseId: warehouse.Id,
            PaymentType.Installment,
            CashierShiftId: null,
            CreatedByUserId: null,
            PaidAmount: 10m,
            InstallmentCount: 2,
            DownPayment: 10m,
            Notes: "بيع تقسيط للإشعارات",
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, Quantity: 1m, DefaultPrice: 100m, FinalPrice: 100m, DiscountAmount: 0m)]));

        Assert.True(sold.IsSuccess, sold.Error);
        Assert.Equal(90m, sold.Value!.RemainingAmount);

        var planQuery = await sender.Send(new GetInstallmentPlanQuery(SalesInvoiceId: sold.Value.Id));
        Assert.True(planQuery.IsSuccess, planQuery.Error);
        Assert.Equal(2, planQuery.Value!.InstallmentCount);
        // أول قسط = تاريخ الفاتورة + شهر. الحساب من تاريخ الفاتورة نفسه،
        // مش من «النهاردة + يوم»، عشان الاختبار مايبقاش معتمد على يوم تشغيله
        // (آخر الشهر بيزحزح التاريخ شهر كامل).
        Assert.Equal(startDate.Date.AddMonths(1), planQuery.Value.Installments[0].DueDate.Date);

        return (planQuery.Value.Id, sold.Value.Id);
    }
}