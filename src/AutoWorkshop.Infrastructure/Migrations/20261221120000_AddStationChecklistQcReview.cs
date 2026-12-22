using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations;

public partial class AddStationChecklistQcReview : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.WorkOrders', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.WorkOrders', N'ChecklistQcStatus') IS NULL
                    ALTER TABLE dbo.WorkOrders ADD ChecklistQcStatus int NOT NULL CONSTRAINT DF_WorkOrders_ChecklistQcStatus DEFAULT 0;
                IF OBJECT_ID(N'dbo.WorkOrders', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.WorkOrders', N'ChecklistQcReviewedBy') IS NULL
                    ALTER TABLE dbo.WorkOrders ADD ChecklistQcReviewedBy nvarchar(max) NULL;
                IF OBJECT_ID(N'dbo.WorkOrders', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.WorkOrders', N'ChecklistQcReviewedAt') IS NULL
                    ALTER TABLE dbo.WorkOrders ADD ChecklistQcReviewedAt datetime2 NULL;
                IF OBJECT_ID(N'dbo.WorkOrders', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.WorkOrders', N'ChecklistQcReviewNote') IS NULL
                    ALTER TABLE dbo.WorkOrders ADD ChecklistQcReviewNote nvarchar(max) NULL;
                """);
            return;
        }

        migrationBuilder.AddColumn<int>(
            name: "ChecklistQcStatus", table: "WorkOrders", type: "int", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<string>(
            name: "ChecklistQcReviewedBy", table: "WorkOrders", type: "nvarchar(max)", nullable: true);
        migrationBuilder.AddColumn<DateTime>(
            name: "ChecklistQcReviewedAt", table: "WorkOrders", type: "datetime2", nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "ChecklistQcReviewNote", table: "WorkOrders", type: "nvarchar(max)", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ChecklistQcStatus", table: "WorkOrders");
        migrationBuilder.DropColumn(name: "ChecklistQcReviewedBy", table: "WorkOrders");
        migrationBuilder.DropColumn(name: "ChecklistQcReviewedAt", table: "WorkOrders");
        migrationBuilder.DropColumn(name: "ChecklistQcReviewNote", table: "WorkOrders");
    }
}
