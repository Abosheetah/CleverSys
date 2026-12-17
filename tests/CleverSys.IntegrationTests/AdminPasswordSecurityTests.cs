using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Auth;
using CleverSys.Application.Features.Users;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class AdminPasswordSecurityTests(TestFixture fixture)
{
    [Fact]
    public async Task ChangeAdminPassword_AsNonAdmin_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(fixture.AdminUserId, "manager", UserRole.Manager, (long)SystemPermission.All);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new ChangeAdminPasswordCommand("123", "new-password"));

        Assert.False(result.IsSuccess);
        Assert.Equal("تغيير كلمة المرور متاح للأدمن فقط.", result.Error);
    }

    [Fact]
    public async Task UpdateUser_AsNonAdmin_CannotChangeAdminPassword()
    {
        using var scope = fixture.CreateScope();
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(fixture.AdminUserId, "manager", UserRole.Manager, (long)SystemPermission.All);
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new UpdateUserCommand(
            fixture.AdminUserId,
            "مدير النظام",
            UserRole.Admin,
            SystemPermission.All,
            true,
            "new-password"));

        Assert.False(result.IsSuccess);
        // الحارس الأشمل (إدارة الموظفين للأدمن فقط) يعترض قبل فحص حساب الأدمن تحديداً،
        // فالنتيجة نفسها — منع غير الأدمن — مع رسالة أدق عن سبب المنع.
        Assert.Equal("إدارة الموظفين متاحة للأدمن فقط.", result.Error);
    }

    [Fact]
    public async Task ChangeAdminPassword_AsAdmin_UpdatesHash()
    {
        using var scope = fixture.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var admin = await context.Users.SingleAsync(u => u.Id == fixture.AdminUserId);
        var originalHash = admin.PasswordHash;

        // الأدمن بقى بيتزرع من غير باسورد افتراضي (passwordHash: null)،
        // فبنحط باسورد معروف قبل الاختبار بدل ما نفترض "123".
        const string currentPassword = "current-password";

        try
        {
            admin.SetPasswordHash(hasher.Hash(currentPassword));
            await context.SaveChangesAsync();

            var result = await sender.Send(new ChangeAdminPasswordCommand(currentPassword, "new-password"));

            Assert.True(result.IsSuccess, result.Error);
            Assert.True(hasher.Verify("new-password", admin.PasswordHash!));
            Assert.False(hasher.Verify(currentPassword, admin.PasswordHash!));
        }
        finally
        {
            admin.SetPasswordHash(originalHash);
            await context.SaveChangesAsync();
        }
    }
}
