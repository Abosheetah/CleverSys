using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Customers;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

[Collection("db")]
public sealed class CustomerCreationRoleTests(TestFixture fixture)
{
    /// <summary>
    /// تحقيق بلاغ المستخدم: «تسجيل عميل جديد بمستخدم غير مدير النظام يرمي
    /// "حدث خطأ غير متوقع"». ينفّذ الأمر المُرسَل من شاشة عميل جديد بنفس خط
    /// الأنابيب الكامل (Validation + Gate + تدقيق + أحداث نطاق) بجلسة كاشير —
    /// إن رمى استثناءً كان هذا السبب، وإلا فالانهيار خارج المعالج (عرض/تنقّل).
    /// </summary>
    [Fact]
    public async Task CreateCustomer_AsCashier_DoesNotThrow()
    {
        using var scope = fixture.CreateScope();
        var session =
            (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(Guid.NewGuid(), "cashier", UserRole.Cashier, (long)SystemPermission.All);

        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreateCustomerCommand(
            CustomerType.Retail,
            "C-ROLE-1",
            "شركة تجربة",
            "ضحى",
            null,
            new ContactDto(null, null, "01000000000", null),
            OpeningBalance: 0m,
            CreditLimit: 500m,
            CurrencyId: null,
            AreaId: null));

        Assert.True(result.IsSuccess, result.Error);
    }

    /// <summary>
    /// انحدار: كان الفهرس الفريد على كود العميل عالميًا عبر Parties كلها، فإذا سبق
    /// تسجيل مورّد بكود ما تعذّر تسجيل عميل بنفس الكود (Msg 2601) رغم أن التطبيق
    /// يفرض تفرد الكود لكل نوع. بعد الإصلاح ينجح فبراير (مورّد/عميل) بذات الكود
    /// بينما يرفض تكرار الكود داخل نوع العملاء نفسه بخطأ عمل نظيف.
    /// </summary>
    [Fact]
    public async Task CreateCustomer_WithCodeEqualToExistingSupplierCode_Succeeds()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var suppliers = scope.ServiceProvider.GetRequiredService<IRepository<Supplier>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var supplier = Supplier.Create(SupplierType.Local, "SHARED-1", "مورد مستخدم كود مشترك", "مورد");
        suppliers.Add(supplier);
        await unitOfWork.SaveChangesAsync();

        var first = await sender.Send(new CreateCustomerCommand(
            CustomerType.Retail,
            "SHARED-1",
            "شركة نفس كود المورد",
            "عميل أول",
            null,
            new ContactDto(null, null, null, null),
            0m,
            0m,
            null,
            null));

        Assert.True(first.IsSuccess, first.Error);

        var second = await sender.Send(new CreateCustomerCommand(
            CustomerType.Retail,
            "SHARED-1",
            "شركة نفس كود المورد مرة أخرى",
            "عميل ثان",
            null,
            new ContactDto(null, null, null, null),
            0m,
            0m,
            null,
            null));

        Assert.False(second.IsSuccess);
        Assert.Equal("كود العميل مسجّل مسبقاً.", second.Error);
    }
}