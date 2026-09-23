using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFinancePosting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "JournalType",
                table: "JournalEntries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "SourceId",
                table: "JournalEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceNumber",
                table: "JournalEntries",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceType",
                table: "JournalEntries",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FinanceDefaults",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CashAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BankAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReceivableAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PayableAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RevenueAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CogsAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InventoryAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExpenseAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WriteOffAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceDefaults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinanceDefaults_Accounts_BankAccountId",
                        column: x => x.BankAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FinanceDefaults_Accounts_CashAccountId",
                        column: x => x.CashAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FinanceDefaults_Accounts_CogsAccountId",
                        column: x => x.CogsAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FinanceDefaults_Accounts_ExpenseAccountId",
                        column: x => x.ExpenseAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FinanceDefaults_Accounts_InventoryAccountId",
                        column: x => x.InventoryAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FinanceDefaults_Accounts_PayableAccountId",
                        column: x => x.PayableAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FinanceDefaults_Accounts_ReceivableAccountId",
                        column: x => x.ReceivableAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FinanceDefaults_Accounts_RevenueAccountId",
                        column: x => x.RevenueAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FinanceDefaults_Accounts_WriteOffAccountId",
                        column: x => x.WriteOffAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_SourceType_SourceId",
                table: "JournalEntries",
                columns: new[] { "SourceType", "SourceId" });

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_BankAccountId",
                table: "FinanceDefaults",
                column: "BankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_CashAccountId",
                table: "FinanceDefaults",
                column: "CashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_CogsAccountId",
                table: "FinanceDefaults",
                column: "CogsAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_ExpenseAccountId",
                table: "FinanceDefaults",
                column: "ExpenseAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_InventoryAccountId",
                table: "FinanceDefaults",
                column: "InventoryAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_PayableAccountId",
                table: "FinanceDefaults",
                column: "PayableAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_ReceivableAccountId",
                table: "FinanceDefaults",
                column: "ReceivableAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_RevenueAccountId",
                table: "FinanceDefaults",
                column: "RevenueAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_WriteOffAccountId",
                table: "FinanceDefaults",
                column: "WriteOffAccountId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinanceDefaults");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntries_SourceType_SourceId",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "JournalType",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "SourceId",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "SourceNumber",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "SourceType",
                table: "JournalEntries");
        }
    }
}
