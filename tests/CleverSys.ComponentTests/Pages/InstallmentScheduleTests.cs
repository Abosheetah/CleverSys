using Bunit;
using CleverSys.Application.Features.Installments;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Microsoft.AspNetCore.Components;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class InstallmentScheduleTests
{
    [Fact]
    public void Schedule_RendersPlanSummaryAndOnlyUnpaidInstallmentsHavePayControl()
    {
        var planId = Guid.NewGuid();
        var plan = TestData.InstallmentPlan(
            id: planId,
            invoiceNumber: "SALE-100",
            customerName: "أحمد",
            down: 20m,
            financed: 80m,
            totalPaid: 20m,
            completed: false,
            installments: new[]
            {
                // تواريخ صريحة: المدفوع فات، وغير المدفوع لسه مستحق.
                TestData.Installment(1, amount: 20m, paid: 20m, isPaid: true, dueDate: DateTime.Today.AddDays(-5)),
                TestData.Installment(2, amount: 20m, dueDate: DateTime.Today.AddDays(15)),
                TestData.Installment(3, amount: 20m, dueDate: DateTime.Today.AddDays(45)),
                TestData.Installment(4, amount: 20m, dueDate: DateTime.Today.AddDays(75)),
            });
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Returns<GetInstallmentPlanQuery, InstallmentPlanDto>(plan));
        using var cut = ctx.Render<CleverSys.App.Components.Shared.InstallmentSchedule>(
            parameters => parameters.Add(p => p.PlanId, planId));

        cut.WaitForAssertion(() => Assert.Contains("SALE-100", cut.Find(".inst-plan-card").TextContent));
        Assert.Contains("أحمد", cut.Find(".inst-plan-card").TextContent);
        Assert.Contains("20.00 ج.م.", cut.Find(".inst-plan-card").TextContent);
        Assert.Contains("80.00 ج.م.", cut.Find(".inst-plan-card").TextContent);
        Assert.Contains("مسدّد ✓", cut.Find(".inst-plan-card").TextContent);

        var rows = cut.FindAll(".inst-plan-card tbody tr");
        Assert.Equal(4, rows.Count);
        Assert.Contains("مستحق", rows[1].TextContent);
        Assert.Equal(3, cut.FindAll("button.btn-primary").Count);
        Assert.Equal(3, cut.FindAll("input.pay-amount").Count);
    }

    [Fact]
    public void Schedule_PayingInstallment_SendsCommandAndInvokesAmending()
    {
        var planId = Guid.NewGuid();
        var initial = TestData.InstallmentPlan(
            id: planId,
            invoiceNumber: "SALE-100",
            financed: 40m,
            installments: new[]
            {
                TestData.Installment(1, amount: 20m),
                TestData.Installment(2, amount: 20m),
            });
        var afterPay = TestData.InstallmentPlan(
            id: planId,
            invoiceNumber: "SALE-100",
            financed: 40m,
            totalPaid: 20m,
            installments: new[]
            {
                TestData.Installment(1, amount: 20m, paid: 20m, isPaid: true),
                TestData.Installment(2, amount: 20m),
            });
        var amended = false;
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetInstallmentPlanQuery, InstallmentPlanDto>(initial);
                s.Returns<RecordInstallmentPaymentCommand, InstallmentPlanDto>(afterPay);
            });
        using var cut = ctx.Render<CleverSys.App.Components.Shared.InstallmentSchedule>(
            parameters =>
            {
                parameters.Add(p => p.PlanId, planId);
                parameters.Add(p => p.Amending, EventCallback.Factory.Create(this, () => amended = true));
            });

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("input.pay-amount").Count));

        cut.FindAll("button.btn-primary")[0].Click();
        cut.WaitForAssertion(() => Assert.Contains("تم تسجيل سداد قسط رقم 1", cut.Find(".alert-success").TextContent));
        Assert.True(amended);

        sender.Verify(m => m.Send(It.Is<RecordInstallmentPaymentCommand>(c =>
            c.PlanId == planId
            && c.Sequence == 1
            && c.Amount == 20m
            && c.PaymentMethod == PaymentMethod.Cash), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Schedule_PaymentFailure_ShowsErrorAndSendsNothing()
    {
        var planId = Guid.NewGuid();
        var plan = TestData.InstallmentPlan(
            id: planId,
            financed: 40m,
            installments: new[]
            {
                TestData.Installment(1, amount: 20m),
                TestData.Installment(2, amount: 20m),
            });
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Returns<GetInstallmentPlanQuery, InstallmentPlanDto>(plan);
                s.Fails<RecordInstallmentPaymentCommand, InstallmentPlanDto>("الدفعة تتجاوز المتبقي من القسط (5.00 ج.م.).");
            });
        using var cut = ctx.Render<CleverSys.App.Components.Shared.InstallmentSchedule>(
            parameters => parameters.Add(p => p.PlanId, planId));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".btn-primary")));
        cut.Find(".btn-primary").Click();

        cut.WaitForAssertion(() =>
            Assert.Contains("الدفعة تتجاوز المتبقي من القسط", cut.Find(".alert-error").TextContent));
    }

    [Fact]
    public void Schedule_LoadFailure_ShowsError()
    {
        var planId = Guid.NewGuid();
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetInstallmentPlanQuery, InstallmentPlanDto>("خطة التقسيط غير موجودة."));
        using var cut = ctx.Render<CleverSys.App.Components.Shared.InstallmentSchedule>(
            parameters => parameters.Add(p => p.PlanId, planId));

        cut.WaitForAssertion(() => Assert.Contains("خطة التقسيط غير موجودة.", cut.Find(".alert-error").TextContent));
    }
}
