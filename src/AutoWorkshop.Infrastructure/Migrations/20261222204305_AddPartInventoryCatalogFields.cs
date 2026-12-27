using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPartInventoryCatalogFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Barcode",
                table: "Parts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Parts",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EnName",
                table: "Parts",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Height",
                table: "Parts",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Length",
                table: "Parts",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MaxStock",
                table: "Parts",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinOrderQty",
                table: "Parts",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Model",
                table: "Parts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "Parts",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PartNumber",
                table: "Parts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ReorderPoint",
                table: "Parts",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "SecondUnit",
                table: "Parts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShelfLifeDays",
                table: "Parts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TrackBatch",
                table: "Parts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TrackExpiry",
                table: "Parts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TrackSerial",
                table: "Parts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitFactor",
                table: "Parts",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Weight",
                table: "Parts",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Width",
                table: "Parts",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Parts_Barcode",
                table: "Parts",
                column: "Barcode");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Parts_Barcode",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Barcode",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "EnName",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Height",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Length",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "MaxStock",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "MinOrderQty",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Model",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "PartNumber",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "ReorderPoint",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "SecondUnit",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "ShelfLifeDays",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "TrackBatch",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "TrackExpiry",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "TrackSerial",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "UnitFactor",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Weight",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Width",
                table: "Parts");
        }
    }
}
