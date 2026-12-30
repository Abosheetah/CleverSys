using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// خصم على إجمالي الفاتورة (مش على بند) — البند اللي فاضل من الموجة التانية:
/// الخصم على السطر موجود، وده بيضيف الخصم على الفاتورة كلها.
/// </summary>
/// <remarks>مكتوبة بإيد، فـ[DbContext] على الكلاس نفسه وإلا EF بتتجاهلها بصمت.</remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261230140000_AddSalesInvoiceDiscount")]
public partial class AddSalesInvoiceDiscount : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "InvoiceDiscountAmount",
            table: "SalesInvoices",
            type: "decimal(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "InvoiceDiscountAmount", table: "SalesInvoices");
    }
}
