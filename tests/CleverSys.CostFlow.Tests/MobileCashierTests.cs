using System.Reflection;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Application.Common.Behaviors;
using CleverSys.Application.Features.Mobile;
using CleverSys.Application.Features.Reports;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.Shifts;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.CostFlow.Tests;

/// <summary>
/// قواعد الكاشير على الموبايل: صلاحياته من نفس سياسة البرنامج، ولا تكلفة ولا هامش
/// في أي رد، ووردية واحدة مفتوحة لكل مستخدم، والبيع بدون وردية مرفوض بنفس حارس البرنامج.
/// </summary>
public sealed class MobileCashierTests
{
    private sealed class FakeUser(UserRole role, Guid? userId = null, long flags = 0) : ICurrentUser
    {
        public Guid? UserId { get; } = userId ?? Guid.NewGuid();
        public string? Username => "tester";
        public UserRole? Role => role;
        public long PermissionFlags => flags;
        public bool IsAuthenticated => true;
        public bool HasPermission(SystemPermission permission) =>
            SystemPermissionPolicy.HasPermission(role, flags, permission);

        public void SetSession(Guid? id, string? username, UserRole? r = null, long permissionFlags = 0)
        {
        }

        public void Clear()
        {
        }
    }

    private sealed class NoAccountDefaults : IAccountDefaultsService
    {
        public Task<CleverSys.Shared.Result<AccountDefaults>> GetAsync(CancellationToken ct = default) =>
            Task.FromResult(CleverSys.Shared.Result<AccountDefaults>.Failure("لا يوجد حساب خزنة افتراضي."));
    }

