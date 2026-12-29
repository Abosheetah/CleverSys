using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// سعر الجملة للوحدة: سعرين لكل وحدة (تجزئة وجملة)، ونوع العميل هو اللي بيحدد السعر.
/// </summary>
/// <remarks>مكتوبة بإيد، فـ[DbContext] على الكلاس نفسه وإلا EF بتتجاهلها بصمت.</remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261229200000_AddItemUnitWholesalePrice")]
public partial class AddItemUnitWholesalePrice : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "WholesalePrice",
            table: "ItemUnits",
            type: "decimal(19,4)",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "WholesalePrice", table: "ItemUnits");
    }
}
