using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

/// <summary>
/// إقفال الوردية في الدومين: الفرق لازم يكون له سبب، والسبب والمعدود بيتسجلوا زي ما هم،
/// والإقفال الإجباري بيتسجل باسم اللي قفلها.
/// </summary>
public sealed class CashierShiftCloseTests
{
    private static CashierShift OpenShift() => CashierShift.Open(Guid.NewGuid(), openingBalance: 100m);

    [Fact]
    public void Close_WithoutDifference_DoesNotNeedReason()
    {
        var shift = OpenShift();

        shift.Close(expectedCash: 100m, countedCash: 100m);

        Assert.Equal(0m, shift.Difference);
        Assert.Null(shift.DifferenceReason);
        Assert.Equal(ShiftStatus.Closed, shift.Status);
    }

    [Fact]
    public void Close_WithDifference_WithoutReason_Throws()
    {
        var shift = OpenShift();

        var error = Assert.Throws<InvalidOperationException>(() => shift.Close(expectedCash: 100m, countedCash: 90m));

        Assert.Contains("سبب الفرق", error.Message);
        Assert.Equal(ShiftStatus.Open, shift.Status);
    }

    [Fact]
    public void Close_WithDifference_AndReason_StoresReasonAndDifference()
    {
        var shift = OpenShift();

        shift.Close(expectedCash: 100m, countedCash: 90m, differenceReason: "  عجز في التحصيل  ");

        Assert.Equal(-10m, shift.Difference);
        Assert.Equal("عجز في التحصيل", shift.DifferenceReason);
        Assert.Equal(ShiftStatus.Closed, shift.Status);
    }

    [Fact]
    public void Close_ForcedByOwner_RecordsWhoClosedIt()
    {
        var shift = OpenShift();

        shift.Close(expectedCash: 100m, countedCash: 120m, differenceReason: "زيادة في الدرج", forceClosedBy: "admin");

        Assert.Equal(20m, shift.Difference);
        Assert.Equal("admin", shift.ForceClosedBy);
    }

    [Fact]
    public void Close_Twice_Throws()
    {
        var shift = OpenShift();
        shift.Close(expectedCash: 100m, countedCash: 100m);

        Assert.Throws<InvalidOperationException>(() => shift.Close(expectedCash: 100m, countedCash: 100m));
    }
}
