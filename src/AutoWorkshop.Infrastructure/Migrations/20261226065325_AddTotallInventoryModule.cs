using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTotallInventoryModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TotallInvDocTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Nature = table.Column<int>(type: "int", nullable: false),
                    IsTransfer = table.Column<bool>(type: "bit", nullable: false),
                    RequiresParty = table.Column<bool>(type: "bit", nullable: false),
                    RequiresPrice = table.Column<bool>(type: "bit", nullable: false),
                    NumberPrefix = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Color = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Icon = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallInvDocTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TotallParties",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Mobile = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    TaxId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallParties", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TotallProductCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ParentId = table.Column<int>(type: "int", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Valuation = table.Column<int>(type: "int", nullable: true),
                    IsVatIncluded = table.Column<bool>(type: "bit", nullable: true),
                    VatRate = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallProductCategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TotallProductCategories_TotallProductCategories_ParentId",
                        column: x => x.ParentId,
                        principalTable: "TotallProductCategories",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TotallWarehouses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Address = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    KeeperName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    AllowNegative = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallWarehouses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TotallWarehousingSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CostingMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AllowNegativeStock = table.Column<bool>(type: "bit", nullable: false),
                    DefaultVatRate = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DefaultDutyRate = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CategoryCodeLength = table.Column<int>(type: "int", nullable: false),
                    ProductCodeLength = table.Column<int>(type: "int", nullable: false),
                    AutoCodeFromCategory = table.Column<bool>(type: "bit", nullable: false),
                    CodeDelimiter = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallWarehousingSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TotallProductAttributes",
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
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallProductAttributes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TotallProductAttributes_TotallProductCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "TotallProductCategories",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TotallInvDocs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Number = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DocTypeId = table.Column<int>(type: "int", nullable: false),
                    WarehouseId = table.Column<int>(type: "int", nullable: false),
                    CounterWarehouseId = table.Column<int>(type: "int", nullable: true),
                    PartyId = table.Column<int>(type: "int", nullable: true),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RefNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TotalQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    TotalValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConfirmedBy = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ConfirmedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallInvDocs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TotallInvDocs_TotallInvDocTypes_DocTypeId",
                        column: x => x.DocTypeId,
                        principalTable: "TotallInvDocTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TotallInvDocs_TotallWarehouses_CounterWarehouseId",
                        column: x => x.CounterWarehouseId,
                        principalTable: "TotallWarehouses",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TotallInvDocs_TotallWarehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "TotallWarehouses",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TotallProducts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EnName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Unit = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SecondUnit = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    UnitFactor = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CategoryId = table.Column<int>(type: "int", nullable: true),
                    Barcode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Brand = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PartNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsService = table.Column<bool>(type: "bit", nullable: false),
                    PurchasePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SalePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Valuation = table.Column<int>(type: "int", nullable: true),
                    SalePrice2 = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    TaxUnitCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    IsVatIncluded = table.Column<bool>(type: "bit", nullable: false),
                    VatRate = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    InvoiceVatValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    DutyRate = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    OtherTaxRate = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    CustomsCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CountryOfOrigin = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    WarehouseId = table.Column<int>(type: "int", nullable: true),
                    ReorderPoint = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    MaxStock = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    MinOrderQty = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    ShelfCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TrackBatch = table.Column<bool>(type: "bit", nullable: false),
                    TrackSerial = table.Column<bool>(type: "bit", nullable: false),
                    TrackExpiry = table.Column<bool>(type: "bit", nullable: false),
                    ShelfLifeDays = table.Column<int>(type: "int", nullable: true),
                    Weight = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    Length = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    Width = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    Height = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImageUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallProducts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TotallProducts_TotallProductCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "TotallProductCategories",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TotallProducts_TotallWarehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "TotallWarehouses",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TotallProductAttributeOptions",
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
                    table.PrimaryKey("PK_TotallProductAttributeOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TotallProductAttributeOptions_TotallProductAttributes_AttributeId",
                        column: x => x.AttributeId,
                        principalTable: "TotallProductAttributes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TotallInvDocLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DocId = table.Column<int>(type: "int", nullable: false),
                    RowNo = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Discount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsVatIncluded = table.Column<bool>(type: "bit", nullable: false),
                    VatRate = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    VatAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BatchNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SerialNo = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ExpiryDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    OutCost = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallInvDocLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TotallInvDocLines_TotallInvDocs_DocId",
                        column: x => x.DocId,
                        principalTable: "TotallInvDocs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TotallInvDocLines_TotallProducts_ProductId",
                        column: x => x.ProductId,
                        principalTable: "TotallProducts",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TotallInvStocks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    WarehouseId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AvgCost = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallInvStocks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TotallInvStocks_TotallProducts_ProductId",
                        column: x => x.ProductId,
                        principalTable: "TotallProducts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TotallInvStocks_TotallWarehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "TotallWarehouses",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TotallProductAttributeValues",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    AttributeId = table.Column<int>(type: "int", nullable: false),
                    OptionId = table.Column<int>(type: "int", nullable: true),
                    TextValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NumberValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BoolValue = table.Column<bool>(type: "bit", nullable: true),
                    DateValue = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallProductAttributeValues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TotallProductAttributeValues_TotallProductAttributeOptions_OptionId",
                        column: x => x.OptionId,
                        principalTable: "TotallProductAttributeOptions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TotallProductAttributeValues_TotallProductAttributes_AttributeId",
                        column: x => x.AttributeId,
                        principalTable: "TotallProductAttributes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TotallProductAttributeValues_TotallProducts_ProductId",
                        column: x => x.ProductId,
                        principalTable: "TotallProducts",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TotallInvLedger",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    WarehouseId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DocId = table.Column<int>(type: "int", nullable: false),
                    DocLineId = table.Column<int>(type: "int", nullable: false),
                    DocTypeId = table.Column<int>(type: "int", nullable: false),
                    Nature = table.Column<int>(type: "int", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    QtyIn = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    QtyOut = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    ValueIn = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ValueOut = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BalanceQty = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    BalanceValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RemainingQty = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Seq = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TotallInvLedger", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TotallInvLedger_TotallInvDocLines_DocLineId",
                        column: x => x.DocLineId,
                        principalTable: "TotallInvDocLines",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TotallInvLedger_TotallInvDocTypes_DocTypeId",
                        column: x => x.DocTypeId,
                        principalTable: "TotallInvDocTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TotallInvLedger_TotallInvDocs_DocId",
                        column: x => x.DocId,
                        principalTable: "TotallInvDocs",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TotallInvLedger_TotallProducts_ProductId",
                        column: x => x.ProductId,
                        principalTable: "TotallProducts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TotallInvLedger_TotallWarehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "TotallWarehouses",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvDocLines_DocId",
                table: "TotallInvDocLines",
                column: "DocId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvDocLines_ProductId",
                table: "TotallInvDocLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvDocs_CounterWarehouseId",
                table: "TotallInvDocs",
                column: "CounterWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvDocs_DocTypeId",
                table: "TotallInvDocs",
                column: "DocTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvDocs_Number",
                table: "TotallInvDocs",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvDocs_Status_Date",
                table: "TotallInvDocs",
                columns: new[] { "Status", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvDocs_WarehouseId",
                table: "TotallInvDocs",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvDocTypes_Code",
                table: "TotallInvDocTypes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvLedger_DocId",
                table: "TotallInvLedger",
                column: "DocId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvLedger_DocLineId",
                table: "TotallInvLedger",
                column: "DocLineId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvLedger_DocTypeId",
                table: "TotallInvLedger",
                column: "DocTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvLedger_ProductId_WarehouseId_Date",
                table: "TotallInvLedger",
                columns: new[] { "ProductId", "WarehouseId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvLedger_WarehouseId",
                table: "TotallInvLedger",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvStocks_ProductId_WarehouseId",
                table: "TotallInvStocks",
                columns: new[] { "ProductId", "WarehouseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TotallInvStocks_WarehouseId",
                table: "TotallInvStocks",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallParties_Type_Name",
                table: "TotallParties",
                columns: new[] { "Type", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_TotallProductAttributeOptions_AttributeId",
                table: "TotallProductAttributeOptions",
                column: "AttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallProductAttributes_CategoryId_SortOrder",
                table: "TotallProductAttributes",
                columns: new[] { "CategoryId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_TotallProductAttributeValues_AttributeId",
                table: "TotallProductAttributeValues",
                column: "AttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallProductAttributeValues_OptionId",
                table: "TotallProductAttributeValues",
                column: "OptionId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallProductAttributeValues_ProductId_AttributeId",
                table: "TotallProductAttributeValues",
                columns: new[] { "ProductId", "AttributeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TotallProductCategories_Code",
                table: "TotallProductCategories",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "IX_TotallProductCategories_ParentId",
                table: "TotallProductCategories",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallProducts_CategoryId",
                table: "TotallProducts",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallProducts_CompanyId_Code",
                table: "TotallProducts",
                columns: new[] { "CompanyId", "Code" });

            migrationBuilder.CreateIndex(
                name: "IX_TotallProducts_WarehouseId",
                table: "TotallProducts",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_TotallWarehouses_Code",
                table: "TotallWarehouses",
                column: "Code");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TotallInvLedger");

            migrationBuilder.DropTable(
                name: "TotallInvStocks");

            migrationBuilder.DropTable(
                name: "TotallParties");

            migrationBuilder.DropTable(
                name: "TotallProductAttributeValues");

            migrationBuilder.DropTable(
                name: "TotallWarehousingSettings");

            migrationBuilder.DropTable(
                name: "TotallInvDocLines");

            migrationBuilder.DropTable(
                name: "TotallProductAttributeOptions");

            migrationBuilder.DropTable(
                name: "TotallInvDocs");

            migrationBuilder.DropTable(
                name: "TotallProducts");

            migrationBuilder.DropTable(
                name: "TotallProductAttributes");

            migrationBuilder.DropTable(
                name: "TotallInvDocTypes");

            migrationBuilder.DropTable(
                name: "TotallWarehouses");

            migrationBuilder.DropTable(
                name: "TotallProductCategories");

        }
    }
}
