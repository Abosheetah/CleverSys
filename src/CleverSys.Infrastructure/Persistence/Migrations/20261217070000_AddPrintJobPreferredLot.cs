using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// عمود اختياري على مهمة الطباعة: الدفعة التي اختارها المستخدم للملصق.
/// لو فاضي، الملصق يطبع صلاحية أقرب دفعة (FEFO) وقت الطباعة.
/// </summary>
[Migration("20261217070000_AddPrintJobPreferredLot")]
public partial class AddPrintJobPreferredLot : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PreferredLotNumber",
            table: "PrintJobs",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PreferredLotNumber",
            table: "PrintJobs");
    }
}
