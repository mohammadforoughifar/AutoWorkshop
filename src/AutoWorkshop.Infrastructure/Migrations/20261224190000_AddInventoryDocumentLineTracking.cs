using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInventoryDocumentLineTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BatchNumber",
                table: "InventoryDocumentLines",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiryDate",
                table: "InventoryDocumentLines",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SerialNumber",
                table: "InventoryDocumentLines",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryDocumentLines_PartId_SerialNumber",
                table: "InventoryDocumentLines",
                columns: new[] { "PartId", "SerialNumber" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_InventoryDocumentLines_PartId_SerialNumber",
                table: "InventoryDocumentLines");

            migrationBuilder.DropColumn(name: "BatchNumber", table: "InventoryDocumentLines");
            migrationBuilder.DropColumn(name: "ExpiryDate", table: "InventoryDocumentLines");
            migrationBuilder.DropColumn(name: "SerialNumber", table: "InventoryDocumentLines");
        }
    }
}
