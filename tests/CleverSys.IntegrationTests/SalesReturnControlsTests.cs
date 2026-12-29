using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Sales;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// ضوابط المرتجع: سبب إلزامي، قاعدة الأسبوع (موافقة صاحب المحل)،
/// واختيار الرد كاش أو رصيد على حساب العميل.
/// </summary>
[Collection("db")]
public sealed class SalesReturnControlsTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, Guid userId, string username, UserRole role)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(userId, username, role, long.MaxValue);
    }

    [Fact]
    public async Task Return_WithoutReason_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var invoice = await db.SalesInvoices.AsNoTracking().FirstOrDefaultAsync(i => i.Status == InvoiceStatus.Posted);
        if (invoice is null)
        {
            return; // مفيش فاتورة مرحّلة في قاعدة الاختبار — الاختبار مش بيقدر يمشي.
        }

        ActAs(scope, Guid.NewGuid(), "return-no-reason", UserRole.Manager);

        var result = await sender.Send(new CreateSalesReturnCommand(
            invoice.Id, null, null, [new SalesReturnLineRequest(Guid.NewGuid(), 1m)], Reason: null));

        Assert.False(result.IsSuccess);
        Assert.Contains("سبب", result.Error);
    }

    [Fact]
    public async Task Return_OnOldInvoice_IsRejectedForNonOwner()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // فاتورة أقدم من أسبوع — بنعدّل التاريخ مباشرة في قاعدة الاختبار.
        var invoice = await db.SalesInvoices.FirstOrDefaultAsync(i => i.Status == InvoiceStatus.Posted);
        if (invoice is null)
        {
            return;
        }

        var original = invoice.InvoiceDate;
        db.Entry(invoice).Property(i => i.InvoiceDate).CurrentValue = DateTime.Today.AddDays(-30);
        await db.SaveChangesAsync();

        try
        {
            ActAs(scope, Guid.NewGuid(), "return-old-manager", UserRole.Manager);

            var result = await sender.Send(new CreateSalesReturnCommand(
                invoice.Id, null, null, [new SalesReturnLineRequest(Guid.NewGuid(), 1m)], Reason: "بضاعة تالفة"));

            Assert.False(result.IsSuccess);
            Assert.Contains("موافقة صاحب المحل", result.Error);
        }
        finally
        {
            db.Entry(invoice).Property(i => i.InvoiceDate).CurrentValue = original;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Return_ForUnknownInvoice_Fails()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ActAs(scope, Guid.NewGuid(), "return-missing", UserRole.Manager);

        var result = await sender.Send(new CreateSalesReturnCommand(
            Guid.NewGuid(), null, null, [new SalesReturnLineRequest(Guid.NewGuid(), 1m)], Reason: "مرتجع"));

        Assert.False(result.IsSuccess);
        Assert.Contains("الفاتورة", result.Error);
    }

    [Fact]
    public void SalesReturn_ReasonIsStoredAndTrimmed()
    {
        var salesReturn = SalesReturn.Create(
            "SR-1", Guid.NewGuid(), Guid.NewGuid(), null, PaymentType.Cash, null, DateTime.Now);

        salesReturn.SetReason("  بضاعة تالفة  ");

        Assert.Equal("بضاعة تالفة", salesReturn.ReturnReason);
    }

    [Fact]
    public void SalesReturn_EmptyReason_IsRejected()
    {
        var salesReturn = SalesReturn.Create(
            "SR-2", Guid.NewGuid(), Guid.NewGuid(), null, PaymentType.Cash, null, DateTime.Now);

        Assert.Throws<ArgumentException>(() => salesReturn.SetReason("   "));
    }
}
