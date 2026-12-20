using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PartRequestPricingAndReturns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ReturnedQuantity",
                table: "PartRequests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitPrice",
                table: "PartRequests",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReturnedQuantity",
                table: "PartRequests");

            migrationBuilder.DropColumn(
                name: "UnitPrice",
                table: "PartRequests");
        }
    }
}
