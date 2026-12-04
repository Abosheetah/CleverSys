using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Users;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// حماية منطق الأعمال في إدارة الموظفين والصلاحيات.
///
/// هذه الفئة تسدّ فجوة تغطية مقيسة: كانت <c>UpdateUserPermissionsCommandHandler</c>
/// و<c>CreateUserCommandHandler</c> و<c>ListUsersQueryHandler</c> عند 0% تغطية، بينما
/// هي المسار الذي يُمنح منه كل مستخدم ما يستطيع فعله في النظام.
/// </summary>
[Collection("db")]
public sealed class UserPermissionSecurityTests(TestFixture fixture)
{
    private static SystemPermission PermissionsOf(User user) =>
        (SystemPermission)user.PermissionFlags;

    /// <summary>
    /// تصعيد الصلاحيات: كاشير يمنح نفسه الصلاحية الكاملة عبر واجهة إدارة الصلاحيات.
    /// الأمر لا يمرّ عبر <c>UpdateUserCommandHandler</c> (الذي يحرس الأدمن) بل عبر
    /// <c>UpdateUserPermissionsCommandHandler</c> — فإن لم يحمل المعالج حارسه الخاص
    /// صار الطريق مفتوحاً لتصعيد الصلاحيات.
    /// </summary>
    [Fact]
    public async Task Cashier_GrantingSelfAllPermissions_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<User>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();

        var cashier = User.Create(
            $"cashier-self-{Guid.NewGuid():N}"[..24],
            "كاشير تصعيد",
            "hash",
            UserRole.Cashier,
            SystemPermission.QuickSale);
        users.Add(cashier);
        await unitOfWork.SaveChangesAsync();

        // الكاشير يُنفّذ الأمر على حسابه هو
        session.SetSession(cashier.Id, cashier.Username, UserRole.Cashier, (long)SystemPermission.QuickSale);

        var result = await sender.Send(new UpdateUserPermissionsCommand(
            cashier.Id,
            SystemPermission.All));

        var stored = await users.Query().AsNoTracking().FirstAsync(u => u.Id == cashier.Id);
        Assert.Equal((long)SystemPermission.QuickSale, stored.PermissionFlags);

