using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

public sealed class InstallmentTests
{
    [Fact]
    public void Create_WithNonPositiveAmount_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Installment.Create(Guid.NewGuid(), 1, DateTime.Today, 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => Installment.Create(Guid.NewGuid(), 1, DateTime.Today, -5m));
    }

    [Fact]
    public void RegisterPayment_PartialThenFull_RecordsPaidState()
    {
        var installment = Installment.Create(Guid.NewGuid(), 1, DateTime.Today, 100m);

        installment.RegisterPayment(40m);
        Assert.False(installment.IsPaid);
        Assert.Equal(40m, installment.PaidAmount);
        Assert.Null(installment.PaidAt);

        installment.RegisterPayment(60m);
        Assert.True(installment.IsPaid);
        Assert.NotNull(installment.PaidAt);
    }

    [Fact]
    public void RegisterPayment_Overpaying_ClampsToAmount()
    {
        var installment = Installment.Create(Guid.NewGuid(), 1, DateTime.Today, 100m);

        installment.RegisterPayment(250m);

        Assert.True(installment.IsPaid);
        Assert.Equal(100m, installment.PaidAmount);
    }

    [Fact]
    public void RegisterPayment_OnPaidInstallment_ShouldThrow()
    {
        var installment = Installment.Create(Guid.NewGuid(), 1, DateTime.Today, 100m);
        installment.RegisterPayment(100m);

        Assert.Throws<InvalidOperationException>(() => installment.RegisterPayment(1m));
    }

    [Fact]
    public void RegisterPayment_NonPositive_ShouldThrow()
    {
        var installment = Installment.Create(Guid.NewGuid(), 1, DateTime.Today, 100m);
        Assert.Throws<ArgumentOutOfRangeException>(() => installment.RegisterPayment(0m));
    }
}

public sealed class InstallmentPlanTests
{
    [Fact]
    public void Create_WithCountLessThanOne_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            InstallmentPlan.Create(Guid.NewGuid(), 0, 0m, 100m, DateTime.Today));
    }

    [Fact]
    public void Create_WithNegativeDownPayment_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            InstallmentPlan.Create(Guid.NewGuid(), 4, -10m, 100m, DateTime.Today));
    }

    [Fact]
    public void Create_GeneratesInstallmentsWhoseTotalEqualsFinancedAmount()
    {
        var plan = InstallmentPlan.Create(Guid.NewGuid(), 4, 20m, 100m, DateTime.Today);

        Assert.Equal(4, plan.Installments.Count);
        Assert.Equal(100m, plan.Installments.Sum(i => i.Amount));
        Assert.False(plan.IsCompleted);
    }

    [Fact]
    public void Create_RemainderIsAppliedToLastInstallment()
    {
        var plan = InstallmentPlan.Create(Guid.NewGuid(), 3, 0m, 100m, DateTime.Today);

        Assert.Equal(33.33m, plan.Installments.ElementAt(0).Amount);
        Assert.Equal(33.33m, plan.Installments.ElementAt(1).Amount);
        Assert.Equal(33.34m, plan.Installments.ElementAt(2).Amount);
        Assert.Equal(100m, plan.Installments.Sum(i => i.Amount));
    }

    [Fact]
    public void Create_DueDatesAreMonthlyFromStart()
    {
        var start = new DateTime(2026, 9, 10);
        var plan = InstallmentPlan.Create(Guid.NewGuid(), 3, 0m, 90m, start);

        Assert.Equal(start.AddMonths(1), plan.Installments.ElementAt(0).DueDate);
        Assert.Equal(start.AddMonths(2), plan.Installments.ElementAt(1).DueDate);
        Assert.Equal(start.AddMonths(3), plan.Installments.ElementAt(2).DueDate);
    }

    [Fact]
    public void RegisterInstallmentPayment_UnknownSequence_ShouldThrow()
    {
        var plan = InstallmentPlan.Create(Guid.NewGuid(), 3, 0m, 90m, DateTime.Today);
        Assert.Throws<InvalidOperationException>(() => plan.RegisterInstallmentPayment(9, 30m));
    }

    [Fact]
    public void RegisterInstallmentPayment_AllPaid_CompletesPlan()
    {
        var plan = InstallmentPlan.Create(Guid.NewGuid(), 3, 10m, 90m, DateTime.Today);

        plan.RegisterInstallmentPayment(1, 30m);
        plan.RegisterInstallmentPayment(2, 30m);
        Assert.False(plan.IsCompleted);

        plan.RegisterInstallmentPayment(3, 30m);
        Assert.True(plan.IsCompleted);
    }

    [Fact]
    public void RegisterInstallmentPayment_DuplicateFullPayment_ShouldThrow()
    {
        var plan = InstallmentPlan.Create(Guid.NewGuid(), 2, 0m, 60m, DateTime.Today);
        plan.RegisterInstallmentPayment(1, 30m);

        Assert.Throws<InvalidOperationException>(() => plan.RegisterInstallmentPayment(1, 5m));
        Assert.False(plan.IsCompleted);
    }
}