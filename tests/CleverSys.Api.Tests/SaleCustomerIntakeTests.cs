using CleverSys.Api.Endpoints;
using CleverSys.Domain.Enums;

namespace CleverSys.Api.Tests;

/// <summary>
/// فتح ملف عميل آجل من الموبايل: الرقم بيتنضّف قبل البحث (عشان مايتفتحش ملفين لنفس الرقم)،
/// ونوع العميل بيترجع لتجزئة لو التطبيق بعت قيمة غير معروفة.
/// </summary>
public sealed class SaleCustomerIntakeTests
{
    [Theory]
    [InlineData("010 6032 2378", "01060322378")]
    [InlineData("0106-032-2378", "01060322378")]
    [InlineData("+20 106 032 2378", "+201060322378")]
    [InlineData("(0106) 0322378", "01060322378")]
    [InlineData("٠١٠٦٠٣٢٢٣٧٨", "01060322378")]
    [InlineData("۰۱۰۶۰۳۲۲۳۷۸", "01060322378")]
    public void Mobile_is_cleaned_before_searching(string raw, string expected)
    {
        Assert.Equal(expected, SaleCustomerIntake.NormalizeMobile(raw));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("---")]
    [InlineData("+")]
    public void Empty_or_non_numeric_mobile_means_no_search(string? raw)
    {
        Assert.Null(SaleCustomerIntake.NormalizeMobile(raw));
    }

    [Theory]
    [InlineData("wholesale", CustomerType.Wholesale)]
    [InlineData("Retail", CustomerType.Retail)]
    [InlineData(" Company ", CustomerType.Company)]
    [InlineData("distributor", CustomerType.Distributor)]
    public void Customer_type_is_read_from_the_app_value(string raw, CustomerType expected)
    {
        Assert.Equal(expected, SaleCustomerIntake.ParseType(raw));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("vip")]
    [InlineData("99")]
    public void Unknown_customer_type_falls_back_to_retail(string? raw)
    {
        Assert.Equal(CustomerType.Retail, SaleCustomerIntake.ParseType(raw));
    }
}
