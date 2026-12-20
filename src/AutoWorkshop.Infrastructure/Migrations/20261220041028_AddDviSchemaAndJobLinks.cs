using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDviSchemaAndJobLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // SQL Server databases may already have been repaired by the older startup path.
            // Use the same idempotent script there; retain the original operations for other providers.
            if (migrationBuilder.ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
            {
                migrationBuilder.Sql(DviSchemaRepair.SqlServerScript);
                return;
            }

            migrationBuilder.AddColumn<int>(
                name: "SourceDviServiceId",
                table: "WorkshopJobLines",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DviInspectionItemId",
                table: "RepairEstimateLines",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DviInspections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReceptionId = table.Column<int>(type: "int", nullable: false),
                    InspectorName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DviInspections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DviInspections_Receptions_ReceptionId",
                        column: x => x.ReceptionId,
                        principalTable: "Receptions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DviInspectionItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InspectionId = table.Column<int>(type: "int", nullable: false),
                    Section = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Result = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    DamageMarkerId = table.Column<int>(type: "int", nullable: true),
                    Disposition = table.Column<int>(type: "int", nullable: false),
                    DispositionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    EstimateLineId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DviInspectionItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DviInspectionItems_DamageMarkers_DamageMarkerId",
                        column: x => x.DamageMarkerId,
                        principalTable: "DamageMarkers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DviInspectionItems_DviInspections_InspectionId",
                        column: x => x.InspectionId,
                        principalTable: "DviInspections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DviServices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InspectionItemId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    EstimateLineId = table.Column<int>(type: "int", nullable: true),
                    WorkshopJobId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DviServices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DviServices_DviInspectionItems_InspectionItemId",
                        column: x => x.InspectionItemId,
                        principalTable: "DviInspectionItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkshopJobLines_SourceDviServiceId",
                table: "WorkshopJobLines",
                column: "SourceDviServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_RepairEstimateLines_DviInspectionItemId",
                table: "RepairEstimateLines",
                column: "DviInspectionItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DviInspectionItems_DamageMarkerId",
                table: "DviInspectionItems",
                column: "DamageMarkerId");

            migrationBuilder.CreateIndex(
                name: "IX_DviInspectionItems_EstimateLineId",
                table: "DviInspectionItems",
                column: "EstimateLineId");

            migrationBuilder.CreateIndex(
                name: "IX_DviInspectionItems_InspectionId",
                table: "DviInspectionItems",
                column: "InspectionId");

            migrationBuilder.CreateIndex(
                name: "IX_DviInspections_ReceptionId",
                table: "DviInspections",
                column: "ReceptionId");

            migrationBuilder.CreateIndex(
                name: "IX_DviServices_EstimateLineId",
                table: "DviServices",
                column: "EstimateLineId");

            migrationBuilder.CreateIndex(
                name: "IX_DviServices_InspectionItemId",
                table: "DviServices",
                column: "InspectionItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DviServices_WorkshopJobId",
                table: "DviServices",
                column: "WorkshopJobId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DviServices");

            migrationBuilder.DropTable(
                name: "DviInspectionItems");

            migrationBuilder.DropTable(
                name: "DviInspections");

            migrationBuilder.DropIndex(
                name: "IX_WorkshopJobLines_SourceDviServiceId",
                table: "WorkshopJobLines");

            migrationBuilder.DropIndex(
                name: "IX_RepairEstimateLines_DviInspectionItemId",
                table: "RepairEstimateLines");

            migrationBuilder.DropColumn(
                name: "SourceDviServiceId",
                table: "WorkshopJobLines");

            migrationBuilder.DropColumn(
                name: "DviInspectionItemId",
                table: "RepairEstimateLines");
        }
    }
}
