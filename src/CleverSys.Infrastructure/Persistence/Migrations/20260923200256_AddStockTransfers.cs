using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStockTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentNumberSequences",
                columns: table => new
                {
                    Series = table.Column<int>(type: "int", nullable: false),
                    CurrentValue = table.Column<long>(type: "bigint", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentNumberSequences", x => x.Series);
                });

            migrationBuilder.Sql("""
                MERGE [DocumentNumberSequences] AS target
                USING (VALUES
                    (0, (SELECT COALESCE(MAX(TRY_CONVERT(bigint, REPLACE([Number], N'S-', N''))), 0) FROM [SalesInvoices])),
                    (1, (SELECT COALESCE(MAX(TRY_CONVERT(bigint, REPLACE([Number], N'P-', N''))), 0) FROM [PurchaseInvoices])),
                    (2, (SELECT COALESCE(MAX(TRY_CONVERT(bigint, REPLACE([Number], N'JE-', N''))), 0) FROM [JournalEntries])),
                    (6, (SELECT COALESCE(MAX(TRY_CONVERT(bigint, REPLACE([Number], N'SR-', N''))), 0) FROM [SalesReturns])),
                    (7, (SELECT COALESCE(MAX(TRY_CONVERT(bigint, REPLACE([Number], N'CP-', N''))), 0) FROM [CustomerPayments])),
                    (8, (SELECT COALESCE(MAX(TRY_CONVERT(bigint, REPLACE([Number], N'SP-', N''))), 0) FROM [SupplierPayments])),
                    (9, (SELECT COALESCE(MAX(TRY_CONVERT(bigint, REPLACE([Number], N'PR-', N''))), 0) FROM [PurchaseReturns])),
                    (10, (SELECT COALESCE(MAX(TRY_CONVERT(bigint, REPLACE([Number], N'ADJ-', N''))), 0) FROM [InventoryAdjustments])),
                    (11, (SELECT COALESCE(MAX(TRY_CONVERT(bigint, REPLACE([Number], N'DN-', N''))), 0) FROM [SalesDebitNotes])),
                    (12, (SELECT COALESCE(MAX(TRY_CONVERT(bigint, REPLACE([Number], N'CN-', N''))), 0) FROM [SalesCreditNotes]))
                ) AS source ([Series], [CurrentValue])
                ON target.[Series] = source.[Series]
                WHEN MATCHED THEN UPDATE SET [CurrentValue] = source.[CurrentValue]
                WHEN NOT MATCHED THEN INSERT ([Series], [CurrentValue]) VALUES (source.[Series], source.[CurrentValue]);
                """);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "ItemWarehouseStocks",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateTable(
                name: "StockTransfers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TransferDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FromWarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToWarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ShippedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTransfers", x => x.Id);
                    table.CheckConstraint("CK_StockTransfers_Status", "[Status] BETWEEN 0 AND 3");
                    table.CheckConstraint("CK_StockTransfers_Warehouses", "[FromWarehouseId] <> [ToWarehouseId]");
                    table.ForeignKey(
                        name: "FK_StockTransfers_Warehouses_FromWarehouseId",
                        column: x => x.FromWarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransfers_Warehouses_ToWarehouseId",
                        column: x => x.ToWarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM [DocumentNumberSequences] WHERE [Series] = 13)
                    INSERT INTO [DocumentNumberSequences] ([Series], [CurrentValue]) VALUES (13, 0);
                """);

            migrationBuilder.CreateTable(
                name: "StockTransferLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StockTransferId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTransferLines", x => x.Id);
                    table.CheckConstraint("CK_StockTransferLines_Quantity", "[Quantity] > 0");
                    table.ForeignKey(
                        name: "FK_StockTransferLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransferLines_StockTransfers_StockTransferId",
                        column: x => x.StockTransferId,
                        principalTable: "StockTransfers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_ItemId",
                table: "StockTransferLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_StockTransferId_ItemId",
                table: "StockTransferLines",
                columns: new[] { "StockTransferId", "ItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_FromWarehouseId",
                table: "StockTransfers",
                column: "FromWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_Number",
                table: "StockTransfers",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_ToWarehouseId",
                table: "StockTransfers",
                column: "ToWarehouseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockTransferLines");

            migrationBuilder.DropTable(
                name: "StockTransfers");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "ItemWarehouseStocks");

            migrationBuilder.DropTable(
                name: "DocumentNumberSequences");
        }
    }
}
