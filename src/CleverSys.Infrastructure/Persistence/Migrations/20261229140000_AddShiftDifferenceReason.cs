using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// إقفال الوردية: سبب الفرق إلزامي لما المعدود يختلف عن المتوقع، ومين قفلها إجباريًا.
/// </summary>
/// <remarks>مكتوبة بإيد، فـ[DbContext] على الكلاس نفسه وإلا EF بتتجاهلها بصمت.</remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261229140000_AddShiftDifferenceReason")]
public partial class AddShiftDifferenceReason : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DifferenceReason",
            table: "CashierShifts",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ForceClosedBy",
            table: "CashierShifts",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "DifferenceReason", table: "CashierShifts");
        migrationBuilder.DropColumn(name: "ForceClosedBy", table: "CashierShifts");
    }
}
