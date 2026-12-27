using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations;

[DbContext(typeof(WorkshopDbContext))]
[Migration("20261222190000_SeedInventoryCutoverBalances")]
public partial class SeedInventoryCutoverBalances : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM dbo.Parts WHERE StockQuantity < 0)
                THROW 51001, 'Inventory cutover blocked: negative legacy part stock exists.', 1;
            DECLARE @now datetime2 = SYSUTCDATETIME();
            DECLARE @docId int;
            SELECT @docId = Id FROM dbo.InventoryDocuments WHERE Number = 'OPEN-CUTOVER';
            IF @docId IS NULL AND EXISTS (SELECT 1 FROM dbo.Parts WHERE StockQuantity > 0)
            BEGIN
                INSERT INTO dbo.InventoryDocuments (Number, DocumentTypeId, Kind, Status, DocumentDate,
                    SourceWarehouseId, DestinationWarehouseId, Reference, Note, CreatedBy, CreatedAt, PostedBy, PostedAt)
                VALUES ('OPEN-CUTOVER', 1, 0, 1, @now, NULL, 1, 'CUTOVER',
                    'Opening snapshot: legacy quantity; historical cost intentionally unknown', 'Migration', @now, 'Migration', @now);
                SET @docId = SCOPE_IDENTITY();
            END;
            INSERT INTO dbo.InventoryStocks (PartId, WarehouseId, Quantity, InventoryValue, UpdatedAt)
            SELECT p.Id, 1, CAST(p.StockQuantity AS decimal(18,3)), 0, @now
            FROM dbo.Parts p
            WHERE NOT EXISTS (SELECT 1 FROM dbo.InventoryStocks s WHERE s.PartId = p.Id AND s.WarehouseId = 1);
            IF @docId IS NOT NULL
            BEGIN
                INSERT INTO dbo.InventoryDocumentLines (DocumentId, PartId, PartRequestId, Quantity, UnitCost, SalePriceSnapshot, Note)
                SELECT @docId, p.Id, NULL, CAST(p.StockQuantity AS decimal(18,3)), 0, NULL, 'Legacy opening quantity'
                FROM dbo.Parts p
                WHERE p.StockQuantity > 0
                  AND NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLines l WHERE l.DocumentId = @docId AND l.PartId = p.Id);
                INSERT INTO dbo.InventoryLedgerEntries (DocumentId, DocumentLineId, PartId, WarehouseId, QuantityChange,
                    UnitCost, ValueChange, BalanceQuantityAfter, BalanceValueAfter, CreatedAt)
                SELECT @docId, l.Id, l.PartId, 1, l.Quantity, 0, 0, l.Quantity, 0, @now
                FROM dbo.InventoryDocumentLines l
                WHERE l.DocumentId = @docId
                  AND NOT EXISTS (SELECT 1 FROM dbo.InventoryLedgerEntries e WHERE e.DocumentLineId = l.Id AND e.WarehouseId = 1);
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Cutover baseline is historical stock state. Destructive rollback is deliberately unsupported.
        throw new InvalidOperationException("Inventory cutover baseline cannot be automatically rolled back; use a reviewed compensating migration.");
    }
}
