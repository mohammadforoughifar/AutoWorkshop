using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations;

public partial class AddWorkOrderStationChecklists : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "StationChecklistJson",
            table: "WorkOrders",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<bool>(
            name: "StationChecklistInitialized",
            table: "WorkOrders",
            type: "bit",
            nullable: false,
            defaultValue: false);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "StationChecklistJson", table: "WorkOrders");
        migrationBuilder.DropColumn(name: "StationChecklistInitialized", table: "WorkOrders");
    }
}
