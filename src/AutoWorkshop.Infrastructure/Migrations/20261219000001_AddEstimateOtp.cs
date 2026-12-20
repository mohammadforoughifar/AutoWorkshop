using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AutoWorkshop.Infrastructure.Migrations;

public sealed partial class AddEstimateOtp : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "OtpCodeHash", table: "RepairEstimates", type: "nvarchar(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<string>(name: "OtpSalt", table: "RepairEstimates", type: "nvarchar(32)", maxLength: 32, nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "OtpSentAt", table: "RepairEstimates", type: "datetime2", nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "OtpExpiresAt", table: "RepairEstimates", type: "datetime2", nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "ReminderAttemptedAt", table: "RepairEstimates", type: "datetime2", nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "OtpWindowStartedAt", table: "RepairEstimates", type: "datetime2", nullable: true);
        migrationBuilder.AddColumn<int>(name: "OtpSendCount", table: "RepairEstimates", type: "int", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<int>(name: "OtpAttempts", table: "RepairEstimates", type: "int", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<DateTime>(name: "OtpVerifiedAt", table: "RepairEstimates", type: "datetime2", nullable: true);
        migrationBuilder.AddColumn<string>(name: "OtpProofHash", table: "RepairEstimates", type: "nvarchar(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "OtpProofExpiresAt", table: "RepairEstimates", type: "datetime2", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "OtpCodeHash", table: "RepairEstimates");
        migrationBuilder.DropColumn(name: "OtpSalt", table: "RepairEstimates");
        migrationBuilder.DropColumn(name: "OtpSentAt", table: "RepairEstimates");
        migrationBuilder.DropColumn(name: "OtpExpiresAt", table: "RepairEstimates");
        migrationBuilder.DropColumn(name: "ReminderAttemptedAt", table: "RepairEstimates");
        migrationBuilder.DropColumn(name: "OtpWindowStartedAt", table: "RepairEstimates");
        migrationBuilder.DropColumn(name: "OtpSendCount", table: "RepairEstimates");
        migrationBuilder.DropColumn(name: "OtpAttempts", table: "RepairEstimates");
        migrationBuilder.DropColumn(name: "OtpVerifiedAt", table: "RepairEstimates");
        migrationBuilder.DropColumn(name: "OtpProofHash", table: "RepairEstimates");
        migrationBuilder.DropColumn(name: "OtpProofExpiresAt", table: "RepairEstimates");
    }
}
