using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// سبب المرتجع: مفيش مرتجع من غير سبب مكتوب (قرار الخطة).
/// </summary>
/// <remarks>مكتوبة بإيد، فـ[DbContext] على الكلاس نفسه وإلا EF بتتجاهلها بصمت.</remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261229210000_AddSalesReturnReason")]
public partial class AddSalesReturnReason : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ReturnReason",
            table: "SalesReturns",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ReturnReason", table: "SalesReturns");
    }
}
