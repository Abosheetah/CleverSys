using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDigitalScale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsWeighed",
                table: "Items",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "WeightCode",
                table: "Items",
                type: "nvarchar(5)",
                maxLength: 5,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DigitalScaleSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ScalePortName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ScaleBaudRate = table.Column<int>(type: "int", nullable: false),
                    ScaleDataBits = table.Column<int>(type: "int", nullable: false),
                    ScaleParity = table.Column<int>(type: "int", nullable: false),
                    ScaleStopBits = table.Column<int>(type: "int", nullable: false),
                    LabelPrinterPort = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BarcodePrefix = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    LabelWidthMm = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DigitalScaleSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Items_WeightCode",
                table: "Items",
                column: "WeightCode",
                unique: true,
                filter: "[WeightCode] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DigitalScaleSettings");

            migrationBuilder.DropIndex(
                name: "IX_Items_WeightCode",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "IsWeighed",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "WeightCode",
                table: "Items");
        }
    }
}
