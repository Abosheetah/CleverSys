using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleverSys.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWhatsAppDirectSend : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WhatsAppApiToken",
                table: "NotificationSettings",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppCountryCode",
                table: "NotificationSettings",
                type: "nvarchar(5)",
                maxLength: 5,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WhatsAppDirectEnabled",
                table: "NotificationSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppInstanceId",
                table: "NotificationSettings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WhatsAppProvider",
                table: "NotificationSettings",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.Sql("UPDATE NotificationSettings SET WhatsAppCountryCode = '20' WHERE WhatsAppCountryCode IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WhatsAppApiToken",
                table: "NotificationSettings");

            migrationBuilder.DropColumn(
                name: "WhatsAppCountryCode",
                table: "NotificationSettings");

            migrationBuilder.DropColumn(
                name: "WhatsAppDirectEnabled",
                table: "NotificationSettings");

            migrationBuilder.DropColumn(
                name: "WhatsAppInstanceId",
                table: "NotificationSettings");

            migrationBuilder.DropColumn(
                name: "WhatsAppProvider",
                table: "NotificationSettings");
        }
    }
}
