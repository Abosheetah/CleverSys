using Bunit;
using CleverSys.Application.Features.Accounts;
using CleverSys.ComponentTests.Support;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class AccountNewTests
{
    private static List<AccountListItemDto> Setup(
        Mock<ISender> sender,
        Action<Mock<ISender>>? extra = null)
    {
        var accounts = new List<AccountListItemDto>
        {
            TestData.Account(name: "خزينة", code: "1000"),
            TestData.Account(name: "رأس المال", code: "2000"),
        };
        sender.Returns<ListAccountsQuery, List<AccountListItemDto>>(accounts);
        extra?.Invoke(sender);
        return accounts;
    }

    [Fact]
    public void AccountNew_InitialRender_StartsWithTwoLinesAndAccountsSelect()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => Setup(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.AccountNew>();

        Assert.Equal(2, cut.FindAll(".entry-line").Count);
        Assert.Contains("1000 — خزينة", cut.Find(".entry-line select").TextContent);

        cut.FindAll(".btn-outline")[0].Click();
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".entry-line").Count));

        cut.Find(".btn-icon-remove").Click();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".entry-line").Count));
    }

    [Fact]
    public void AccountNew_SaveWithoutParties_ShowsValidationErrorAndSendsNothing()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => Setup(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.AccountNew>();

        cut.Find(".form-actions .btn-primary").Click();

        Assert.Contains("القيد يجب أن يحتوي على طرفين على الأقل.", cut.Find(".form-msg.text-danger").TextContent);
        sender.Verify(m => m.Send(It.IsAny<CreateJournalEntryCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void AccountNew_UnbalancedLines_DisablesSaveButton()
    {
        List<AccountListItemDto> accounts = null!;
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => accounts = Setup(s));
        using var cut = ctx.Render<CleverSys.App.Components.Pages.AccountNew>();

        cut.FindAll(".entry-line")[0].QuerySelector("select.form-control")!.Change(accounts[0].Id.ToString());
        cut.FindAll(".entry-line input")[0].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "100" });
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".form-actions .btn-primary").GetAttribute("disabled")));

        sender.Verify(m => m.Send(It.IsAny<CreateJournalEntryCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void AccountNew_BalancedSave_SendsCommandAndNavigatesToAccounts()
    {
        List<AccountListItemDto> accounts = null!;
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => accounts = Setup(s, s2 => s2.Returns<CreateJournalEntryCommand, CreateJournalEntryResult>(TestData.JournalEntryResult())));
        var nav = ctx.Navigation();
        using var cut = ctx.Render<CleverSys.App.Components.Pages.AccountNew>();

        cut.FindAll(".entry-line")[0].QuerySelector("select.form-control")!.Change(accounts[0].Id.ToString());
        cut.FindAll(".entry-line input")[0].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "100" });
        cut.FindAll(".entry-line")[1].QuerySelector("select.form-control")!.Change(accounts[1].Id.ToString());
        cut.FindAll(".entry-line input")[3].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "100" });

        cut.WaitForAssertion(() => Assert.Null(cut.Find(".form-actions .btn-primary").GetAttribute("disabled")));
        cut.Find(".form-actions .btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/accounts", nav.Uri));

        sender.Verify(m => m.Send(It.Is<CreateJournalEntryCommand>(c =>
            c.Description == null
            && c.Lines.Count == 2
            && c.Lines[0].AccountId == accounts[0].Id
            && c.Lines[0].Debit == 100m
            && c.Lines[0].Credit == 0m
            && c.Lines[1].AccountId == accounts[1].Id
            && c.Lines[1].Debit == 0m
            && c.Lines[1].Credit == 100m), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void AccountNew_SaveFailure_ShowsServerErrorAndStaysOnPage()
    {
        List<AccountListItemDto> accounts = null!;
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => accounts = Setup(s, s2 => s2.Fails<CreateJournalEntryCommand, CreateJournalEntryResult>("حساب غير صالح.")));
        var nav = ctx.Navigation();
        var initial = nav.Uri;
        using var cut = ctx.Render<CleverSys.App.Components.Pages.AccountNew>();

        cut.FindAll(".entry-line")[0].QuerySelector("select.form-control")!.Change(accounts[0].Id.ToString());
        cut.FindAll(".entry-line input")[0].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "100" });
        cut.FindAll(".entry-line")[1].QuerySelector("select.form-control")!.Change(accounts[1].Id.ToString());
        cut.FindAll(".entry-line input")[3].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "100" });

        cut.WaitForAssertion(() => Assert.Null(cut.Find(".form-actions .btn-primary").GetAttribute("disabled")));
        cut.Find(".form-actions .btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("حساب غير صالح.", cut.Find(".form-msg.text-danger").TextContent));
        Assert.Equal(initial, nav.Uri);
    }
}