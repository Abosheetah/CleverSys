using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CreditNoteAmount",
                table: "SalesInvoices",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DebitNoteAmount",
                table: "SalesInvoices",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "OutputTaxAccountId",
                table: "FinanceDefaults",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesReturnsAccountId",
                table: "FinanceDefaults",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AccountingPeriodSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClosedThroughDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountingPeriodSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SalesCreditNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NoteDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SalesInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SalesReturnId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReasonForIssue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SubTotal = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TaxRate = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SettlementState = table.Column<int>(type: "int", nullable: false),
                    PostedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PostedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReversalNoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SettlementJournalEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SettledByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesCreditNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesCreditNotes_Parties_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesCreditNotes_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesCreditNotes_SalesReturns_SalesReturnId",
                        column: x => x.SalesReturnId,
                        principalTable: "SalesReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesDebitNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NoteDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SalesInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReasonForIssue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SubTotal = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TaxRate = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SettlementState = table.Column<int>(type: "int", nullable: false),
                    PostedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PostedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReversalNoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SettlementJournalEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SettledByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesDebitNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesDebitNotes_Parties_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesDebitNotes_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesCreditNoteItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesCreditNoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesInvoiceItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesCreditNoteItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesCreditNoteItems_ItemUnits_ItemUnitId",
                        column: x => x.ItemUnitId,
                        principalTable: "ItemUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesCreditNoteItems_Items_ItemId",
                        column: x => x.ItemId,
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesCreditNoteItems_SalesCreditNotes_SalesCreditNoteId",
                        column: x => x.SalesCreditNoteId,
                        principalTable: "SalesCreditNotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesCreditNoteItems_SalesInvoiceItems_SalesInvoiceItemId",
                        column: x => x.SalesInvoiceItemId,
                        principalTable: "SalesInvoiceItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesDebitNoteItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesDebitNoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesInvoiceItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesDebitNoteItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesDebitNoteItems_ItemUnits_ItemUnitId",
                        column: x => x.ItemUnitId,
                        principalTable: "ItemUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesDebitNoteItems_Items_ItemId",
                        column: x => x.ItemId,
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesDebitNoteItems_SalesDebitNotes_SalesDebitNoteId",
                        column: x => x.SalesDebitNoteId,
                        principalTable: "SalesDebitNotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesDebitNoteItems_SalesInvoiceItems_SalesInvoiceItemId",
                        column: x => x.SalesInvoiceItemId,
                        principalTable: "SalesInvoiceItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_OutputTaxAccountId",
                table: "FinanceDefaults",
                column: "OutputTaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_SalesReturnsAccountId",
                table: "FinanceDefaults",
                column: "SalesReturnsAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesCreditNoteItems_ItemId",
                table: "SalesCreditNoteItems",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesCreditNoteItems_ItemUnitId",
                table: "SalesCreditNoteItems",
                column: "ItemUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesCreditNoteItems_SalesCreditNoteId",
                table: "SalesCreditNoteItems",
                column: "SalesCreditNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesCreditNoteItems_SalesInvoiceItemId",
                table: "SalesCreditNoteItems",
                column: "SalesInvoiceItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesCreditNotes_CustomerId",
                table: "SalesCreditNotes",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesCreditNotes_Number",
                table: "SalesCreditNotes",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesCreditNotes_SalesInvoiceId",
                table: "SalesCreditNotes",
                column: "SalesInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesCreditNotes_SalesReturnId",
                table: "SalesCreditNotes",
                column: "SalesReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesDebitNoteItems_ItemId",
                table: "SalesDebitNoteItems",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesDebitNoteItems_ItemUnitId",
                table: "SalesDebitNoteItems",
                column: "ItemUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesDebitNoteItems_SalesDebitNoteId",
                table: "SalesDebitNoteItems",
                column: "SalesDebitNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesDebitNoteItems_SalesInvoiceItemId",
                table: "SalesDebitNoteItems",
                column: "SalesInvoiceItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesDebitNotes_CustomerId",
                table: "SalesDebitNotes",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesDebitNotes_Number",
                table: "SalesDebitNotes",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesDebitNotes_SalesInvoiceId",
                table: "SalesDebitNotes",
                column: "SalesInvoiceId");

            migrationBuilder.AddForeignKey(
                name: "FK_FinanceDefaults_Accounts_OutputTaxAccountId",
                table: "FinanceDefaults",
                column: "OutputTaxAccountId",
                principalTable: "Accounts",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_FinanceDefaults_Accounts_SalesReturnsAccountId",
                table: "FinanceDefaults",
                column: "SalesReturnsAccountId",
                principalTable: "Accounts",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FinanceDefaults_Accounts_OutputTaxAccountId",
                table: "FinanceDefaults");

            migrationBuilder.DropForeignKey(
                name: "FK_FinanceDefaults_Accounts_SalesReturnsAccountId",
                table: "FinanceDefaults");

            migrationBuilder.DropTable(
                name: "AccountingPeriodSettings");

            migrationBuilder.DropTable(
                name: "SalesCreditNoteItems");

            migrationBuilder.DropTable(
                name: "SalesDebitNoteItems");

            migrationBuilder.DropTable(
                name: "SalesCreditNotes");

            migrationBuilder.DropTable(
                name: "SalesDebitNotes");

            migrationBuilder.DropIndex(
                name: "IX_FinanceDefaults_OutputTaxAccountId",
                table: "FinanceDefaults");

            migrationBuilder.DropIndex(
                name: "IX_FinanceDefaults_SalesReturnsAccountId",
                table: "FinanceDefaults");

            migrationBuilder.DropColumn(
                name: "CreditNoteAmount",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "DebitNoteAmount",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "OutputTaxAccountId",
                table: "FinanceDefaults");

            migrationBuilder.DropColumn(
                name: "SalesReturnsAccountId",
                table: "FinanceDefaults");
        }
    }
}
