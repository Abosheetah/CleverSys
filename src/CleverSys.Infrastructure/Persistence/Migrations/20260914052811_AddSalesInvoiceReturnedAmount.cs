using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesInvoiceReturnedAmount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ReturnedAmount",
                table: "SalesInvoices",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql(
                @"UPDATE si
                  SET ReturnedAmount = ISNULL(r.TotalReturned, 0)
                  FROM SalesInvoices si
                  OUTER APPLY (
                      SELECT SUM(r.Total) AS TotalReturned
                      FROM SalesReturns r
                      WHERE r.SalesInvoiceId = si.Id AND r.IsDeleted = 0
                  ) r;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReturnedAmount",
                table: "SalesInvoices");
        }
    }
}
