using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AutoWorkshop.Infrastructure.Migrations;

public sealed partial class AddSmsGateway : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SmsGatewaySettings",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Enabled = table.Column<bool>(type: "bit", nullable: false),
                SenderNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                VerifyTemplate = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                EstimateReminderHours = table.Column<int>(type: "int", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_SmsGatewaySettings", x => x.Id));

        migrationBuilder.CreateTable(
            name: "SmsDeliveryLogs",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                ReceptionId = table.Column<int>(type: "int", nullable: true),
                EstimateId = table.Column<int>(type: "int", nullable: true),
                MessageType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                MaskedPhone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Success = table.Column<bool>(type: "bit", nullable: false),
                ProviderMessageId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                ErrorMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                AttemptedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_SmsDeliveryLogs", x => x.Id));

        migrationBuilder.CreateIndex(name: "IX_SmsDeliveryLogs_AttemptedAt", table: "SmsDeliveryLogs", column: "AttemptedAt");
        migrationBuilder.CreateIndex(name: "IX_RepairEstimates_ExpiresAt", table: "RepairEstimates", column: "ExpiresAt");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_RepairEstimates_ExpiresAt", table: "RepairEstimates");
        migrationBuilder.DropTable(name: "SmsDeliveryLogs");
        migrationBuilder.DropTable(name: "SmsGatewaySettings");
    }
}
