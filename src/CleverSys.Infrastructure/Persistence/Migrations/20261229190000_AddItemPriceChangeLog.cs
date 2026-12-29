using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// سجل تغييرات أسعار البيع: كل تعديل بيسجل السعر القديم والجديد ومين عمله وامتى.
/// </summary>
/// <remarks>مكتوبة بإيد، فـ[DbContext] على الكلاس نفسه وإلا EF بتتجاهلها بصمت.</remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261229190000_AddItemPriceChangeLog")]
public partial class AddItemPriceChangeLog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ItemPriceChangeLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OldPrice = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                NewPrice = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                ChangedByUsername = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                ChangedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ChangedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ItemPriceChangeLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_ItemPriceChangeLogs_Items_ItemId",
                    column: x => x.ItemId,
                    principalTable: "Items",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ItemPriceChangeLogs_ItemId_ChangedAt",
            table: "ItemPriceChangeLogs",
            columns: new[] { "ItemId", "ChangedAt" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ItemPriceChangeLogs");
    }
}
