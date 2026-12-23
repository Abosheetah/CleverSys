using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// جدول إعدادات النسخ الاحتياطي — صف واحد: مجلد الحفظ، عدد النسخ المحفوظة،
/// تفعيل النسخة اليومية، وآخر مرة اتعملت فيها نسخة.
/// </summary>
[Migration("20261216213000_AddBackupSettings")]
public partial class AddBackupSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BackupSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FolderPath = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                RetentionCount = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                DailyEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                LastBackupAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BackupSettings", x => x.Id);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "BackupSettings");
    }
}
