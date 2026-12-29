using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// حدود السندات المرجعية: السند مفتوح (مفيش منع)، والحدود دي بتنبّه المالك والمدير
/// لما سند يتعدّاها — لكل سند، وللموظف في اليوم، وللفرع في اليوم.
/// </summary>
/// <remarks>مكتوبة بإيد، فـ[DbContext] على الكلاس نفسه وإلا EF بتتجاهلها بصمت.</remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261229163000_AddVoucherReferenceLimits")]
public partial class AddVoucherReferenceLimits : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "VoucherPerVoucherReference",
            table: "NotificationSettings",
            type: "decimal(19,4)",
            nullable: false,
            defaultValue: 2000m);

        migrationBuilder.AddColumn<decimal>(
            name: "VoucherPerEmployeeDailyReference",
            table: "NotificationSettings",
            type: "decimal(19,4)",
            nullable: false,
            defaultValue: 1000m);

        migrationBuilder.AddColumn<decimal>(
            name: "VoucherPerBranchDailyReference",
            table: "NotificationSettings",
            type: "decimal(19,4)",
            nullable: false,
            defaultValue: 10000m);

        migrationBuilder.AddColumn<bool>(
            name: "VoucherAlertEnabled",
            table: "NotificationSettings",
            type: "bit",
            nullable: false,
            defaultValue: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "VoucherPerVoucherReference", table: "NotificationSettings");
        migrationBuilder.DropColumn(name: "VoucherPerEmployeeDailyReference", table: "NotificationSettings");
        migrationBuilder.DropColumn(name: "VoucherPerBranchDailyReference", table: "NotificationSettings");
        migrationBuilder.DropColumn(name: "VoucherAlertEnabled", table: "NotificationSettings");
    }
}
