using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AutoWorkshop.Infrastructure.Migrations;

public sealed partial class AddRepairEstimates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RepairEstimates",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                ReceptionId = table.Column<int>(type: "int", nullable: false),
                Revision = table.Column<int>(type: "int", nullable: false),
                IsCurrent = table.Column<bool>(type: "bit", nullable: false),
                Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                Discount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                TaxPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                PublicTokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                SentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                RespondedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                RespondedName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                RespondedMobile = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                ResponseNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                SignaturePngBase64 = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SignatureSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                SignatureConsent = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                SignatureIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                SignatureUserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RepairEstimates", x => x.Id);
                table.ForeignKey("FK_RepairEstimates_Receptions_ReceptionId", x => x.ReceptionId, "Receptions", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RepairEstimateLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                RepairEstimateId = table.Column<int>(type: "int", nullable: false),
                Category = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Quantity = table.Column<int>(type: "int", nullable: false),
                UnitPrice = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RepairEstimateLines", x => x.Id);
                table.ForeignKey("FK_RepairEstimateLines_RepairEstimates_RepairEstimateId", x => x.RepairEstimateId, "RepairEstimates", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(name: "IX_RepairEstimates_PublicTokenHash", table: "RepairEstimates", column: "PublicTokenHash");
        migrationBuilder.CreateIndex(name: "IX_RepairEstimates_ReceptionId_Revision", table: "RepairEstimates", columns: new[] { "ReceptionId", "Revision" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_RepairEstimateLines_RepairEstimateId", table: "RepairEstimateLines", column: "RepairEstimateId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "RepairEstimateLines");
        migrationBuilder.DropTable(name: "RepairEstimates");
    }
}
