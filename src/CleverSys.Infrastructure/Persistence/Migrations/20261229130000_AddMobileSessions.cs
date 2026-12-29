using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations;

/// <summary>
/// جلسات أجهزة الموبايل: كل توكن مربوط بصف هنا، وإلغاء الصف بيقطع الجهاز فورًا.
/// </summary>
/// <remarks>
/// مكتوبة بإيد من غير Designer.cs، فـ[DbContext] لازم يتحط على الكلاس نفسه
/// (نفس درس هجرة PreferredLotNumber) وإلا EF بتتجاهلها بصمت.
/// </remarks>
[DbContext(typeof(AppDbContext))]
[Migration("20261229130000_AddMobileSessions")]
public partial class AddMobileSessions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MobileSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DeviceId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DeviceName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Platform = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                LastSeenAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                RevokedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MobileSessions", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MobileSessions_UserId",
            table: "MobileSessions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_MobileSessions_UserId_DeviceId",
            table: "MobileSessions",
            columns: new[] { "UserId", "DeviceId" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "MobileSessions");
    }
}
