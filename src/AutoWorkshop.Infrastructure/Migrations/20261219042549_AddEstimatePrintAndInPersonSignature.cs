using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEstimatePrintAndInPersonSignature : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "InPersonSignatureAttachedAt",
                table: "RepairEstimates",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InPersonSignatureContentType",
                table: "RepairEstimates",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InPersonSignatureFileName",
                table: "RepairEstimates",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InPersonSignatureImageBase64",
                table: "RepairEstimates",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InPersonSignatureSha256",
                table: "RepairEstimates",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PartId",
                table: "RepairEstimateLines",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InPersonSignatureAttachedAt",
                table: "RepairEstimates");

            migrationBuilder.DropColumn(
                name: "InPersonSignatureContentType",
                table: "RepairEstimates");

            migrationBuilder.DropColumn(
                name: "InPersonSignatureFileName",
                table: "RepairEstimates");

            migrationBuilder.DropColumn(
                name: "InPersonSignatureImageBase64",
                table: "RepairEstimates");

            migrationBuilder.DropColumn(
                name: "InPersonSignatureSha256",
                table: "RepairEstimates");

            migrationBuilder.DropColumn(
                name: "PartId",
                table: "RepairEstimateLines");
        }
    }
}
