using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPostingReturnsReversalSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPaymentAllocation_PurchaseInvoices_PurchaseInvoiceId",
                table: "SupplierPaymentAllocation");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPaymentAllocation_SupplierPayments_SupplierPaymentId",
                table: "SupplierPaymentAllocation");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_JournalEntries_JournalEntryId",
                table: "SupplierPayments");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SupplierPaymentAllocation",
                table: "SupplierPaymentAllocation");

            migrationBuilder.RenameTable(
                name: "SupplierPaymentAllocation",
                newName: "SupplierPaymentAllocations");

            migrationBuilder.RenameIndex(
                name: "IX_SupplierPaymentAllocation_SupplierPaymentId",
                table: "SupplierPaymentAllocations",
                newName: "IX_SupplierPaymentAllocations_SupplierPaymentId");

            migrationBuilder.RenameIndex(
                name: "IX_SupplierPaymentAllocation_PurchaseInvoiceId",
                table: "SupplierPaymentAllocations",
                newName: "IX_SupplierPaymentAllocations_PurchaseInvoiceId");

            migrationBuilder.AlterColumn<string>(
                name: "Number",
                table: "SupplierPayments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<Guid>(
                name: "JournalEntryId",
                table: "PurchaseInvoices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ReturnedAmount",
                table: "PurchaseInvoices",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "IsReversed",
                table: "JournalEntries",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalEntryId",
                table: "JournalEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AccountId",
                table: "ExpenseTypes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_SupplierPaymentAllocations",
                table: "SupplierPaymentAllocations",
                column: "Id");

            migrationBuilder.CreateTable(
                name: "PurchaseReturns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ReturnDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PurchaseInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupplierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaymentType = table.Column<int>(type: "int", nullable: false),
                    Total = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    JournalEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseReturns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_Parties_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_PurchaseInvoices_PurchaseInvoiceId",
                        column: x => x.PurchaseInvoiceId,
                        principalTable: "PurchaseInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseReturnItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseReturnId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseInvoiceItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseReturnItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnItems_ItemUnits_ItemUnitId",
                        column: x => x.ItemUnitId,
                        principalTable: "ItemUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnItems_Items_ItemId",
                        column: x => x.ItemId,
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnItems_PurchaseInvoiceItems_PurchaseInvoiceItemId",
                        column: x => x.PurchaseInvoiceItemId,
                        principalTable: "PurchaseInvoiceItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnItems_PurchaseReturns_PurchaseReturnId",
                        column: x => x.PurchaseReturnId,
                        principalTable: "PurchaseReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_Number",
                table: "SupplierPayments",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_JournalEntryId",
                table: "PurchaseInvoices",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseTypes_AccountId",
                table: "ExpenseTypes",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnItems_ItemId",
                table: "PurchaseReturnItems",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnItems_ItemUnitId",
                table: "PurchaseReturnItems",
                column: "ItemUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnItems_PurchaseInvoiceItemId",
                table: "PurchaseReturnItems",
                column: "PurchaseInvoiceItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnItems_PurchaseReturnId",
                table: "PurchaseReturnItems",
                column: "PurchaseReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_JournalEntryId",
                table: "PurchaseReturns",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_Number",
                table: "PurchaseReturns",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_PurchaseInvoiceId",
                table: "PurchaseReturns",
                column: "PurchaseInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_SupplierId",
                table: "PurchaseReturns",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_WarehouseId",
                table: "PurchaseReturns",
                column: "WarehouseId");

            migrationBuilder.AddForeignKey(
                name: "FK_ExpenseTypes_Accounts_AccountId",
                table: "ExpenseTypes",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoices_JournalEntries_JournalEntryId",
                table: "PurchaseInvoices",
                column: "JournalEntryId",
                principalTable: "JournalEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPaymentAllocations_PurchaseInvoices_PurchaseInvoiceId",
                table: "SupplierPaymentAllocations",
                column: "PurchaseInvoiceId",
                principalTable: "PurchaseInvoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPaymentAllocations_SupplierPayments_SupplierPaymentId",
                table: "SupplierPaymentAllocations",
                column: "SupplierPaymentId",
                principalTable: "SupplierPayments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_JournalEntries_JournalEntryId",
                table: "SupplierPayments",
                column: "JournalEntryId",
                principalTable: "JournalEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExpenseTypes_Accounts_AccountId",
                table: "ExpenseTypes");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_JournalEntries_JournalEntryId",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPaymentAllocations_PurchaseInvoices_PurchaseInvoiceId",
                table: "SupplierPaymentAllocations");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPaymentAllocations_SupplierPayments_SupplierPaymentId",
                table: "SupplierPaymentAllocations");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_JournalEntries_JournalEntryId",
                table: "SupplierPayments");

            migrationBuilder.DropTable(
                name: "PurchaseReturnItems");

            migrationBuilder.DropTable(
                name: "PurchaseReturns");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_Number",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_JournalEntryId",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_ExpenseTypes_AccountId",
                table: "ExpenseTypes");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SupplierPaymentAllocations",
                table: "SupplierPaymentAllocations");

            migrationBuilder.DropColumn(
                name: "JournalEntryId",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "ReturnedAmount",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "IsReversed",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "ReversalEntryId",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "AccountId",
                table: "ExpenseTypes");

            migrationBuilder.RenameTable(
                name: "SupplierPaymentAllocations",
                newName: "SupplierPaymentAllocation");

            migrationBuilder.RenameIndex(
                name: "IX_SupplierPaymentAllocations_SupplierPaymentId",
                table: "SupplierPaymentAllocation",
                newName: "IX_SupplierPaymentAllocation_SupplierPaymentId");

            migrationBuilder.RenameIndex(
                name: "IX_SupplierPaymentAllocations_PurchaseInvoiceId",
                table: "SupplierPaymentAllocation",
                newName: "IX_SupplierPaymentAllocation_PurchaseInvoiceId");

            migrationBuilder.AlterColumn<string>(
                name: "Number",
                table: "SupplierPayments",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AddPrimaryKey(
                name: "PK_SupplierPaymentAllocation",
                table: "SupplierPaymentAllocation",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPaymentAllocation_PurchaseInvoices_PurchaseInvoiceId",
                table: "SupplierPaymentAllocation",
                column: "PurchaseInvoiceId",
                principalTable: "PurchaseInvoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPaymentAllocation_SupplierPayments_SupplierPaymentId",
                table: "SupplierPaymentAllocation",
                column: "SupplierPaymentId",
                principalTable: "SupplierPayments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_JournalEntries_JournalEntryId",
                table: "SupplierPayments",
                column: "JournalEntryId",
                principalTable: "JournalEntries",
                principalColumn: "Id");
        }
    }
}
