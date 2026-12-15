using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInventoryLotTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ExpiryDate",
                table: "InventoryCostLayers",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LotNumber",
                table: "InventoryCostLayers",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ProductionDate",
                table: "InventoryCostLayers",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExpiryDate",
                table: "PurchaseInvoiceItems",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LotNumber",
                table: "PurchaseInvoiceItems",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ProductionDate",
                table: "PurchaseInvoiceItems",
                type: "date",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCostLayers_ItemId_WarehouseId_ExpiryDate",
                table: "InventoryCostLayers",
                columns: new[] { "ItemId", "WarehouseId", "ExpiryDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_InventoryCostLayers_ItemId_WarehouseId_ExpiryDate",
                table: "InventoryCostLayers");

            migrationBuilder.DropColumn(
                name: "ExpiryDate",
                table: "InventoryCostLayers");

            migrationBuilder.DropColumn(
                name: "LotNumber",
                table: "InventoryCostLayers");

            migrationBuilder.DropColumn(
                name: "ProductionDate",
                table: "InventoryCostLayers");

            migrationBuilder.DropColumn(
                name: "ExpiryDate",
                table: "PurchaseInvoiceItems");

            migrationBuilder.DropColumn(
                name: "LotNumber",
                table: "PurchaseInvoiceItems");

            migrationBuilder.DropColumn(
                name: "ProductionDate",
                table: "PurchaseInvoiceItems");
        }
    }
}
