using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkshopJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkshopJobs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReceptionId = table.Column<int>(type: "int", nullable: false),
                    WorkOrderId = table.Column<int>(type: "int", nullable: true),
                    RepairEstimateId = table.Column<int>(type: "int", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    DeferredReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SourceJobId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DeferredAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TransferredAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkshopJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkshopJobs_Receptions_ReceptionId",
                        column: x => x.ReceptionId,
                        principalTable: "Receptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkshopJobs_RepairEstimates_RepairEstimateId",
                        column: x => x.RepairEstimateId,
                        principalTable: "RepairEstimates",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WorkshopJobs_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WorkshopJobs_WorkshopJobs_SourceJobId",
                        column: x => x.SourceJobId,
                        principalTable: "WorkshopJobs",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WorkshopJobLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobId = table.Column<int>(type: "int", nullable: false),
                    SourceEstimateLineId = table.Column<int>(type: "int", nullable: true),
                    SourceServiceId = table.Column<int>(type: "int", nullable: true),
                    SourcePartRequestId = table.Column<int>(type: "int", nullable: true),
                    PartId = table.Column<int>(type: "int", nullable: true),
                    LineType = table.Column<int>(type: "int", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    UnitCostPrice = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    ActualQuantity = table.Column<int>(type: "int", nullable: false),
                    ActualUnitPrice = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    ActualUnitCostPrice = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    IsPriceLocked = table.Column<bool>(type: "bit", nullable: false),
                    IsTransferredSnapshot = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkshopJobLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkshopJobLines_WorkshopJobs_JobId",
                        column: x => x.JobId,
                        principalTable: "WorkshopJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkshopJobLines_JobId",
                table: "WorkshopJobLines",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkshopJobLines_SourcePartRequestId",
                table: "WorkshopJobLines",
                column: "SourcePartRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkshopJobLines_SourceServiceId",
                table: "WorkshopJobLines",
                column: "SourceServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkshopJobs_ReceptionId",
                table: "WorkshopJobs",
                column: "ReceptionId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkshopJobs_RepairEstimateId",
                table: "WorkshopJobs",
                column: "RepairEstimateId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkshopJobs_SourceJobId",
                table: "WorkshopJobs",
                column: "SourceJobId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkshopJobs_WorkOrderId",
                table: "WorkshopJobs",
                column: "WorkOrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkshopJobLines");

            migrationBuilder.DropTable(
                name: "WorkshopJobs");
        }
    }
}
