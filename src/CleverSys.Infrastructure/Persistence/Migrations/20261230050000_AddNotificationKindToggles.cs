using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// إعدادات الإشعارات لكل نوع: كل نوع يتوقف لوحده من غير ما يوقف الباقي.
/// </summary>
/// <remarks>مكتوبة بإيد، فـ[DbContext] على الكلاس نفسه وإلا EF بتتجاهلها بصمت.</remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261230050000_AddNotificationKindToggles")]
public partial class AddNotificationKindToggles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "InstallmentDueEnabled",
            table: "NotificationSettings",
            type: "bit",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<bool>(
            name: "VoucherOverReferenceEnabled",
            table: "NotificationSettings",
            type: "bit",
            nullable: false,
            defaultValue: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "InstallmentDueEnabled", table: "NotificationSettings");
        migrationBuilder.DropColumn(name: "VoucherOverReferenceEnabled", table: "NotificationSettings");
    }
}
