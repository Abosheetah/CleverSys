using Bunit;
using CleverSys.Application.Features.Shifts;
using CleverSys.Application.Features.Treasury;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class ShiftsTests
{
    private static void SetupShifts(Mock<ISender> sender, ShiftDto? active, params ShiftDto[] history)
    {
        sender
            .Returns<GetOpenShiftQuery, ShiftDto>(active ?? null!)
            .Returns<ListShiftsQuery, PagedResult<ShiftDto>>(TestData.PageOf(history.ToList()));

        if (active is not null)
        {
            sender.Returns<GetShiftCloseSummaryQuery, ShiftCloseSummaryDto>(new ShiftCloseSummaryDto(
                active.Id,
                active.CashierName,
                active.OpenedAt,
                active.OpeningBalance,
                active.ExpectedCash,
                active.ExpectedCash,
                0m,
                new List<TreasuryMovementRowDto>()));
        }
    }

    [Fact]
    public void Shifts_NotAuthenticated_ShowsLoginRequired()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Shifts>();

        Assert.Contains("يجب تسجيل الدخول أولاً لإدارة الورديات.", cut.Find(".alert-error").TextContent);
        sender.Verify(m => m.Send(It.IsAny<GetOpenShiftQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Shifts_NoActiveShift_ShowsOpenFormAndEmptyHistory()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => SetupShifts(s, null),
            user: u => u.AuthenticateAs());
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Shifts>();

        Assert.Contains("فتح وردية جديدة", cut.Find(".form-row-card").TextContent);
        Assert.Contains("لا توجد وردية مفتوحة", cut.Find(".row-head").TextContent);
        Assert.Equal("فتح الوردية", cut.Find(".form-actions button").TextContent);
        Assert.Equal("0 وردية مسجلة.", cut.FindAll(".row-desc")[1].TextContent);
        Assert.Contains("لا توجد ورديات مسجلة حتى الآن.", cut.Find("tbody").TextContent);
    }

    [Fact]
    public void Shifts_ActiveShift_ShowsKPIsAndHistoryRow()
    {
        var active = TestData.Shift(opening: 500m, expected: 760m);
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => SetupShifts(s, active, active),
            user: u => u.AuthenticateAs(userId: active.UserId, username: active.CashierName));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Shifts>();

        Assert.Contains("الوردية المفتوحة", cut.Find(".row-title").TextContent);
        Assert.Equal("مفتوحة", cut.Find(".badge-ok").TextContent);

        var kpis = cut.FindAll(".kpi-box");
        Assert.Contains("500.00", kpis[0].TextContent);
        Assert.Contains("760.00", kpis[1].TextContent);
        // المعدود بقى يبدأ فاضي بدل ما يتلقّم بالافتتاحي — الموظف لازم يكتبه بنفسه
        Assert.True(string.IsNullOrEmpty(cut.Find("input[type=number]").GetAttribute("value")),
            "خانة النقدية المعدودة لازم تبدأ فاضية");

        var row = cut.Find("tbody tr");
        Assert.Contains(active.CashierName, row.TextContent);
        Assert.Equal("مفتوحة", row.QuerySelector(".badge-ok")!.TextContent);
    }

    [Fact]
    public void Shifts_OpenShift_SendsCommandAndShowsSuccessMessage()
    {
        var uid = Guid.NewGuid();
        ShiftDto? openShift = null;
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                s.Setup(m => m.Send(It.IsAny<GetOpenShiftQuery>(), It.IsAny<CancellationToken>()))
                 .Returns(() => Task.FromResult(Result<ShiftDto>.Success(openShift)));
                s.Returns<ListShiftsQuery, PagedResult<ShiftDto>>(TestData.PageOf(new List<ShiftDto>()));
                s.Returns<OpenShiftCommand, ShiftDto>(TestData.Shift(userId: uid));
            },
            user: u => u.AuthenticateAs(userId: uid));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Shifts>();

        cut.Find("input[type=number]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "200" });
        cut.Find(".form-actions button").Click();

        cut.WaitForAssertion(() => Assert.Contains("فتحت الوردية بنجاح — يمكنك البيع الآن.", cut.Find(".form-msg").TextContent));

        sender.Verify(m => m.Send(It.Is<OpenShiftCommand>(c =>
            c.UserId == uid && c.OpeningBalance == 200m), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Shifts_OpenShiftFailure_ShowsError()
    {
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                SetupShifts(s, null);
                s.Fails<OpenShiftCommand, ShiftDto>("لا يمكن فتح وردية جديدة قبل إغلاق الحالية.");
            },
            user: u => u.AuthenticateAs());
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Shifts>();

        cut.Find("input[type=number]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "100" });
        cut.Find(".form-actions button").Click();

        cut.WaitForAssertion(() =>
        {
            var msg = cut.Find(".form-msg");
            Assert.Contains("لا يمكن فتح وردية جديدة قبل إغلاق الحالية.", msg.TextContent);
            Assert.Contains("text-danger", msg.GetAttribute("class"));
        });
    }

    [Fact]
    public void Shifts_CloseShiftMatched_SendsCommandAndShowsSuccess()
    {
        var active = TestData.Shift(opening: 500m, expected: 500m);
        var uid = active.UserId;
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                SetupShifts(s, active, active);
                s.Returns<CloseShiftCommand, ShiftDto>(
                    TestData.Shift(id: active.Id, userId: uid, status: ShiftStatus.Closed,
                        opening: 500m, expected: 500m, counted: 500m, difference: 0m));
            },
            user: u => u.AuthenticateAs(userId: uid, username: active.CashierName));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Shifts>();

        cut.Find("input[type=number]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "500" });
        cut.Find(".btn-danger").Click();

        cut.WaitForAssertion(() => Assert.Contains("أُقفلت الوردية — المبلغ المسلّم للموظف التالي: 500.00 (الفرق 0).", cut.Find(".form-msg").TextContent));
        sender.Verify(m => m.Send(It.Is<CloseShiftCommand>(c =>
            c.ShiftId == active.Id && c.CountedCash == 500m && c.Notes == ""), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Shifts_CloseShiftWithDifference_ShowsSurplusMessage()
    {
        var active = TestData.Shift(opening: 500m, expected: 500m);
        var uid = active.UserId;
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                SetupShifts(s, active, active);
                s.Returns<CloseShiftCommand, ShiftDto>(
                    TestData.Shift(id: active.Id, userId: uid, status: ShiftStatus.Closed,
                        opening: 500m, expected: 500m, counted: 510m, difference: 10m));
            },
            user: u => u.AuthenticateAs(userId: uid, username: active.CashierName));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Shifts>();

        cut.Find("input[type=number]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "510" });
        cut.Find(".btn-danger").Click();

        cut.WaitForAssertion(() =>
        {
            var msg = cut.Find(".form-msg").TextContent;
            Assert.Contains("زيادة", msg);
            Assert.Contains("10.00", msg);
        });
        sender.Verify(m => m.Send(It.Is<CloseShiftCommand>(c => c.CountedCash == 510m), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Shifts_CloseShiftFailure_ShowsError()
    {
        var active = TestData.Shift(opening: 500m, expected: 500m);
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s =>
            {
                SetupShifts(s, active, active);
                s.Fails<CloseShiftCommand, ShiftDto>("المتوقع أكبر من الفعلي — تحقق من النقدية.");
            },
            user: u => u.AuthenticateAs(userId: active.UserId, username: active.CashierName));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Shifts>();

        cut.Find("input[type=number]").TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "400" });
        cut.Find(".btn-danger").Click();

        cut.WaitForAssertion(() => Assert.Contains("المتوقع أكبر من الفعلي — تحقق من النقدية.", cut.Find(".form-msg").TextContent));
    }

    [Fact]
    public void Shifts_CloseShiftWithoutCountedCash_IsRejectedBeforeSending()
    {
        var active = TestData.Shift(opening: 500m, expected: 500m);
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => SetupShifts(s, active, active),
            user: u => u.AuthenticateAs(userId: active.UserId, username: active.CashierName));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Shifts>();

        cut.Find(".btn-danger").Click();

        cut.WaitForAssertion(() =>
        {
            var msg = cut.Find(".form-msg");
            Assert.Contains("اكتب النقدية المعدودة الأول", msg.TextContent);
            Assert.Contains("text-danger", msg.GetAttribute("class"));
        });

        // ولا أمر إقفال بيتبعت خالص من غير رقم
        sender.Verify(m => m.Send(It.IsAny<CloseShiftCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Shifts_HistoryRow_WithZeroCounted_ShowsNoCountBadge()
    {
        var active = TestData.Shift(opening: 500m, expected: 500m);
        var closedWithoutCount = TestData.Shift(userId: active.UserId, status: ShiftStatus.Closed,
            opening: 500m, expected: 500m, counted: 0m, difference: -500m);
        var (ctx, sender, user) = ComponentTestFactory.Create(
            sender: s => SetupShifts(s, active, closedWithoutCount),
            user: u => u.AuthenticateAs(userId: active.UserId, username: active.CashierName));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.Shifts>();

        var row = cut.Find("tbody tr");
        Assert.Contains("بدون عدّ", row.TextContent);
    }
}
