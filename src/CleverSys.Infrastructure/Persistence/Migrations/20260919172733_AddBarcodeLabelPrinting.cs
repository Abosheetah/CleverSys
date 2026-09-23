using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBarcodeLabelPrinting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BarcodeValue",
                table: "PrintJobs",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LabelTemplateId",
                table: "PrintJobs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PrintJobType",
                table: "PrintJobs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "PrinterConfigurationId",
                table: "PrintJobs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LabelTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TemplateType = table.Column<int>(type: "int", nullable: false),
                    EnabledDocumentTypes = table.Column<long>(type: "bigint", nullable: false),
                    PrinterConfigurationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Copies = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    IncludePrice = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IncludeExpiryDate = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IncludeWarehouse = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IncludeLocation = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    FieldOrder = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "barcode,name,price,expiry,warehouse,location"),
                    TextFont = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Arial"),
                    TextFontSize = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    TextBold = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    BarcodeHeight = table.Column<int>(type: "int", nullable: false, defaultValue: 50),
                    BarcodeWidth = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    BarcodeType = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LabelTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PrinterConfigurations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ConnectionType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PortOrAddress = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Dpi = table.Column<int>(type: "int", nullable: false, defaultValue: 203),
                    LabelWidth = table.Column<int>(type: "int", nullable: false, defaultValue: 104),
                    LabelHeight = table.Column<int>(type: "int", nullable: false, defaultValue: 38),
                    LeftMargin = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    TopMargin = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    RightMargin = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    BottomMargin = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    GapSensor = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FeedSpeed = table.Column<int>(type: "int", nullable: false, defaultValue: 50),
                    BurnRate = table.Column<int>(type: "int", nullable: false, defaultValue: 80),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrinterConfigurations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LabelTemplates_TemplateType_IsActive",
                table: "LabelTemplates",
                columns: new[] { "TemplateType", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LabelTemplates");

            migrationBuilder.DropTable(
                name: "PrinterConfigurations");

            migrationBuilder.DropColumn(
                name: "BarcodeValue",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "LabelTemplateId",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "PrintJobType",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "PrinterConfigurationId",
                table: "PrintJobs");
        }
    }
}
