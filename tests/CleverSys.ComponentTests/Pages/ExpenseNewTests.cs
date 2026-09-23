using Bunit;
using CleverSys.Application.Features.Expenses;
using CleverSys.Application.Features.Lookups;
using CleverSys.Application.Features.Shifts;
using CleverSys.ComponentTests.Support;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class ExpenseNewTests
{
    private static LookupsDto WithExpenseType() =>
        TestData.Lookups(expenseTypes: new() { TestData.Lookup("إيجار", null) });

    private static void Setup(Mock<ISender> sender, Action<Mock<ISender>>? extra = null)
    {
        sender.Returns<GetLookupsQuery, LookupsDto>(WithExpenseType());
        extra?.Invoke(sender);
    }

    [Fact]
    public void ExpenseNew_InitialRender_PopulatesExpenseTypeSelect()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => Setup(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ExpenseNew>();

        var select = cut.Find("select.form-control");
        Assert.Contains("إيجار", select.TextContent);
        Assert.Equal("", select.GetAttribute("value"));
    }

    [Fact]
    public void ExpenseNew_SaveWithoutType_ShowsValidationErrorAndSendsNothing()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => Setup(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ExpenseNew>();

        cut.Find("input[type=number]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "150" });
        cut.Find(".form-actions button").Click();

        Assert.Contains("اختر نوع المصروف.", cut.Find(".form-msg.text-danger").TextContent);
        sender.Verify(m => m.Send(It.IsAny<CreateExpenseCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ExpenseNew_SaveWithZeroAmount_ShowsValidationError()
    {
        var type = WithExpenseType().ExpenseTypes[0];
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => Setup(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ExpenseNew>();

        cut.Find("select.form-control").Change(type.Id.ToString());
        cut.Find(".form-actions button").Click();

        Assert.Contains("قيمة المصروف يجب أن تكون أكبر من صفر.", cut.Find(".form-msg.text-danger").TextContent);
        sender.Verify(m => m.Send(It.IsAny<CreateExpenseCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ExpenseNew_Save_SendsCommandAndNavigatesToExpenses()
    {
        var type = WithExpenseType().ExpenseTypes[0];
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                Setup(s);
                s.Returns<CreateExpenseCommand, ExpenseDto>(TestData.ExpenseDto());
            });
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ExpenseNew>();

        cut.Find("select.form-control").Change(type.Id.ToString());
        cut.Find("input[type=number]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "150" });
        cut.Find("input[placeholder=\"مثال: فاتورة الكهرباء\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "فاتورة الكهرباء" });
        cut.Find("input[placeholder=\"اختياري\"]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "REC-9" });
        cut.Find(".form-actions button").Click();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/expenses", nav.Uri));

        sender.Verify(m => m.Send(It.Is<CreateExpenseCommand>(c =>
            c.ExpenseTypeId == type.Id
            && c.Amount == 150m
            && c.Description == "فاتورة الكهرباء"
            && c.ReceiptNumber == "REC-9"
        && c.CashierShiftId == null
            && c.CreatedByUserId == null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void ExpenseNew_AuthenticatedWithOpenShift_AttachesShiftToCommand()
    {
        var type = WithExpenseType().ExpenseTypes[0];
        var shift = TestData.Shift();
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                Setup(s, s2 => s2.Returns<GetOpenShiftQuery, ShiftDto>(shift));
                s.Returns<CreateExpenseCommand, ExpenseDto>(TestData.ExpenseDto());
            },
            user: u => u.AuthenticateAs(userId: shift.UserId));
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ExpenseNew>();

        cut.Find("select.form-control").Change(type.Id.ToString());
        cut.Find("input[type=number]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "25" });
        cut.Find(".form-actions button").Click();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/expenses", nav.Uri));

        sender.Verify(m => m.Send(It.Is<CreateExpenseCommand>(c =>
                c.CashierShiftId == shift.Id && c.CreatedByUserId == user.Object.UserId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void ExpenseNew_SaveFailure_ShowsServerErrorAndStaysOnPage()
    {
        var type = WithExpenseType().ExpenseTypes[0];
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                Setup(s);
                s.Fails<CreateExpenseCommand, ExpenseDto>("لا توجد وردية مفتوحة.");
            });
        var nav = ctx.Navigation();
        var initial = nav.Uri;
        using var cut = ctx.Render<CleverSys.App.Components.Pages.ExpenseNew>();

        cut.Find("select.form-control").Change(type.Id.ToString());
        cut.Find("input[type=number]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "150" });
        cut.Find(".form-actions button").Click();

        cut.WaitForAssertion(() => Assert.Contains("لا توجد وردية مفتوحة.", cut.Find(".form-msg.text-danger").TextContent));
        Assert.Equal(initial, nav.Uri);
    }
}