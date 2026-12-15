using Bunit;
using CleverSys.Application.Features.CompanyProfile;
using CleverSys.ComponentTests.Support;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;
using Moq;

namespace CleverSys.ComponentTests.Pages;

public class CompanyProfileSettingsTests
{
    private static IRenderedComponent<CleverSys.App.Components.Pages.CompanyProfileSettings> Render(
        BunitContext ctx,
        Action<Mock<ISender>>? sender = null)
    {
        var cut = ctx.Render<CleverSys.App.Components.Pages.CompanyProfileSettings>();
        return cut;
    }

    private static void DefaultSetup(Mock<ISender> sender, CompanyProfileDto? profile = null, params BranchDto[] branches) =>
        sender.Returns<GetCompanyProfileQuery, CompanyProfileBundleDto>(
            TestData.CompanyProfileBundle(profile ?? TestData.CompanyProfile(), branches));

    [Fact]
    public async Task Profile_Loading_ShowsLoadingCard()
    {
        var gate = new TaskCompletionSource<Result<CompanyProfileBundleDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Setup(m => m.Send(It.IsAny<GetCompanyProfileQuery>(), It.IsAny<CancellationToken>()))
                          .Returns(gate.Task));
        using var cut = Render(ctx);

        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Contains("جارِ التحميل…", cut.Find(".empty-card").TextContent);

        gate.SetResult(Result<CompanyProfileBundleDto>.Success(TestData.CompanyProfileBundle()));
        for (var pass = 0; pass < 3; pass++)
        {
            await cut.InvokeAsync(() => Task.CompletedTask);
        }

