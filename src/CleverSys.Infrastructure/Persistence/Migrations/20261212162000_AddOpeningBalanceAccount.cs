using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOpeningBalanceAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OpeningBalanceAccountId",
                table: "FinanceDefaults",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDefaults_OpeningBalanceAccountId",
                table: "FinanceDefaults",
                column: "OpeningBalanceAccountId");

            migrationBuilder.AddForeignKey(
                name: "FK_FinanceDefaults_Accounts_OpeningBalanceAccountId",
                table: "FinanceDefaults",
                column: "OpeningBalanceAccountId",
                principalTable: "Accounts",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FinanceDefaults_Accounts_OpeningBalanceAccountId",
                table: "FinanceDefaults");

            migrationBuilder.DropIndex(
                name: "IX_FinanceDefaults_OpeningBalanceAccountId",
                table: "FinanceDefaults");

            migrationBuilder.DropColumn(
                name: "OpeningBalanceAccountId",
                table: "FinanceDefaults");
        }
    }
}
