using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// الاستلام الجزئي لتحويل المخزون: كل بند بيحتفظ بالكمية اللي وصلت فعلاً،
/// والتحويل مايتقفلش «مستلم» غير لما كل بنوده تتستلم.
/// </summary>
/// <remarks>مكتوبة بإيد، فـ[DbContext] على الكلاس نفسه وإلا EF بتتجاهلها بصمت.</remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261230014500_AddStockTransferReceivedQuantity")]
public partial class AddStockTransferReceivedQuantity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "ReceivedQuantity",
            table: "StockTransferLines",
            type: "decimal(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddCheckConstraint(
            name: "CK_StockTransferLines_Received",
            table: "StockTransferLines",
            sql: "[ReceivedQuantity] >= 0 AND [ReceivedQuantity] <= [Quantity]");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_StockTransferLines_Received",
            table: "StockTransferLines");

        migrationBuilder.DropColumn(name: "ReceivedQuantity", table: "StockTransferLines");
    }
}
