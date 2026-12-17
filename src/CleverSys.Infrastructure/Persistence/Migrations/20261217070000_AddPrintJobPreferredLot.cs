using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// عمود اختياري على مهمة الطباعة: الدفعة التي اختارها المستخدم للملصق.
/// لو فاضي، الملصق يطبع صلاحية أقرب دفعة (FEFO) وقت الطباعة.
/// </summary>
/// <remarks>
/// الهجرة دي مكتوبة بإيد من غير ملف Designer.cs، فـ[DbContext] لازم يتحط على الكلاس نفسه:
/// EF بيتعرف على الهجرات من خلال DbContextAttribute، ولو مش موجود MigrateAsync بتتجاهلها بصمت
/// (وده اللي كان بيخلي الاختبارات تفشل بـInvalid column name 'PreferredLotNumber').
/// </remarks>
[DbContext(typeof(AppDbContext))]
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
