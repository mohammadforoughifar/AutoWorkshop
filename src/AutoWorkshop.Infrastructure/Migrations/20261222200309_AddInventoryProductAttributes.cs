using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInventoryProductAttributes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InventoryProductAttributes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ValueType = table.Column<int>(type: "int", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CategoryId = table.Column<int>(type: "int", nullable: true),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    ShowInList = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryProductAttributes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InventoryProductAttributes_PartCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "PartCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "InventoryProductAttributeOptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AttributeId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryProductAttributeOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InventoryProductAttributeOptions_InventoryProductAttributes_AttributeId",
                        column: x => x.AttributeId,
                        principalTable: "InventoryProductAttributes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InventoryProductAttributeValues",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PartId = table.Column<int>(type: "int", nullable: false),
                    AttributeId = table.Column<int>(type: "int", nullable: false),
                    OptionId = table.Column<int>(type: "int", nullable: true),
                    TextValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NumberValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BoolValue = table.Column<bool>(type: "bit", nullable: true),
                    DateValue = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryProductAttributeValues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InventoryProductAttributeValues_InventoryProductAttributeOptions_OptionId",
                        column: x => x.OptionId,
                        principalTable: "InventoryProductAttributeOptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_InventoryProductAttributeValues_InventoryProductAttributes_AttributeId",
                        column: x => x.AttributeId,
                        principalTable: "InventoryProductAttributes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.NoAction);
                    table.ForeignKey(
                        name: "FK_InventoryProductAttributeValues_Parts_PartId",
                        column: x => x.PartId,
                        principalTable: "Parts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProductAttributeOptions_AttributeId",
                table: "InventoryProductAttributeOptions",
                column: "AttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProductAttributes_CategoryId",
                table: "InventoryProductAttributes",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProductAttributes_Name",
                table: "InventoryProductAttributes",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProductAttributeValues_AttributeId",
                table: "InventoryProductAttributeValues",
                column: "AttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProductAttributeValues_OptionId",
                table: "InventoryProductAttributeValues",
                column: "OptionId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryProductAttributeValues_PartId_AttributeId",
                table: "InventoryProductAttributeValues",
                columns: new[] { "PartId", "AttributeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InventoryProductAttributeValues");

            migrationBuilder.DropTable(
                name: "InventoryProductAttributeOptions");

            migrationBuilder.DropTable(
                name: "InventoryProductAttributes");
        }
    }
}
