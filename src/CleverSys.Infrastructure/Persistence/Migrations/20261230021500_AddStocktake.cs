using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// جلسات الجرد الأعمى: رأس الجلسة (مخزن/حالة/اعتماد المالك بسبب) وبنودها
/// (رصيد النظام وقت العد + الكمية المعدودة). الجرد مايلمسش المخزون غير بعد الاعتماد.
/// </summary>
/// <remarks>مكتوبة بإيد، فـ[DbContext] على الكلاس نفسه وإلا EF بتتجاهلها بصمت.</remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261230021500_AddStocktake")]
public partial class AddStocktake : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StocktakeSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                WarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ApprovalReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StocktakeSessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_StocktakeSessions_Warehouses_WarehouseId",
                    column: x => x.WarehouseId,
                    principalTable: "Warehouses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StocktakeLines",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StocktakeSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SystemQuantity = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                CountedQuantity = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StocktakeLines", x => x.Id);
                table.CheckConstraint("CK_StocktakeLines_Counted", "[CountedQuantity] >= 0");
                table.ForeignKey(
                    name: "FK_StocktakeLines_Items_ItemId",
                    column: x => x.ItemId,
                    principalTable: "Items",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StocktakeLines_StocktakeSessions_StocktakeSessionId",
                    column: x => x.StocktakeSessionId,
                    principalTable: "StocktakeSessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StocktakeLines_ItemId",
            table: "StocktakeLines",
            column: "ItemId");

        migrationBuilder.CreateIndex(
            name: "IX_StocktakeLines_StocktakeSessionId_ItemId",
            table: "StocktakeLines",
            columns: new[] { "StocktakeSessionId", "ItemId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StocktakeSessions_Number",
            table: "StocktakeSessions",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StocktakeSessions_WarehouseId",
            table: "StocktakeSessions",
            column: "WarehouseId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "StocktakeLines");
        migrationBuilder.DropTable(name: "StocktakeSessions");
    }
}
