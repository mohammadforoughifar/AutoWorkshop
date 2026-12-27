using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInventoryDocumentReversalLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ReversalOfDocumentId",
                table: "InventoryDocuments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryDocuments_ReversalOfDocumentId",
                table: "InventoryDocuments",
                column: "ReversalOfDocumentId");

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryDocuments_InventoryDocuments_ReversalOfDocumentId",
                table: "InventoryDocuments",
                column: "ReversalOfDocumentId",
                principalTable: "InventoryDocuments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InventoryDocuments_InventoryDocuments_ReversalOfDocumentId",
                table: "InventoryDocuments");

            migrationBuilder.DropIndex(
                name: "IX_InventoryDocuments_ReversalOfDocumentId",
                table: "InventoryDocuments");

            migrationBuilder.DropColumn(
                name: "ReversalOfDocumentId",
                table: "InventoryDocuments");
        }
    }
}
