using CleverSys.Application.Abstractions;
using CleverSys.Application.Features.Expenses;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.IntegrationTests;

/// <summary>
/// مصروف الكاشير من الموبايل: ٥٠٠ جنيه للسجل الواحد — فوق كده مرفوض،
/// وصاحب المحل والمدير من غير حد.
/// </summary>
[Collection("db")]
public sealed class ExpenseCashierLimitTests(TestFixture fixture)
{
    private static void ActAs(IServiceScope scope, Guid userId, string username, UserRole role)
    {
        var session = (SessionCurrentUser)scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        session.SetSession(userId, username, role, long.MaxValue);
    }

    private static async Task<Guid> ExpenseTypeIdAsync(IServiceScope scope)
    {
        var types = scope.ServiceProvider.GetRequiredService<IRepository<ExpenseType>>();
        return await types.Query().AsNoTracking().Select(t => t.Id).FirstAsync();
    }

    [Fact]
    public async Task Cashier_AboveFiveHundred_IsRejected()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var typeId = await ExpenseTypeIdAsync(scope);

        ActAs(scope, Guid.NewGuid(), "cashier-limit", UserRole.Cashier);

        var result = await sender.Send(new CreateExpenseCommand(
            typeId, DateTime.Today, 600m, "مصروف كبير", null, null, null));

        Assert.False(result.IsSuccess);
        Assert.Contains("500", result.Error);
    }

    [Fact]
    public async Task Cashier_AtFiveHundred_IsAccepted()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var typeId = await ExpenseTypeIdAsync(scope);

        ActAs(scope, Guid.NewGuid(), "cashier-limit-ok", UserRole.Cashier);

        var result = await sender.Send(new CreateExpenseCommand(
            typeId, DateTime.Today, 500m, "مصروف على الحد", null, null, null));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(500m, result.Value!.Amount);
    }

    [Fact]
    public async Task Manager_AboveFiveHundred_IsAccepted()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var typeId = await ExpenseTypeIdAsync(scope);

        ActAs(scope, Guid.NewGuid(), "manager-limit", UserRole.Manager);

        var result = await sender.Send(new CreateExpenseCommand(
            typeId, DateTime.Today, 900m, "مصروف مدير", null, null, null));

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(900m, result.Value!.Amount);
    }

    [Fact]
    public async Task ReceiptImage_AttachesToExpense()
    {
        using var scope = fixture.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var expenses = scope.ServiceProvider.GetRequiredService<IRepository<Expense>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var typeId = await ExpenseTypeIdAsync(scope);

        ActAs(scope, Guid.NewGuid(), "cashier-receipt", UserRole.Cashier);

        var created = await sender.Send(new CreateExpenseCommand(
            typeId, DateTime.Today, 120m, "مصروف بصورة", null, null, null));
        Assert.True(created.IsSuccess, created.Error);

        var expense = await expenses.Query().FirstAsync(e => e.Id == created.Value!.Id);
        expense.AttachReceipt("receipt-file.jpg", "image/jpeg");
        await unitOfWork.SaveChangesAsync();

        var saved = await expenses.Query().AsNoTracking().FirstAsync(e => e.Id == expense.Id);
        Assert.Equal("receipt-file.jpg", saved.ReceiptImagePath);
        Assert.Equal("image/jpeg", saved.ReceiptImageContentType);
    }
}
