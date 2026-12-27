using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LinkInventoryLinesToPartRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PartRequestId",
                table: "InventoryDocumentLines",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryDocumentLines_PartRequestId",
                table: "InventoryDocumentLines",
                column: "PartRequestId");

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryDocumentLines_PartRequests_PartRequestId",
                table: "InventoryDocumentLines",
                column: "PartRequestId",
                principalTable: "PartRequests",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InventoryDocumentLines_PartRequests_PartRequestId",
                table: "InventoryDocumentLines");

            migrationBuilder.DropIndex(
                name: "IX_InventoryDocumentLines_PartRequestId",
                table: "InventoryDocumentLines");

            migrationBuilder.DropColumn(
                name: "PartRequestId",
                table: "InventoryDocumentLines");
        }
    }
}