    private static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"cashier-{Guid.NewGuid():N}")
            .Options);

    [Fact]
    public void CashierPermissions_CoverTheMobileCashierWork()
    {
        // الكاشير بيدخل الموبايل: نقطة بيع، مبيعات، وورديات — ودي كل اللي محتاجه.
        Assert.True(SystemPermissionPolicy.HasPermission(UserRole.Cashier, 0, SystemPermission.QuickSale));
        Assert.True(SystemPermissionPolicy.HasPermission(UserRole.Cashier, 0, SystemPermission.Sales));
        Assert.True(SystemPermissionPolicy.HasPermission(UserRole.Cashier, 0, SystemPermission.Shifts));
        Assert.True(SystemPermissionPolicy.HasPermission(UserRole.Cashier, 0, SystemPermission.Items));

        // ومش بيشوف تكلفة ولا تقارير — دي للمالك/المدير.
        Assert.False(SystemPermissionPolicy.HasPermission(UserRole.Cashier, 0, SystemPermission.ViewItemCost));
        Assert.False(SystemPermissionPolicy.HasPermission(UserRole.Cashier, 0, SystemPermission.Reports));

        // المدير: كل حاجة ما عدا التكلفة. الأدمن: الكل.
        Assert.False(SystemPermissionPolicy.HasPermission(UserRole.Manager, 0, SystemPermission.ViewItemCost));
        Assert.True(SystemPermissionPolicy.HasPermission(UserRole.Admin, 0, SystemPermission.ViewItemCost));
        Assert.True(SystemPermissionPolicy.HasPermission(UserRole.Manager, 0, SystemPermission.Reports));
    }

    [Fact]
    public void MobileResponses_NeverCarryCostOrMargin()
    {
        var mobileTypes = typeof(GetItemDetailsQuery).Assembly
            .GetTypes()
            .Where(t => t.Namespace == typeof(GetItemDetailsQuery).Namespace)
            .Concat([typeof(DashboardDto), typeof(TopSellerDto)])
            .Where(t => t.IsClass || (t.IsValueType && !t.IsEnum));

        var offenders = new List<string>();
        foreach (var type in mobileTypes)
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var name = property.Name;
                if (name.Contains("Cost", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("Margin", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("Profit", StringComparison.OrdinalIgnoreCase))
                {
                    offenders.Add($"{type.Name}.{name}");
                }
            }
        }

        Assert.True(offenders.Count == 0,
            "ردود الموبايل مبتحملش تكلفة ولا هامش، ولقيت: " + string.Join(", ", offenders));
    }

    [Fact]
    public void ShiftCommands_AreGatedByTheShiftsPermission()
    {
        var open = CommandPermissionMap.Resolve(typeof(OpenShiftCommand));
        var close = CommandPermissionMap.Resolve(typeof(CloseShiftCommand));

        Assert.Equal(GateDecisionKind.Permissions, open.Kind);
        Assert.Contains(SystemPermission.Shifts, open.Permissions);
        Assert.Equal(GateDecisionKind.Permissions, close.Kind);
        Assert.Contains(SystemPermission.Shifts, close.Permissions);
    }

    [Fact]
    public async Task OpenShift_IsRejectedWhenTheSameUserAlreadyHasAnOpenShift()
    {
        // نفس القاعدة اللي في البرنامج: وردية واحدة مفتوحة لكل مستخدم،
        // ففتح وردية تانية من جهاز تاني بيترفض.
        using var context = NewContext();
        var userId = Guid.NewGuid();
        context.Users.Add(User.Create("cashier1", "كاشير ١", "hash"));
        await context.SaveChangesAsync();

        var cashier = await context.Users.AsNoTracking().SingleAsync();
        var handler = NewShiftHandler(context);

        var first = await handler.Handle(new OpenShiftCommand(cashier.Id, 200m), CancellationToken.None);
        Assert.True(first.IsSuccess);
        Assert.Equal(200m, first.Value!.OpeningBalance);

        var second = await handler.Handle(new OpenShiftCommand(cashier.Id, 50m), CancellationToken.None);
        Assert.False(second.IsSuccess);
        Assert.Contains("وردية مفتوحة بالفعل", second.Error);

        Assert.Equal(1, await context.Set<CashierShift>().CountAsync());
        _ = userId;
    }

    [Fact]
    public async Task CloseShift_ReturnsExpectedCountedAndDifference()
    {
        using var context = NewContext();
        context.Users.Add(User.Create("cashier2", "كاشير ٢", "hash"));
        await context.SaveChangesAsync();

        var cashier = await context.Users.AsNoTracking().SingleAsync();
        var handler = NewShiftHandler(context);

        var opened = await handler.Handle(new OpenShiftCommand(cashier.Id, 100m), CancellationToken.None);
        Assert.True(opened.IsSuccess);

        // مفيش قيود مرحّلة ولا حساب خزنة مضبوط: المتوقع = رصيد البداية (100)،
        // والكاشير عدّ 95 يبقى الفرق -5 (عجز).
        var closed = await handler.Handle(
            new CloseShiftCommand(opened.Value!.Id, 95m, "نقص 5 جنيه", DifferenceReason: "عجز ٥ جنيه في الدرج"),
            CancellationToken.None);

        Assert.True(closed.IsSuccess);
        Assert.Equal(100m, closed.Value!.ExpectedCash);
        Assert.Equal(95m, closed.Value.CountedCash);
        Assert.Equal(-5m, closed.Value.Difference);
        Assert.Equal(ShiftStatus.Closed, closed.Value.Status);
    }

    [Fact]
    public async Task SellingWithoutAnOpenShift_IsBlockedByTheExistingGuard()
    {
        using var context = NewContext();
        var cashierId = Guid.NewGuid();
        var user = new FakeUser(UserRole.Cashier, cashierId);

        var handler = new CreateSalesInvoiceCommandHandler(
            new Repository<SalesInvoice>(context),
            new Repository<Item>(context),
            new Repository<CashierShift>(context),
            new UnitOfWork(context),
            numberGenerator: null!,
            currentUser: user,
            postingService: null!,
            accountDefaults: new NoAccountDefaults(),
            fifoCost: null!,
            costLayers: new Repository<InventoryCostLayer>(context));

        var result = await handler.Handle(
            new CreateSalesInvoiceCommand(
                DateTime.Today,
                CustomerId: null,
                WarehouseId: Guid.NewGuid(),
                PaymentType: PaymentType.Cash,
                CashierShiftId: null,
                CreatedByUserId: null,
                PaidAmount: 10m,
                InstallmentCount: null,
                DownPayment: null,
                Notes: null,
                Items: [new SalesLineRequest(Guid.NewGuid(), Guid.NewGuid(), 1m, 10m, 10m, 0m)]),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains("لا توجد وردية مفتوحة", result.Error);
    }

    [Fact]
    public void ShiftOwnership_AdminAndManagerSellOnAnyShift()
    {
        // صاحب المحل والمدير استثناء: بيبيعوا على وردية أي حد.
        var otherCashierId = Guid.NewGuid();
        var foreign = NewShift(otherCashierId, "كاشير ١");

        Assert.True(ShiftOwnershipPolicy.CanUseAnyShift(UserRole.Admin));
        Assert.True(ShiftOwnershipPolicy.CanUseAnyShift(UserRole.Manager));
        Assert.False(ShiftOwnershipPolicy.CanUseAnyShift(UserRole.Cashier));

        Assert.Null(ShiftOwnershipPolicy.ForeignShiftBlockReason(UserRole.Admin, Guid.NewGuid(), [foreign]));
        Assert.Null(ShiftOwnershipPolicy.ForeignShiftBlockReason(UserRole.Manager, Guid.NewGuid(), [foreign]));
    }

    [Fact]
    public void ShiftOwnership_CashierIsBlockedWhenAnotherUserHasAnOpenShift()
    {
        // قاعدة صاحب المحل: الوردية المفتوحة على النظام لازم تكون وردية اللي داخل،
        // والرسالة بتقول اسم صاحب الوردية عشان الكاشير يعرف يعمل إيه.
        var myId = Guid.NewGuid();
        var foreign = NewShift(Guid.NewGuid(), "كاشير ٢");

        var reason = ShiftOwnershipPolicy.ForeignShiftBlockReason(UserRole.Cashier, myId, [foreign]);

        Assert.NotNull(reason);
        Assert.Contains("كاشير ٢", reason);
        Assert.Contains("صاحب الوردية", reason);
    }

    [Fact]
    public void ShiftOwnership_CashierSellsOnHisOwnShiftOnly()
    {
        var myId = Guid.NewGuid();
        var mine = NewShift(myId, "كاشير ١");

        Assert.Null(ShiftOwnershipPolicy.ForeignShiftBlockReason(UserRole.Cashier, myId, [mine]));
        Assert.Null(ShiftOwnershipPolicy.ForeignShiftBlockReason(UserRole.Cashier, myId, []));
        Assert.Null(ShiftOwnershipPolicy.ForeignShiftBlockReason(UserRole.Cashier, myId, null));
    }

    private static ShiftDto NewShift(Guid userId, string cashierName) => new(
        Guid.NewGuid(),
        userId,
        cashierName,
        DateTime.Today.AddHours(9),
        100m,
        null,
        0m,
        null,
        null,
        ShiftStatus.Open,
        null);

    private static ShiftHandlers NewShiftHandler(AppDbContext context) => new(
        new Repository<CashierShift>(context),
        new Repository<SalesInvoice>(context),
        new Repository<SalesReturn>(context),
        new Repository<Expense>(context),
        new Repository<CustomerPayment>(context),
        new Repository<PurchaseInvoice>(context),
        new Repository<PurchaseReturn>(context),
        new Repository<SupplierPayment>(context),
        new Repository<SalesCreditNote>(context),
        new Repository<SalesDebitNote>(context),
        new Repository<JournalEntry>(context),
        new Repository<User>(context),
        new NoAccountDefaults(),
        new UnitOfWork(context),
        new FakeUser(UserRole.Admin));
}
