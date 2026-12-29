using CleverSys.Domain.Rules;

namespace CleverSys.Domain.Tests;

/// <summary>
/// الحدود المرجعية للسندات: مش حدود منع — كل تعدّي بيرجع رسالة تنبيه، والسند نفسه بيمشي.
/// </summary>
public sealed class VoucherReferenceRulesTests
{
    private static IReadOnlyList<string> Evaluate(
        decimal amount,
        decimal perVoucher = 2000m,
        decimal perEmployee = 1000m,
        decimal perBranch = 10000m,
        decimal employeeToday = 0m,
        decimal branchToday = 0m)
        => VoucherReferenceRules.Evaluate(
            amount, "سند قبض", "RCV-1", "ali", perVoucher, perEmployee, perBranch, employeeToday, branchToday);

    [Fact]
    public void VoucherWithinAllReferences_ReturnsNoMessages()
    {
        var messages = Evaluate(amount: 500m, employeeToday: 500m, branchToday: 500m);

        Assert.Empty(messages);
    }

    [Fact]
    public void VoucherAbovePerVoucherReference_AlertsWithoutBlocking()
    {
        var messages = Evaluate(amount: 2500m, perEmployee: 0m, perBranch: 0m, employeeToday: 2500m, branchToday: 2500m);

        var message = Assert.Single(messages);
        Assert.Contains("RCV-1", message);
        Assert.Contains("الحد المرجعي للسند", message);
    }

    [Fact]
    public void EmployeeDailyTotalAboveReference_AlertsOnce()
    {
        var messages = Evaluate(amount: 400m, employeeToday: 1400m, branchToday: 1400m);

        var message = Assert.Single(messages);
        Assert.Contains("الحد المرجعي اليومي للموظف", message);
    }

    [Fact]
    public void BranchDailyTotalAboveReference_Alerts()
    {
        var messages = Evaluate(amount: 400m, perEmployee: 0m, employeeToday: 400m, branchToday: 12000m);

        var message = Assert.Single(messages);
        Assert.Contains("الحد المرجعي اليومي للفرع", message);
    }

    [Fact]
    public void AllReferencesExceeded_ReturnsThreeMessages()
    {
        var messages = Evaluate(amount: 6000m, employeeToday: 6000m, branchToday: 15000m);

        Assert.Equal(3, messages.Count);
    }

    [Fact]
    public void ZeroReference_DisablesThatCheck()
    {
        var messages = Evaluate(amount: 50000m, perVoucher: 0m, perEmployee: 0m, perBranch: 0m,
            employeeToday: 50000m, branchToday: 50000m);

        Assert.Empty(messages);
    }

    [Fact]
    public void ExactReferenceAmount_DoesNotAlert()
    {
        var messages = Evaluate(amount: 2000m, perEmployee: 2000m, perBranch: 2000m,
            employeeToday: 2000m, branchToday: 2000m);

        Assert.Empty(messages);
    }
}