        if (result.IsSuccess)
        {
            Assert.Fail(
                "ثغرة تصعيد صلاحيات: موظف بدور Cashier نجح في منح نفسه SystemPermission.All. " +
                "UpdateUserPermissionsCommandHandler لا يفحص صلاحية المنفّذ إطلاقاً.");
        }
    }

    /// <summary>
    /// تصعيد الصلاحيات: كاشير يمنح موظفاً آخر صلاحية الصلاحيات (Users/Permissions)
    /// ثم يستعمل ذلك الحساب للوصول إلى ما هو محجوب عنه.
    /// </summary>
    [Fact]
    public async Task Cashier_GrantingPermissionsToAnotherUser_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<User>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();

        var cashier = User.Create(
            $"cashier-other-{Guid.NewGuid():N}"[..24],
            "كاشير",
            "hash",
            UserRole.Cashier,
            SystemPermission.QuickSale);
        var target = User.Create(
            $"target-{Guid.NewGuid():N}"[..24],
            "موظف مستهدف",
            "hash",
            UserRole.Viewer,
            SystemPermission.None);
        users.Add(cashier);
        users.Add(target);
        await unitOfWork.SaveChangesAsync();

        session.SetSession(cashier.Id, cashier.Username, UserRole.Cashier, (long)SystemPermission.QuickSale);

        var result = await sender.Send(new UpdateUserPermissionsCommand(
            target.Id,
            SystemPermission.All));

        var stored = await users.Query().AsNoTracking().FirstAsync(u => u.Id == target.Id);
        Assert.Equal((long)SystemPermission.None, stored.PermissionFlags);

        if (result.IsSuccess)
        {
            Assert.Fail(
                "ثغرة تصعيد صلاحيات: موظف بدور Cashier نجح في منح موظف آخر SystemPermission.All.");
        }
    }

    /// <summary>
    /// إعادة تعيين كلمة مرور موظف آخر: مسار جانبي لسرقة الحساب. يُنفَّذ عبر
    /// <c>UpdateUserCommand</c> لأنه يقبل NewPassword، فنتحقق أن غير الأدمن لا يملكه.
    /// </summary>
    [Fact]
    public async Task Cashier_ResettingAnotherUserPassword_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<User>>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();

        var victim = User.Create(
            $"victim-{Guid.NewGuid():N}"[..24],
            "موظف مستهدف",
            hasher.Hash("original-password"),
            UserRole.Manager,
            SystemPermission.All);
        users.Add(victim);
        await unitOfWork.SaveChangesAsync();

        session.SetSession(Guid.NewGuid(), "cashier", UserRole.Cashier, (long)SystemPermission.QuickSale);

        var result = await sender.Send(new UpdateUserCommand(
            victim.Id,
            "موظف مستهدف",
            UserRole.Manager,
            SystemPermission.All,
            true,
            "attacker-password"));

        var stored = await users.Query().AsNoTracking().FirstAsync(u => u.Id == victim.Id);
        Assert.True(hasher.Verify("original-password", stored.PasswordHash!));
        Assert.False(hasher.Verify("attacker-password", stored.PasswordHash!));

        if (result.IsSuccess)
        {
            Assert.Fail("ثغرة استيلاء على حساب: كاشير نجح في إعادة تعيين كلمة مرور موظف آخر.");
        }
    }

    // ── المسارات الشرعية: تثبيت السلوك الصحيح حتى لا يُكسر لاحقاً ──

    [Fact]
    public async Task Admin_GrantingPermissions_UpdatesFlagsAndReturnsDto()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<User>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var employee = User.Create(
            $"emp-{Guid.NewGuid():N}"[..24],
            "موظف عادي",
            "hash",
            UserRole.Cashier,
            SystemPermission.QuickSale);
        users.Add(employee);
        await unitOfWork.SaveChangesAsync();

        // CreateScope يفترض جلسة الأدمن
        var result = await sender.Send(new UpdateUserPermissionsCommand(
            employee.Id,
            SystemPermission.QuickSale | SystemPermission.Sales | SystemPermission.Customers));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(
            SystemPermission.QuickSale | SystemPermission.Sales | SystemPermission.Customers,
            result.Value!.PermissionFlags);

        var stored = await users.Query().AsNoTracking().FirstAsync(u => u.Id == employee.Id);
        Assert.Equal(
            (long)(SystemPermission.QuickSale | SystemPermission.Sales | SystemPermission.Customers),
            stored.PermissionFlags);
    }

    [Fact]
    public async Task UpdatePermissions_ForMissingUser_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new UpdateUserPermissionsCommand(
            Guid.NewGuid(),
            SystemPermission.All));

        Assert.False(result.IsSuccess);
        Assert.Equal("الموظف غير موجود.", result.Error);
    }

    [Fact]
    public async Task UpdatePermissions_ForSoftDeletedUser_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<User>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var deleted = User.Create(
            $"gone-{Guid.NewGuid():N}"[..24],
            "موظف محذوف",
            "hash",
            UserRole.Cashier,
            SystemPermission.QuickSale);
        deleted.SoftDelete();
        users.Add(deleted);
        await unitOfWork.SaveChangesAsync();

        var result = await sender.Send(new UpdateUserPermissionsCommand(
            deleted.Id,
            SystemPermission.All));

        Assert.False(result.IsSuccess);
        Assert.Equal("الموظف غير موجود.", result.Error);
    }

    [Fact]
    public async Task CreateUser_DuplicateUsername_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<User>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var username = $"dup-{Guid.NewGuid():N}"[..24];
        users.Add(User.Create(username, "أول", "hash", UserRole.Cashier, SystemPermission.QuickSale));
        await unitOfWork.SaveChangesAsync();

        var result = await sender.Send(new CreateUserCommand(
            username,
            "ثانٍ",
            "password123",
            UserRole.Cashier,
            SystemPermission.QuickSale,
            true));

        Assert.False(result.IsSuccess);
        Assert.Equal("اسم المستخدم مسجّل مسبقاً.", result.Error);
    }

    [Fact]
    public async Task CreateUser_HashesPasswordAndCreatesInactiveWhenAsked()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<User>>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var username = $"new-{Guid.NewGuid():N}"[..24];
        var result = await sender.Send(new CreateUserCommand(
            $"  {username}  ",
            "  موظف جديد  ",
            "secret-password",
            UserRole.Viewer,
            SystemPermission.Reports,
            false));

        Assert.True(result.IsSuccess, result.Error);

        var stored = await users.Query().AsNoTracking().FirstAsync(u => u.Username == username);
        Assert.Equal("موظف جديد", stored.DisplayName);
        Assert.False(stored.IsActive);
        Assert.NotEqual("secret-password", stored.PasswordHash);
        Assert.True(hasher.Verify("secret-password", stored.PasswordHash!));
        Assert.Equal(SystemPermission.Reports, PermissionsOf(stored));
    }

    [Fact]
    public async Task CreateUser_ThenListUsers_ReturnsTheNewUser()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var username = $"list-{Guid.NewGuid():N}"[..24];
        var created = await sender.Send(new CreateUserCommand(
            username,
            "موظف القائمة",
            "password123",
            UserRole.Cashier,
            SystemPermission.QuickSale,
            true));
        Assert.True(created.IsSuccess, created.Error);

        var listed = await sender.Send(new ListUsersQuery());

        Assert.True(listed.IsSuccess, listed.Error);
        Assert.Contains(listed.Value!, u => u.Username == username && u.DisplayName == "موظف القائمة");
    }

    [Fact]
    public async Task UpdateUser_DisplayRoleAndStatus_ArePersisted()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var users = scope.ServiceProvider.GetRequiredService<IRepository<User>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var employee = User.Create(
            $"upd-{Guid.NewGuid():N}"[..24],
            "قبل التعديل",
            "hash",
            UserRole.Cashier,
            SystemPermission.QuickSale);
        users.Add(employee);
        await unitOfWork.SaveChangesAsync();

        var result = await sender.Send(new UpdateUserCommand(
            employee.Id,
            "  بعد التعديل  ",
            UserRole.Manager,
            SystemPermission.Sales,
            false,
            null));

        Assert.True(result.IsSuccess, result.Error);

        var stored = await users.Query().AsNoTracking().FirstAsync(u => u.Id == employee.Id);
        Assert.Equal("بعد التعديل", stored.DisplayName);
        Assert.Equal(UserRole.Manager, stored.Role);
        Assert.False(stored.IsActive);
        Assert.Equal(SystemPermission.Sales, PermissionsOf(stored));
    }

    [Fact]
    public async Task UpdateUser_ForMissingUser_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new UpdateUserCommand(
            Guid.NewGuid(),
            "غير موجود",
            UserRole.Cashier,
            SystemPermission.None,
            true,
            null));

        Assert.False(result.IsSuccess);
        Assert.Equal("الموظف غير موجود.", result.Error);
    }
}
