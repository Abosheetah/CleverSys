using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// «المتوقع» في الوردية لازم يكون رقم الوردية نفسها (افتتاحي + حركتها)،
/// مش رصيد الخزنة الكلي. قبل الإصلاح كان رصيد حساب النقدية، فورديتين بافتتاحي
/// مختلف كانوا بيطلعوا نفس المتوقع، والموظف ما كانش يقدر يطابق ورديته.
/// </summary>
[Collection("db")]
public sealed class ShiftExpectedCashTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, Guid userId, string username, UserRole role)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(userId, username, role, long.MaxValue);
    }

    private static async Task<User> NewUserAsync(IServiceScope scope, string prefix)
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var user = User.Create($"{prefix}-{suffix}", $"{prefix} {suffix}", passwordHash: null, role: UserRole.Cashier);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task Expected_IsShiftScoped_SoTwoShiftsWithDifferentOpeningDiffer()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // ورديتين مفتوحتين في نفس اللحظة، بافتتاحي مختلف — النظام بيسمح بكده (وردية لكل مستخدم).
        var cashierA = await NewUserAsync(scope, "shift-exp-a");
        ActAs(scope, cashierA.Id, cashierA.Username, UserRole.Cashier);
        var openedA = await sender.Send(new OpenShiftCommand(cashierA.Id, OpeningBalance: 100m));
        Assert.True(openedA.IsSuccess, openedA.Error);

        var cashierB = await NewUserAsync(scope, "shift-exp-b");
        ActAs(scope, cashierB.Id, cashierB.Username, UserRole.Cashier);
        var openedB = await sender.Send(new OpenShiftCommand(cashierB.Id, OpeningBalance: 250m));
        Assert.True(openedB.IsSuccess, openedB.Error);

        // إقفال الوردية الأولى بمعدود مطابق لافتتاحيها.
        ActAs(scope, cashierA.Id, cashierA.Username, UserRole.Cashier);
        var closedA = await sender.Send(new CloseShiftCommand(openedA.Value!.Id, CountedCash: 100m));

        Assert.True(closedA.IsSuccess, closedA.Error);

        // المتوقع = رقم الوردية (100)، مش رصيد الخزنة الكلي اللي كان بيطلع نفس الرقم للاتنين.
        Assert.Equal(100m, closedA.Value!.ExpectedCash);
        Assert.Equal(0m, closedA.Value.Difference);

        // والوردية التانية لسه مفتوحة ومتوقعها مختلف — دليل إن الحساب مش رصيد حساب مشترك.
        ActAs(scope, cashierB.Id, cashierB.Username, UserRole.Cashier);
        var handoverB = await sender.Send(new GetShiftHandoverQuery(openedB.Value!.Id));
        Assert.True(handoverB.IsSuccess, handoverB.Error);
        Assert.Equal(250m, handoverB.Value!.ExpectedCash);
    }

    [Fact]
    public async Task CloseSummary_ForFreshShift_ShowsOpeningOnly_NotTreasuryBalance()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var cashier = await NewUserAsync(scope, "shift-summary");
        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);
        var opened = await sender.Send(new OpenShiftCommand(cashier.Id, OpeningBalance: 200m));
        Assert.True(opened.IsSuccess, opened.Error);

        var summary = await sender.Send(new GetShiftCloseSummaryQuery(opened.Value!.Id));

        Assert.True(summary.IsSuccess, summary.Error);

        // محمد (31/12): وردية جديدة بوديعة 200 كانت بتعرض «متوقع» = رصيد الخزنة الكلي (1172)
        // وفرق -972. الصح: وردية لسه ما فيهاش حركة → المتوقع = الوديعة بس.
        Assert.Equal(200m, summary.Value!.ExpectedCash);
        Assert.Equal(0m, summary.Value.InTotal);
        Assert.Equal(0m, summary.Value.OutTotal);
    }

    [Fact]
    public async Task PanelCloseAndHandover_Agree_ForShiftWithCashSale()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();
        var warehouses = scope.ServiceProvider.GetRequiredService<IRepository<Warehouse>>();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();
        var units = scope.ServiceProvider.GetRequiredService<IRepository<UnitOfMeasure>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var cashier = await NewUserAsync(scope, "shift-cash");
        ActAs(scope, cashier.Id, cashier.Username, UserRole.Cashier);

        var opened = await sender.Send(new OpenShiftCommand(cashier.Id, OpeningBalance: 200m));
        Assert.True(opened.IsSuccess, opened.Error);
        var shiftId = opened.Value!.Id;

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var warehouse = await warehouses.Query().FirstAsync(w => w.Code == "MAIN");
        var piece = await units.Query().FirstAsync(u => u.Name == "قطعة");

        var customer = Customer.Create(CustomerType.Retail, $"SC-{suffix}", $"عميل وردية {suffix}", "عميل");
        customers.Add(customer);

        var item = Item.Create($"SCI-{suffix}", $"صنف وردية {suffix}", 10m, 250m);
        item.AddUnit(piece.Id, 1, 10m, 250m);
        item.AddStock(warehouse.Id, openingQuantity: 50m, dangerQuantity: 0m);
        items.Add(item);
        await unitOfWork.SaveChangesAsync();

        var sale = await sender.Send(new CreateSalesInvoiceCommand(
            DateTime.Today,
            CustomerId: customer.Id,
            warehouse.Id,
            PaymentType.Cash,
            CashierShiftId: shiftId,
            CreatedByUserId: cashier.Id,
            PaidAmount: 250m,
            InstallmentCount: null,
            DownPayment: null,
            Notes: "بيع نقدي داخل الوردية",
            Items: [new SalesLineRequest(item.Id, item.Units.First().Id, 1m, 250m, 250m, 0m)]));
        Assert.True(sale.IsSuccess, sale.Error);

        // لوحة تقرير الإقفال
        var panel = await sender.Send(new GetShiftCloseSummaryQuery(shiftId));
        Assert.True(panel.IsSuccess, panel.Error);
        Assert.Equal(200m, panel.Value!.OpeningBalance);
        Assert.Equal(250m, panel.Value.InTotal);
        Assert.Equal(0m, panel.Value.OutTotal);
        Assert.Equal(450m, panel.Value.ExpectedCash);

        // مستند التسليم — نفس الرقم
        var handover = await sender.Send(new GetShiftHandoverQuery(shiftId));
        Assert.True(handover.IsSuccess, handover.Error);
        Assert.Equal(panel.Value.ExpectedCash, handover.Value!.ExpectedCash);

        // الإقفال — نفس الرقم كمان (لو اختلف، الإقفال كان هيرفض ويسأل عن سبب الفرق)
        var closed = await sender.Send(new CloseShiftCommand(shiftId, CountedCash: 450m));
        Assert.True(closed.IsSuccess, closed.Error);
        Assert.Equal(450m, closed.Value!.ExpectedCash);
        Assert.Equal(0m, closed.Value.Difference);
    }
}
