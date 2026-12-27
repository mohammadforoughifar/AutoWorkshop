using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInventoryDefinitions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                table: "Parts",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InventoryDocumentTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    RequiresSourceWarehouse = table.Column<bool>(type: "bit", nullable: false),
                    RequiresDestinationWarehouse = table.Column<bool>(type: "bit", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryDocumentTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PartCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    ParentId = table.Column<int>(type: "int", nullable: true),
                    MinStockLevel = table.Column<int>(type: "int", nullable: false),
                    MaxStockLevel = table.Column<int>(type: "int", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartCategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartCategories_PartCategories_ParentId",
                        column: x => x.ParentId,
                        principalTable: "PartCategories",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Warehouses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    AllowNegativeStock = table.Column<bool>(type: "bit", nullable: false),
                    CostingMethod = table.Column<int>(type: "int", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Warehouses", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "InventoryDocumentTypes",
                columns: new[] { "Id", "Code", "IsActive", "IsSystem", "Kind", "Name", "RequiresDestinationWarehouse", "RequiresSourceWarehouse", "SortOrder" },
                values: new object[,]
                {
                    { 1, "OPENING", true, true, 0, "افتتاحیه", true, false, 10 },
                    { 2, "RECEIPT", true, true, 1, "رسید انبار", true, false, 20 },
                    { 3, "ISSUE", true, true, 2, "حواله خروج", false, true, 30 },
                    { 4, "TRANSFER", true, true, 3, "انتقال بین انبارها", true, true, 40 },
                    { 5, "ADJUSTMENT", true, true, 4, "تعدیل موجودی", true, false, 50 },
                    { 6, "RETURN", true, true, 5, "رسید برگشت", true, false, 60 }
                });

            migrationBuilder.InsertData(
                table: "Warehouses",
                columns: new[] { "Id", "AllowNegativeStock", "Code", "CostingMethod", "CreatedAt", "Description", "IsActive", "IsDefault", "Name" },
                values: new object[] { 1, false, "MAIN", 0, new DateTime(2026, 12, 22, 0, 0, 0, 0, DateTimeKind.Utc), "انبار پیش‌فرض تعمیرگاه", true, true, "انبار اصلی" });

            if (ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite")
            {
                migrationBuilder.Sql("""
                    INSERT INTO PartCategories (Code, Name, MinStockLevel, SortOrder, IsActive)
                    SELECT 'LEGACY-' || ROW_NUMBER() OVER (ORDER BY LegacyName), LegacyName, 0, 0, 1
                    FROM (SELECT DISTINCT trim(Category) AS LegacyName FROM Parts WHERE Category IS NOT NULL AND trim(Category) <> '');
                    UPDATE Parts SET CategoryId = (SELECT Id FROM PartCategories c WHERE c.Name = trim(Parts.Category) AND c.Code LIKE 'LEGACY-%')
                    WHERE Category IS NOT NULL AND trim(Category) <> '';
                    """);
            }
            else
            {
                migrationBuilder.Sql("""
                    INSERT INTO dbo.PartCategories (Code, Name, MinStockLevel, SortOrder, IsActive)
                    SELECT CONCAT('LEGACY-', ROW_NUMBER() OVER (ORDER BY LegacyName)), LegacyName, 0, 0, 1
                    FROM (SELECT DISTINCT LTRIM(RTRIM(Category)) AS LegacyName FROM dbo.Parts WHERE Category IS NOT NULL AND LTRIM(RTRIM(Category)) <> '') categories;
                    UPDATE p SET CategoryId = c.Id FROM dbo.Parts p JOIN dbo.PartCategories c ON c.Name = LTRIM(RTRIM(p.Category)) AND c.Code LIKE 'LEGACY-%'
                    WHERE p.Category IS NOT NULL AND LTRIM(RTRIM(p.Category)) <> '';
                    """);
            }

            migrationBuilder.CreateIndex(
                name: "IX_Parts_CategoryId",
                table: "Parts",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryDocumentTypes_Code",
                table: "InventoryDocumentTypes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartCategories_Code",
                table: "PartCategories",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartCategories_ParentId",
                table: "PartCategories",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_Code",
                table: "Warehouses",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_IsDefault",
                table: "Warehouses",
                column: "IsDefault",
                unique: true,
                filter: "[IsDefault] = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_Parts_PartCategories_CategoryId",
                table: "Parts",
                column: "CategoryId",
                principalTable: "PartCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Parts_PartCategories_CategoryId",
                table: "Parts");

            migrationBuilder.DropTable(
                name: "InventoryDocumentTypes");

            migrationBuilder.DropTable(
                name: "PartCategories");

            migrationBuilder.DropTable(
                name: "Warehouses");

            migrationBuilder.DropIndex(
                name: "IX_Parts_CategoryId",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "Parts");
        }
    }
}