        Assert.Equal(5, cut.FindAll(".form-row-card").Count);
    }

    [Fact]
    public void Profile_LoadFailure_ShowsError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => s.Fails<GetCompanyProfileQuery, CompanyProfileBundleDto>("تعذر تحميل بيانات الشركة."));
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Contains("تعذر تحميل بيانات الشركة.", cut.Find(".alert-error").TextContent));
    }

    [Fact]
    public void Profile_RendersCompanyFields_WithContactAndPrintDefaults()
    {
        var profile = TestData.CompanyProfile(
            name: "مؤسسة المستقبل",
            taxReg: "555-123-999",
            trigger: PrintTrigger.AutoPrint,
            templateType: ReceiptTemplateType.Thermal80,
            copies: 3);
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => DefaultSetup(s, profile));
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll(".form-row-card").Count));

        var basic = cut.FindAll(".form-row-card")[0];
        Assert.Contains("البيانات الأساسية", basic.TextContent);
        Assert.Equal("مؤسسة المستقبل", basic.QuerySelectorAll("input[placeholder='اسم الشركة']")[0].GetAttribute("value"));
        Assert.Equal("555-123-999", basic.QuerySelectorAll("input")[0].GetAttribute("value"));
        Assert.Equal("CR-001", basic.QuerySelectorAll("input")[1].GetAttribute("value"));
        Assert.Equal("IC-77", basic.QuerySelectorAll("input")[4].GetAttribute("value"));

        var contact = cut.FindAll(".form-row-card")[1];
        Assert.Contains("التواصل والعنوان", contact.TextContent);
        Assert.Equal("شارع النصر", contact.QuerySelectorAll("input")[0].GetAttribute("value"));
        Assert.Equal("0233333333", contact.QuerySelectorAll("input")[2].GetAttribute("value"));

        var printing = cut.FindAll(".form-row-card")[3];
        Assert.Contains("افتراضيات الطباعة", printing.TextContent);
        Assert.Equal("3", printing.QuerySelector("input[type=number]")!.GetAttribute("value"));
    }

    [Fact]
    public void Profile_EmptyName_RendersEditableEmptyRow()
    {
        var profile = TestData.CompanyProfile(name: "شركة النور", taxReg: null);
        var (ctx, sender, _) = ComponentTestFactory.Create(sender: s => DefaultSetup(s, profile));
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll(".form-row-card").Count));
        var basic = cut.FindAll(".form-row-card")[0];
        Assert.Contains("أسماء الشركة", basic.TextContent);
        Assert.NotEmpty(basic.QuerySelectorAll("input[placeholder='اسم الشركة']"));
    }

    [Fact]
    public void Profile_SaveProfile_SendsCommandShowsSuccessAndReloads()
    {
        var profile = TestData.CompanyProfile(
            name: "شركة النور",
            taxReg: "123-456-789",
            trigger: PrintTrigger.PromptBeforePrint,
            templateType: ReceiptTemplateType.Thermal58,
            copies: 1);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                DefaultSetup(s, profile);
                s.Returns<UpdateCompanyProfileCommand, CompanyProfileDto>(profile);
            });
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll(".form-row-card").Count));

        cut.FindAll(".form-row-card")[0].QuerySelectorAll("input")[0].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "999-888-777" });

        cut.FindAll(".form-row-card")[3].QuerySelectorAll("select")[0].Change(((int)PrintTrigger.AutoPrint).ToString());
        cut.FindAll(".form-row-card")[3].QuerySelectorAll("select")[1].Change(((int)ReceiptTemplateType.Thermal80).ToString());

        cut.FindAll(".form-row-card")[3].QuerySelector(".form-actions .btn-primary")!.Click();

        cut.WaitForAssertion(() => Assert.Contains("تم حفظ بيانات الشركة.",
            cut.FindAll(".form-row-card")[3].QuerySelector(".form-actions .form-msg")!.TextContent));

        sender.Verify(m => m.Send(It.Is<UpdateCompanyProfileCommand>(c =>
            c.PrimaryLanguage == "ar"
            && c.TaxRegistrationNumber == "999-888-777"
            && c.Names.Any(n => n.Text == "شركة النور")
            && c.PrintDefaults.DefaultPrintTrigger == PrintTrigger.AutoPrint
            && c.PrintDefaults.DefaultTemplateType == ReceiptTemplateType.Thermal80
            && c.PrintDefaults.DefaultCopies == 1), It.IsAny<CancellationToken>()), Times.Once);
        sender.Verify(m => m.Send(It.Is<GetCompanyProfileQuery>(_ => true), It.IsAny<CancellationToken>()), Times.AtLeast(2));
    }

    [Fact]
    public void Profile_SaveProfileFailure_ShowsServerError()
    {
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                DefaultSetup(s);
                s.Fails<UpdateCompanyProfileCommand, CompanyProfileDto>("عدد النسخ بين 1 و 5.");
            });
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll(".form-row-card").Count));
        cut.FindAll(".form-row-card")[3].QuerySelector(".form-actions .btn-primary")!.Click();

        cut.WaitForAssertion(() => Assert.Contains("عدد النسخ بين 1 و 5.",
            cut.FindAll(".form-row-card")[3].QuerySelector(".form-actions .form-msg")!.TextContent));
    }

    [Fact]
    public void Profile_AddBranch_SendsCreateCommandAndAppendsBranch()
    {
        var newBranch = TestData.Branch(code: "BR02", name: "فرع الجيزة");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                DefaultSetup(s);
                s.Returns<CreateBranchCommand, BranchDto>(newBranch);
            });
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll(".form-row-card").Count));
        var branchesCard = cut.FindAll(".form-row-card")[4];
        Assert.Equal("0 فرع", branchesCard.QuerySelector(".badge-info")!.TextContent.Trim());

        branchesCard.QuerySelectorAll("input")[0].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "BR02" });
        branchesCard = cut.FindAll(".form-row-card")[4];
        branchesCard.QuerySelectorAll("input")[1].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "فرع الجيزة" });
        branchesCard = cut.FindAll(".form-row-card")[4];
        branchesCard.QuerySelectorAll("input")[2].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "777-111" });

        branchesCard.QuerySelectorAll(".form-actions .btn-primary")[0].Click();

        cut.WaitForAssertion(() => Assert.Contains("تم إضافة الفرع.", cut.FindAll(".form-row-card")[4].TextContent));
        cut.WaitForAssertion(() => Assert.Contains("BR02 — فرع الجيزة", cut.FindAll(".form-row-card")[4].TextContent));

        sender.Verify(m => m.Send(It.Is<CreateBranchCommand>(c =>
            c.Code == "BR02" && c.Name == "فرع الجيزة" && c.TaxRegistrationNumber == "777-111"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Profile_SaveBranch_SendsUpdateCommand()
    {
        var branch = TestData.Branch(code: "BR01", name: "فرع المهندسين");
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s =>
            {
                DefaultSetup(s, TestData.CompanyProfile(), branch);
                s.Returns<UpdateBranchCommand, BranchDto>(branch);
            });
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll(".form-row-card").Count));

        cut.FindAll(".form-row-card")[4].QuerySelector(".ticket-line")!.QuerySelectorAll("input")[0].TriggerEvent("oninput", new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "فرع العجوزة" });

        cut.FindAll(".form-row-card")[4].QuerySelector(".ticket-line")!.QuerySelector(".form-actions .btn-primary")!.Click();

        cut.WaitForAssertion(() => Assert.Contains("تم حفظ الفرع.",
            cut.FindAll(".form-row-card")[4].QuerySelector(".ticket-line .form-msg")!.TextContent));
        sender.Verify(m => m.Send(It.Is<UpdateBranchCommand>(c =>
            c.Id == branch.Id
            && c.Name == "فرع العجوزة"
            && c.HeaderOverrides.Any(h => h.Text == branch.HeaderOverrides[0].Text)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Profile_WithBranches_RendersBranchCountAndActiveBadge()
    {
        var inactive = TestData.Branch(code: "BR09", name: "فرع مغلق", active: false);
        var (ctx, sender, _) = ComponentTestFactory.Create(
            sender: s => DefaultSetup(s, TestData.CompanyProfile(), inactive));
        using var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal("1 فرع", cut.FindAll(".form-row-card")[4].QuerySelector(".badge-info")!.TextContent.Trim()));
        Assert.Contains("غير نشط", cut.FindAll(".form-row-card")[4].TextContent);
    }
}
