using CleverSys.Domain.Entities;

namespace CleverSys.Domain.Tests;

/// <summary>
/// حالات حدية لقيد اليومية العامة (GL): قيود متعددة الأطراف،
/// تراكم كسور عشرية صغيرة، قيم نقدية قرب الحد الأقصى لـ decimal،
/// وإعادة الترحيل بعد الفك.
/// </summary>
public sealed class GlPostingEdgeCaseTests
{
    /// <summary>قيد بثلاثة أطراف: مدين 100 مقسوم دائن 60/40 — يجب أن يبقى متزناً.</summary>
    [Fact]
    public void ThreeLegEntry_DebitSplitAcrossTwoCredits_IsBalanced()
    {
        var entry = JournalEntry.Create("JE-TRI", DateTime.Today);

        entry.AddLine(Guid.NewGuid(), 100m, 0m, "نقدية");
        entry.AddLine(Guid.NewGuid(), 0m, 60m, "خصوم");
        entry.AddLine(Guid.NewGuid(), 0m, 40m, "إيرادات");

        Assert.Equal(100m, entry.DebitTotal);
        Assert.Equal(100m, entry.CreditTotal);
        Assert.True(entry.IsBalanced);
        entry.Post();
        Assert.True(entry.IsPosted);
    }

    /// <summary>فرق سنت واحد فقط يجعل القيد غير متزن ويمنع الترحيل.</summary>
    [Fact]
    public void ThreeLegEntry_OffByOneCent_IsRejectedOnPost()
    {
        var entry = JournalEntry.Create("JE-OFF", DateTime.Today);

        entry.AddLine(Guid.NewGuid(), 100m, 0m);
        entry.AddLine(Guid.NewGuid(), 0m, 60m);
        entry.AddLine(Guid.NewGuid(), 0m, 39.99m);

        Assert.Equal(0.01m, entry.DebitTotal - entry.CreditTotal);
        Assert.False(entry.IsBalanced);
        Assert.Throws<InvalidOperationException>(() => entry.Post());
        Assert.False(entry.IsPosted);
    }

    /// <summary>
    /// تراكم 10,000 سطر بقيمة 0.01 — باستخدام decimal لا يوجد أي انحراف
    /// ناتج عن أرقام النقطة العائمة (float/double).
    /// </summary>
    [Fact]
    public void TenThousandFractionalLines_TotalIsExactlyOneHundred()
    {
        var entry = JournalEntry.Create("JE-FRAC", DateTime.Today);

        for (var i = 0; i < 10_000; i++)
        {
            entry.AddLine(Guid.NewGuid(), 0.01m, 0m);
        }

        entry.AddLine(Guid.NewGuid(), 0m, 100m);

        Assert.Equal(100m, entry.DebitTotal);
        Assert.Equal(100m, entry.CreditTotal);
        Assert.True(entry.IsBalanced);
    }

    /// <summary>قيم قرب Decimal.MaxValue/2 على طرف واحد — لا فيض ولا فقدان دقة.</summary>
    [Fact]
    public void ExtremeValues_NearDecimalMax_SumsWithoutOverflow()
    {
        const decimal halfMax = decimal.MaxValue / 2m;
        var entry = JournalEntry.Create("JE-MAX", DateTime.Today);

        entry.AddLine(Guid.NewGuid(), halfMax, 0m);
        entry.AddLine(Guid.NewGuid(), 0m, halfMax);

        Assert.Equal(halfMax, entry.DebitTotal);
        Assert.Equal(halfMax, entry.CreditTotal);
        Assert.True(entry.IsBalanced);
        entry.Post();
        Assert.True(entry.IsPosted);
    }

    /// <summary>سطر بمدين دائن معاً في نفس الطرف مرفوض — مبدأ الطرف الواحد.</summary>
    [Fact]
    public void Line_WithBothDebitAndCredit_IsRejected()
    {
        var entry = JournalEntry.Create("JE-BOTH", DateTime.Today);

        Assert.Throws<InvalidOperationException>(() => entry.AddLine(Guid.NewGuid(), 10m, 5m));
    }

    /// <summary>قيم سالبة في أي طرف مرفوض حتى لو كانت السنة صحيحة.</summary>
    [Fact]
    public void NegativeLine_IsRejected()
    {
        var entry = JournalEntry.Create("JE-NEG", DateTime.Today);

        Assert.Throws<ArgumentOutOfRangeException>(() => entry.AddLine(Guid.NewGuid(), -1m, 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => entry.AddLine(Guid.NewGuid(), 0m, -1m));
    }

    /// <summary>بعد الترحيل والفك، يمكن إعادة الترحيل مرة أخرى بمواعيد محدثة.</summary>
    [Fact]
    public void Unpost_ThenRepost_Succeeds()
    {
        var entry = JournalEntry.Create("JE-RE", DateTime.Today);
        entry.AddLine(Guid.NewGuid(), 50m, 0m);
        entry.AddLine(Guid.NewGuid(), 0m, 50m);

        entry.Post();
        var firstPostedAt = entry.PostedAt;

        entry.Unpost();
        Assert.Null(entry.PostedAt);

        entry.Post();
        Assert.True(entry.IsPosted);
        Assert.NotNull(entry.PostedAt);
        Assert.True(entry.PostedAt >= firstPostedAt);
    }

    /// <summary>
    /// GOLDEN — العقد الحالي يسمح بنداء Post() مرتين بدون خطأ.
    /// منع الازدواج يتم على مستوى المستند المصدر (SourceId) وليس على مستوى القيد؛
    /// انظر docs/qa/test-strategy.md §الملاحظات (Known Findings).
    /// </summary>
    [Fact]
    public void Post_SubmittedTwice_IsIdempotentUnderCurrentContract()
    {
        var entry = JournalEntry.Create("JE-DBL", DateTime.Today);
        entry.AddLine(Guid.NewGuid(), 100m, 0m);
        entry.AddLine(Guid.NewGuid(), 0m, 100m);

        entry.Post();
        entry.Post();

        Assert.True(entry.IsPosted);
        Assert.NotNull(entry.PostedAt);
    }

    /// <summary>قيد بدون أرقام على الإطلاق لا يمكن ترحيله (لا أطراف في القائمة).</summary>
    [Fact]
    public void Post_WithNoLines_IsRejected()
    {
        var entry = JournalEntry.Create("JE-EMPTY", DateTime.Today);

        Assert.Throws<InvalidOperationException>(() => entry.Post());
    }
}