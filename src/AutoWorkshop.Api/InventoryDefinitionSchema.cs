using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace AutoWorkshop.Api;

/// <summary>
/// Compatibility repair for older SQLite development databases created with EnsureCreated.
/// SQL Server uses the formal EF migration. Re-entrant: safe on fresh and already-upgraded DBs.
/// </summary>
public static class InventoryDefinitionSchema
{
    public static async Task EnsureSqliteAsync(WorkshopDbContext db, bool runCutoverSnapshot)
    {
        if (!db.Database.IsSqlite()) return;

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS Warehouses (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL, Name TEXT NOT NULL,
                Description TEXT NULL, IsActive INTEGER NOT NULL, AllowNegativeStock INTEGER NOT NULL,
                CostingMethod INTEGER NOT NULL, IsDefault INTEGER NOT NULL, CreatedAt TEXT NOT NULL);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Warehouses_Code ON Warehouses(Code);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Warehouses_IsDefault ON Warehouses(IsDefault) WHERE IsDefault = 1;
            CREATE TABLE IF NOT EXISTS PartCategories (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL, Name TEXT NOT NULL,
                ParentId INTEGER NULL, MinStockLevel INTEGER NOT NULL, MaxStockLevel INTEGER NULL,
                SortOrder INTEGER NOT NULL, IsActive INTEGER NOT NULL,
                FOREIGN KEY (ParentId) REFERENCES PartCategories(Id) ON DELETE NO ACTION);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_PartCategories_Code ON PartCategories(Code);
            CREATE INDEX IF NOT EXISTS IX_PartCategories_ParentId ON PartCategories(ParentId);
            CREATE TABLE IF NOT EXISTS InventoryProductAttributes (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Code TEXT NULL,
                ValueType INTEGER NOT NULL, Unit TEXT NULL, CategoryId INTEGER NULL, IsRequired INTEGER NOT NULL,
                ShowInList INTEGER NOT NULL, SortOrder INTEGER NOT NULL, IsActive INTEGER NOT NULL,
                Description TEXT NULL, CreatedAt TEXT NOT NULL,
                FOREIGN KEY (CategoryId) REFERENCES PartCategories(Id) ON DELETE SET NULL);
            CREATE TABLE IF NOT EXISTS InventoryProductAttributeOptions (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, AttributeId INTEGER NOT NULL,
                Title TEXT NOT NULL, SortOrder INTEGER NOT NULL,
                FOREIGN KEY (AttributeId) REFERENCES InventoryProductAttributes(Id) ON DELETE CASCADE);
            CREATE TABLE IF NOT EXISTS InventoryProductAttributeValues (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, PartId INTEGER NOT NULL, AttributeId INTEGER NOT NULL,
                OptionId INTEGER NULL, TextValue TEXT NULL, NumberValue NUMERIC NULL, BoolValue INTEGER NULL, DateValue TEXT NULL,
                FOREIGN KEY (PartId) REFERENCES Parts(Id) ON DELETE CASCADE,
                FOREIGN KEY (AttributeId) REFERENCES InventoryProductAttributes(Id) ON DELETE CASCADE,
                FOREIGN KEY (OptionId) REFERENCES InventoryProductAttributeOptions(Id) ON DELETE SET NULL);
            CREATE INDEX IF NOT EXISTS IX_InventoryProductAttributes_Name ON InventoryProductAttributes(Name);
            CREATE INDEX IF NOT EXISTS IX_InventoryProductAttributes_CategoryId ON InventoryProductAttributes(CategoryId);
            CREATE INDEX IF NOT EXISTS IX_InventoryProductAttributeOptions_AttributeId ON InventoryProductAttributeOptions(AttributeId);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_InventoryProductAttributeValues_PartId_AttributeId ON InventoryProductAttributeValues(PartId, AttributeId);
            CREATE TABLE IF NOT EXISTS InventoryDocumentTypes (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL, Name TEXT NOT NULL,
                Kind INTEGER NOT NULL, RequiresSourceWarehouse INTEGER NOT NULL,
                RequiresDestinationWarehouse INTEGER NOT NULL, IsSystem INTEGER NOT NULL,
                IsActive INTEGER NOT NULL, SortOrder INTEGER NOT NULL);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_InventoryDocumentTypes_Code ON InventoryDocumentTypes(Code);
            CREATE TABLE IF NOT EXISTS InventoryDocuments (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Number TEXT NOT NULL, DocumentTypeId INTEGER NOT NULL,
                Kind INTEGER NOT NULL, Status INTEGER NOT NULL, DocumentDate TEXT NOT NULL, SourceWarehouseId INTEGER NULL,
                DestinationWarehouseId INTEGER NULL, Reference TEXT NULL, Note TEXT NULL, CreatedBy TEXT NOT NULL,
                CreatedAt TEXT NOT NULL, PostedBy TEXT NULL, PostedAt TEXT NULL,
                FOREIGN KEY (DocumentTypeId) REFERENCES InventoryDocumentTypes(Id) ON DELETE RESTRICT,
                FOREIGN KEY (SourceWarehouseId) REFERENCES Warehouses(Id) ON DELETE NO ACTION,
                FOREIGN KEY (DestinationWarehouseId) REFERENCES Warehouses(Id) ON DELETE NO ACTION);
            CREATE TABLE IF NOT EXISTS InventoryDocumentLines (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, DocumentId INTEGER NOT NULL, PartId INTEGER NOT NULL,
                PartRequestId INTEGER NULL, Quantity NUMERIC NOT NULL, UnitCost NUMERIC NOT NULL, SalePriceSnapshot NUMERIC NULL, Note TEXT NULL,
                FOREIGN KEY (DocumentId) REFERENCES InventoryDocuments(Id) ON DELETE CASCADE,
                FOREIGN KEY (PartId) REFERENCES Parts(Id) ON DELETE RESTRICT,
                FOREIGN KEY (PartRequestId) REFERENCES PartRequests(Id) ON DELETE NO ACTION);
            CREATE TABLE IF NOT EXISTS InventoryStocks (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, PartId INTEGER NOT NULL, WarehouseId INTEGER NOT NULL,
                Quantity NUMERIC NOT NULL, InventoryValue NUMERIC NOT NULL, IsOpeningValueReviewed INTEGER NOT NULL DEFAULT 0, UpdatedAt TEXT NOT NULL,
                FOREIGN KEY (PartId) REFERENCES Parts(Id) ON DELETE RESTRICT,
                FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id) ON DELETE RESTRICT);
            CREATE TABLE IF NOT EXISTS InventoryLedgerEntries (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, DocumentId INTEGER NOT NULL, DocumentLineId INTEGER NULL,
                PartId INTEGER NOT NULL, WarehouseId INTEGER NOT NULL, QuantityChange NUMERIC NOT NULL,
                UnitCost NUMERIC NOT NULL, ValueChange NUMERIC NOT NULL, BalanceQuantityAfter NUMERIC NOT NULL,
                BalanceValueAfter NUMERIC NOT NULL, CreatedAt TEXT NOT NULL,
                FOREIGN KEY (DocumentId) REFERENCES InventoryDocuments(Id) ON DELETE RESTRICT,
                FOREIGN KEY (DocumentLineId) REFERENCES InventoryDocumentLines(Id) ON DELETE NO ACTION,
                FOREIGN KEY (PartId) REFERENCES Parts(Id) ON DELETE RESTRICT,
                FOREIGN KEY (WarehouseId) REFERENCES Warehouses(Id) ON DELETE RESTRICT);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_InventoryDocuments_Number ON InventoryDocuments(Number);
            CREATE INDEX IF NOT EXISTS IX_InventoryDocuments_DocumentTypeId ON InventoryDocuments(DocumentTypeId);
            CREATE INDEX IF NOT EXISTS IX_InventoryDocuments_SourceWarehouseId ON InventoryDocuments(SourceWarehouseId);
            CREATE INDEX IF NOT EXISTS IX_InventoryDocuments_DestinationWarehouseId ON InventoryDocuments(DestinationWarehouseId);
            CREATE INDEX IF NOT EXISTS IX_InventoryDocuments_Status_DocumentDate ON InventoryDocuments(Status, DocumentDate);
            CREATE INDEX IF NOT EXISTS IX_InventoryDocumentLines_DocumentId ON InventoryDocumentLines(DocumentId);
            CREATE INDEX IF NOT EXISTS IX_InventoryDocumentLines_PartId ON InventoryDocumentLines(PartId);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_InventoryStocks_PartId_WarehouseId ON InventoryStocks(PartId, WarehouseId);
            CREATE INDEX IF NOT EXISTS IX_InventoryStocks_WarehouseId ON InventoryStocks(WarehouseId);
            CREATE INDEX IF NOT EXISTS IX_InventoryLedgerEntries_PartId_WarehouseId_CreatedAt ON InventoryLedgerEntries(PartId, WarehouseId, CreatedAt);
            CREATE INDEX IF NOT EXISTS IX_InventoryLedgerEntries_DocumentId ON InventoryLedgerEntries(DocumentId);
            CREATE INDEX IF NOT EXISTS IX_InventoryLedgerEntries_DocumentLineId ON InventoryLedgerEntries(DocumentLineId);
            INSERT OR IGNORE INTO Warehouses (Id, Code, Name, Description, IsActive, AllowNegativeStock, CostingMethod, IsDefault, CreatedAt)
              VALUES (1, 'MAIN', 'انبار اصلی', 'انبار پیش‌فرض تعمیرگاه', 1, 0, 0, 1, '2026-12-22T00:00:00Z');
            INSERT OR IGNORE INTO InventoryDocumentTypes (Id, Code, Name, Kind, RequiresSourceWarehouse, RequiresDestinationWarehouse, IsSystem, IsActive, SortOrder) VALUES
              (1, 'OPENING', 'افتتاحیه', 0, 0, 1, 1, 1, 10),
              (2, 'RECEIPT', 'رسید انبار', 1, 0, 1, 1, 1, 20),
              (3, 'ISSUE', 'حواله خروج', 2, 1, 0, 1, 1, 30),
              (4, 'TRANSFER', 'انتقال بین انبارها', 3, 1, 1, 1, 1, 40),
              (5, 'ADJUSTMENT', 'تعدیل موجودی', 4, 0, 1, 1, 1, 50),
              (6, 'RETURN', 'رسید برگشت', 5, 0, 1, 1, 1, 60);
            """);

        var conn = db.Database.GetDbConnection();
        var closeWhenDone = conn.State != ConnectionState.Open;
        if (closeWhenDone) await conn.OpenAsync();
        try
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var command = conn.CreateCommand())
            {
                command.CommandText = "PRAGMA table_info('Parts');";
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync()) columns.Add(reader.GetString(1));
            }

            if (!columns.Contains("CategoryId"))
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE Parts ADD COLUMN CategoryId INTEGER NULL;");

            var partColumnDefinitions = new (string Name, string Sql)[]
            {
                ("EnName", "TEXT NULL"), ("SecondUnit", "TEXT NULL"), ("UnitFactor", "NUMERIC NULL"),
                ("Model", "TEXT NULL"), ("PartNumber", "TEXT NULL"), ("Barcode", "TEXT NULL"),
                ("ReorderPoint", "NUMERIC NOT NULL DEFAULT 0"), ("MaxStock", "NUMERIC NOT NULL DEFAULT 0"),
                ("MinOrderQty", "NUMERIC NOT NULL DEFAULT 0"), ("TrackBatch", "INTEGER NOT NULL DEFAULT 0"),
                ("TrackSerial", "INTEGER NOT NULL DEFAULT 0"), ("TrackExpiry", "INTEGER NOT NULL DEFAULT 0"),
                ("ShelfLifeDays", "INTEGER NULL"), ("Weight", "NUMERIC NULL"), ("Length", "NUMERIC NULL"),
                ("Width", "NUMERIC NULL"), ("Height", "NUMERIC NULL"), ("Description", "TEXT NULL"), ("Note", "TEXT NULL")
            };
            // Column names and definitions come only from the source-controlled constant list above.
#pragma warning disable EF1002
            foreach (var (name, definition) in partColumnDefinitions)
                if (!columns.Contains(name)) await db.Database.ExecuteSqlRawAsync($"ALTER TABLE Parts ADD COLUMN {name} {definition};");
#pragma warning restore EF1002
            await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_Parts_Barcode ON Parts(Barcode);");

            var lineColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var lineCommand = conn.CreateCommand())
            {
                lineCommand.CommandText = "PRAGMA table_info('InventoryDocumentLines');";
                await using var lineReader = await lineCommand.ExecuteReaderAsync();
                while (await lineReader.ReadAsync()) lineColumns.Add(lineReader.GetString(1));
            }
            if (lineColumns.Count > 0 && !lineColumns.Contains("PartRequestId"))
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE InventoryDocumentLines ADD COLUMN PartRequestId INTEGER NULL;");
            var stockColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var stockCommand = conn.CreateCommand())
            {
                stockCommand.CommandText = "PRAGMA table_info('InventoryStocks');";
                await using var stockReader = await stockCommand.ExecuteReaderAsync();
                while (await stockReader.ReadAsync()) stockColumns.Add(stockReader.GetString(1));
            }
            if (stockColumns.Count > 0 && !stockColumns.Contains("IsOpeningValueReviewed"))
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE InventoryStocks ADD COLUMN IsOpeningValueReviewed INTEGER NOT NULL DEFAULT 0;");
            await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_InventoryDocumentLines_PartRequestId ON InventoryDocumentLines(PartRequestId);");

            await db.Database.ExecuteSqlRawAsync("""
                CREATE INDEX IF NOT EXISTS IX_Parts_CategoryId ON Parts(CategoryId);
                INSERT OR IGNORE INTO PartCategories (Code, Name, MinStockLevel, SortOrder, IsActive)
                SELECT 'LEGACY-' || ROW_NUMBER() OVER (ORDER BY LegacyName), LegacyName, 0, 0, 1
                FROM (SELECT DISTINCT trim(Category) AS LegacyName FROM Parts WHERE Category IS NOT NULL AND trim(Category) <> '');
                UPDATE Parts SET CategoryId = (SELECT Id FROM PartCategories c WHERE c.Name = trim(Parts.Category) AND c.Code LIKE 'LEGACY-%')
                WHERE CategoryId IS NULL AND Category IS NOT NULL AND trim(Category) <> '';
                """);

            if (runCutoverSnapshot)
            {
                if (await db.Parts.AnyAsync(p => p.StockQuantity < 0))
                    throw new InvalidOperationException("Inventory cutover blocked: negative legacy part stock exists.");
                await db.Database.ExecuteSqlRawAsync("""
                    INSERT OR IGNORE INTO InventoryStocks (PartId, WarehouseId, Quantity, InventoryValue, UpdatedAt)
                    SELECT Id, 1, StockQuantity, 0, datetime('now') FROM Parts;
                    INSERT INTO InventoryDocuments (Number, DocumentTypeId, Kind, Status, DocumentDate, DestinationWarehouseId,
                        Reference, Note, CreatedBy, CreatedAt, PostedBy, PostedAt)
                    SELECT 'OPEN-CUTOVER', 1, 0, 1, datetime('now'), 1, 'CUTOVER',
                        'Opening snapshot: legacy quantity; historical cost intentionally unknown', 'Migration', datetime('now'), 'Migration', datetime('now')
                    WHERE EXISTS (SELECT 1 FROM Parts WHERE StockQuantity > 0)
                      AND NOT EXISTS (SELECT 1 FROM InventoryDocuments WHERE Number = 'OPEN-CUTOVER');
                    INSERT INTO InventoryDocumentLines (DocumentId, PartId, PartRequestId, Quantity, UnitCost, SalePriceSnapshot, Note)
                    SELECT d.Id, p.Id, NULL, p.StockQuantity, 0, NULL, 'Legacy opening quantity'
                    FROM Parts p JOIN InventoryDocuments d ON d.Number = 'OPEN-CUTOVER'
                    WHERE p.StockQuantity > 0 AND NOT EXISTS
                      (SELECT 1 FROM InventoryDocumentLines l WHERE l.DocumentId = d.Id AND l.PartId = p.Id);
                    INSERT INTO InventoryLedgerEntries (DocumentId, DocumentLineId, PartId, WarehouseId, QuantityChange,
                        UnitCost, ValueChange, BalanceQuantityAfter, BalanceValueAfter, CreatedAt)
                    SELECT d.Id, l.Id, l.PartId, 1, l.Quantity, 0, 0, l.Quantity, 0, datetime('now')
                    FROM InventoryDocumentLines l JOIN InventoryDocuments d ON d.Id = l.DocumentId
                    WHERE d.Number = 'OPEN-CUTOVER' AND NOT EXISTS
                      (SELECT 1 FROM InventoryLedgerEntries e WHERE e.DocumentLineId = l.Id AND e.WarehouseId = 1);
                    """);
            }
        }
        finally
        {
            if (closeWhenDone) await conn.CloseAsync();
        }
    }
}
