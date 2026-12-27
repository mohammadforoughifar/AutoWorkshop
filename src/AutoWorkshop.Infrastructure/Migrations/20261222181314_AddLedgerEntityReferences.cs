using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLedgerEntityReferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_InventoryLedgerEntries_WarehouseId",
                table: "InventoryLedgerEntries",
                column: "WarehouseId");

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryLedgerEntries_Parts_PartId",
                table: "InventoryLedgerEntries",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryLedgerEntries_Warehouses_WarehouseId",
                table: "InventoryLedgerEntries",
                column: "WarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InventoryLedgerEntries_Parts_PartId",
                table: "InventoryLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryLedgerEntries_Warehouses_WarehouseId",
                table: "InventoryLedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_InventoryLedgerEntries_WarehouseId",
                table: "InventoryLedgerEntries");
        }
    }
}
