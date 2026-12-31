using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// ربط حركات الكاش اللي كانت برّه الوردية بالوردية المفتوحة وقت الدفع:
/// سداد مورد، فاتورة شراء، مرتجع شراء، مرتجع بيع، وإشعارات دائن/مدين.
/// </summary>
/// <remarks>مكتوبة بإيد، فـ[DbContext] على الكلاس نفسه وإلا EF بتتجاهلها بصمت.</remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261231150000_AddShiftLinkToCashMovements")]
public partial class AddShiftLinkToCashMovements : Migration
{
    private static readonly string[] Tables =
    [
        "SupplierPayments",
        "PurchaseInvoices",
        "PurchaseReturns",
        "SalesReturns",
        "SalesCreditNotes",
        "SalesDebitNotes",
    ];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var table in Tables)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CashierShiftId",
                table: table,
                type: "uniqueidentifier",
                nullable: true);
        }
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var table in Tables)
        {
            migrationBuilder.DropColumn(name: "CashierShiftId", table: table);
        }
    }
}
