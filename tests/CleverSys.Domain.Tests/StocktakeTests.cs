using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Tests;

/// <summary>
/// الجرد الأعمى: العدّ بيسجل رصيد النظام وقت العد، وإعادة العد بتغيّر المعدود بس،
/// والجلسة مايتقفلش غير لما تتسلّم للمالك، والفرق بيظهر في البنود.
/// </summary>
public sealed class StocktakeTests
{
    private static StocktakeSession Session() =>
        StocktakeSession.Create("STK-00001", Guid.NewGuid());

    [Fact]
    public void Counting_records_the_system_quantity_at_count_time()
    {
        var session = Session();
        var itemId = Guid.NewGuid();

        var line = session.RecordCount(itemId, systemQuantity: 12m, countedQuantity: 10m);

        Assert.Equal(12m, line.SystemQuantity);
        Assert.Equal(10m, line.CountedQuantity);
        Assert.Equal(-2m, line.Variance);
        Assert.True(session.HasVariance);
        Assert.Single(session.Lines);
    }

    [Fact]
    public void Recounting_the_same_item_updates_the_counted_quantity_only()
    {
        var session = Session();
        var itemId = Guid.NewGuid();

        session.RecordCount(itemId, 12m, 10m);
        var line = session.RecordCount(itemId, 999m, 12m);

        Assert.Single(session.Lines);
        Assert.Equal(12m, line.SystemQuantity);
        Assert.Equal(12m, line.CountedQuantity);
        Assert.Equal(0m, line.Variance);
        Assert.False(session.HasVariance);
    }

    [Fact]
    public void A_session_without_lines_cannot_be_submitted()
    {
        var session = Session();

        var error = Assert.Throws<InvalidOperationException>(() => session.Submit());
        Assert.Contains("من غير أي صنف", error.Message);
        Assert.Equal(StocktakeStatus.Counting, session.Status);
    }

    [Fact]
    public void Submitting_moves_the_session_to_owner_approval_and_stops_counting()
    {
        var session = Session();
        session.RecordCount(Guid.NewGuid(), 5m, 4m);

        session.Submit();

        Assert.Equal(StocktakeStatus.PendingApproval, session.Status);
        Assert.NotNull(session.SubmittedAt);
        Assert.Throws<InvalidOperationException>(() => session.RecordCount(Guid.NewGuid(), 1m, 1m));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1.00001)]
    public void Counted_quantity_must_be_non_negative_and_four_decimals(decimal counted)
    {
        var session = Session();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => session.RecordCount(Guid.NewGuid(), 5m, counted));
    }

    [Fact]
    public void Approving_without_a_reason_is_refused_when_there_is_a_variance()
    {
        var session = Session();
        session.RecordCount(Guid.NewGuid(), 10m, 7m);
        session.Submit();

        var error = Assert.Throws<InvalidOperationException>(() => session.Approve(Guid.NewGuid(), "  "));
        Assert.Contains("سبب الاعتماد إلزامي", error.Message);
        Assert.Equal(StocktakeStatus.PendingApproval, session.Status);
    }

    [Fact]
    public void Owner_can_approve_a_clean_count_without_a_reason()
    {
        var session = Session();
        session.RecordCount(Guid.NewGuid(), 10m, 10m);
        session.Submit();

        var ownerId = Guid.NewGuid();
        session.Approve(ownerId, null);

        Assert.Equal(StocktakeStatus.Approved, session.Status);
        Assert.Equal(ownerId, session.ApprovedByUserId);
        Assert.NotNull(session.ApprovedAt);
        Assert.Null(session.ApprovalReason);
    }

    [Fact]
    public void Approval_keeps_the_written_reason_with_a_variance()
    {
        var session = Session();
        session.RecordCount(Guid.NewGuid(), 10m, 8m);
        session.Submit();

        session.Approve(Guid.NewGuid(), "  كسر أثناء الترتيب  ");

        Assert.Equal("كسر أثناء الترتيب", session.ApprovalReason);
        Assert.Equal(StocktakeStatus.Approved, session.Status);
    }

    [Fact]
    public void Cannot_approve_a_session_that_was_not_submitted()
    {
        var session = Session();
        session.RecordCount(Guid.NewGuid(), 5m, 5m);

        Assert.Throws<InvalidOperationException>(() => session.Approve(Guid.NewGuid(), null));
    }
}
