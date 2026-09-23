using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddItemBarcodeVariantsAndSalesScanAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // سياق المسح التدقيقي على بند فاتورة البيع (الباركود الفعلي ووصف البديل).
            migrationBuilder.AddColumn<string>(
                name: "ScannedBarcode",
                table: "SalesInvoiceItems",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VariantDescription",
                table: "SalesInvoiceItems",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            // ملاحظة معمارية: مقاس العمود وفهرس الباركود الفريد مُنشآن أصلاً في الترحيل
            // الأولي (InitialCreate). نستخدم SQL واقياً (Idempotent) لضمان وجودهما دون
            // الفشل عند إعادة التطبيق على قاعدة بُنيت من الترحيل الأولي.
            migrationBuilder.Sql(
                @"
IF COL_LENGTH('dbo.ItemBarcodes', 'Barcode') <> 256
BEGIN
    ALTER TABLE [ItemBarcodes] ALTER COLUMN [Barcode] nvarchar(128) NOT NULL;
END;

IF COL_LENGTH('dbo.ItemBarcodes', 'Description') <> 600
BEGIN
    ALTER TABLE [ItemBarcodes] ALTER COLUMN [Description] nvarchar(300) NULL;
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = 'IX_ItemBarcodes_Barcode'
                 AND object_id = OBJECT_ID('dbo.ItemBarcodes'))
BEGIN
    CREATE UNIQUE INDEX [IX_ItemBarcodes_Barcode]
        ON [ItemBarcodes] ([Barcode]);
END;

-- فهرس فريد مُرشّح يضمن باركوداً أساسياً واحداً فقط لكل صنف.
IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = 'IX_ItemBarcodes_ItemId_IsPrimary'
                 AND object_id = OBJECT_ID('dbo.ItemBarcodes'))
BEGIN
    CREATE UNIQUE INDEX [IX_ItemBarcodes_ItemId_IsPrimary]
        ON [ItemBarcodes] ([ItemId], [IsPrimary])
        WHERE [IsPrimary] = 1;
END;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                @"
IF EXISTS (SELECT 1 FROM sys.indexes
           WHERE name = 'IX_ItemBarcodes_ItemId_IsPrimary'
             AND object_id = OBJECT_ID('dbo.ItemBarcodes'))
BEGIN
    DROP INDEX [IX_ItemBarcodes_ItemId_IsPrimary] ON [ItemBarcodes];
END;
");

            migrationBuilder.DropColumn(
                name: "ScannedBarcode",
                table: "SalesInvoiceItems");

            migrationBuilder.DropColumn(
                name: "VariantDescription",
                table: "SalesInvoiceItems");
        }
    }
}
