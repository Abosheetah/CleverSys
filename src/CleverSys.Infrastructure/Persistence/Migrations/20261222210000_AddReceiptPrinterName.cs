using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// إعداد «طابعة الريسيت» على إعدادات الشركة. القيمة NULL = الطابعة الافتراضية في ويندوز.
    /// </summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261222210000_AddReceiptPrinterName")]
    public partial class AddReceiptPrinterName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReceiptPrinterName",
                table: "CompanyProfiles",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReceiptPrinterName",
                table: "CompanyProfiles");
        }
    }
}
