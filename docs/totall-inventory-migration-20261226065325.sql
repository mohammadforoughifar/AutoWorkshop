-- AutoPro Totall inventory schema migration (SQL Server)
-- Generated from EF Core migration 20261226065325_AddTotallInventoryModule.
-- Review the target database and __EFMigrationsHistory before execution.
-- Apply only when the database is at migration 20261224190000_AddInventoryDocumentLineTracking.
-- This script only creates Totall-prefixed tables/indexes; it does not alter existing AutoPro tables.

BEGIN TRANSACTION;
GO

CREATE TABLE [TotallInvDocTypes] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(30) NOT NULL,
    [Name] nvarchar(120) NOT NULL,
    [Nature] int NOT NULL,
    [IsTransfer] bit NOT NULL,
    [RequiresParty] bit NOT NULL,
    [RequiresPrice] bit NOT NULL,
    [NumberPrefix] nvarchar(10) NULL,
    [Color] nvarchar(30) NULL,
    [Icon] nvarchar(50) NULL,
    [IsSystem] bit NOT NULL,
    [IsActive] bit NOT NULL,
    [SortOrder] int NOT NULL,
    [Description] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_TotallInvDocTypes] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [TotallParties] (
    [Id] int NOT NULL IDENTITY,
    [Type] int NOT NULL,
    [Name] nvarchar(180) NOT NULL,
    [Phone] nvarchar(30) NULL,
    [Mobile] nvarchar(30) NULL,
    [Address] nvarchar(300) NULL,
    [TaxId] nvarchar(50) NULL,
    [PostalCode] nvarchar(20) NULL,
    [Note] nvarchar(max) NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_TotallParties] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [TotallProductCategories] (
    [Id] int NOT NULL IDENTITY,
    [CompanyId] int NULL,
    [Name] nvarchar(100) NOT NULL,
    [Code] nvarchar(30) NULL,
    [ParentId] int NULL,
    [Description] nvarchar(max) NULL,
    [IsActive] bit NOT NULL,
    [SortOrder] int NOT NULL,
    [Valuation] int NULL,
    [IsVatIncluded] bit NULL,
    [VatRate] decimal(6,2) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_TotallProductCategories] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TotallProductCategories_TotallProductCategories_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [TotallProductCategories] ([Id])
);
GO

CREATE TABLE [TotallWarehouses] (
    [Id] int NOT NULL IDENTITY,
    [CompanyId] int NULL,
    [Code] nvarchar(30) NULL,
    [Name] nvarchar(150) NOT NULL,
    [Kind] int NOT NULL,
    [Address] nvarchar(250) NULL,
    [Phone] nvarchar(50) NULL,
    [KeeperName] nvarchar(120) NULL,
    [IsDefault] bit NOT NULL,
    [AllowNegative] bit NOT NULL,
    [IsActive] bit NOT NULL,
    [Note] nvarchar(max) NULL,
    CONSTRAINT [PK_TotallWarehouses] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [TotallWarehousingSettings] (
    [Id] int NOT NULL IDENTITY,
    [CostingMethod] nvarchar(20) NOT NULL,
    [AllowNegativeStock] bit NOT NULL,
    [DefaultVatRate] decimal(18,2) NOT NULL,
    [DefaultDutyRate] decimal(18,2) NOT NULL,
    [CategoryCodeLength] int NOT NULL,
    [ProductCodeLength] int NOT NULL,
    [AutoCodeFromCategory] bit NOT NULL,
    [CodeDelimiter] nvarchar(10) NOT NULL,
    CONSTRAINT [PK_TotallWarehousingSettings] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [TotallProductAttributes] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(120) NOT NULL,
    [Code] nvarchar(50) NULL,
    [ValueType] int NOT NULL,
    [Unit] nvarchar(50) NULL,
    [CategoryId] int NULL,
    [IsRequired] bit NOT NULL,
    [ShowInList] bit NOT NULL,
    [SortOrder] int NOT NULL,
    [IsActive] bit NOT NULL,
    [Description] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_TotallProductAttributes] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TotallProductAttributes_TotallProductCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [TotallProductCategories] ([Id])
);
GO

CREATE TABLE [TotallInvDocs] (
    [Id] int NOT NULL IDENTITY,
    [Number] nvarchar(30) NOT NULL,
    [DocTypeId] int NOT NULL,
    [WarehouseId] int NOT NULL,
    [CounterWarehouseId] int NULL,
    [PartyId] int NULL,
    [Date] datetime2 NOT NULL,
    [RefNumber] nvarchar(50) NULL,
    [Description] nvarchar(max) NULL,
    [Status] int NOT NULL,
    [TotalQuantity] decimal(18,3) NOT NULL,
    [TotalValue] decimal(18,2) NOT NULL,
    [CreatedBy] nvarchar(80) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ConfirmedBy] nvarchar(80) NULL,
    [ConfirmedAt] datetime2 NULL,
    CONSTRAINT [PK_TotallInvDocs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TotallInvDocs_TotallInvDocTypes_DocTypeId] FOREIGN KEY ([DocTypeId]) REFERENCES [TotallInvDocTypes] ([Id]),
    CONSTRAINT [FK_TotallInvDocs_TotallWarehouses_CounterWarehouseId] FOREIGN KEY ([CounterWarehouseId]) REFERENCES [TotallWarehouses] ([Id]),
    CONSTRAINT [FK_TotallInvDocs_TotallWarehouses_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [TotallWarehouses] ([Id])
);
GO

CREATE TABLE [TotallProducts] (
    [Id] int NOT NULL IDENTITY,
    [CompanyId] int NULL,
    [Code] nvarchar(50) NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [EnName] nvarchar(200) NULL,
    [Unit] nvarchar(50) NOT NULL,
    [SecondUnit] nvarchar(50) NULL,
    [UnitFactor] decimal(18,4) NULL,
    [Category] nvarchar(100) NULL,
    [CategoryId] int NULL,
    [Barcode] nvarchar(100) NULL,
    [Brand] nvarchar(100) NULL,
    [Model] nvarchar(100) NULL,
    [PartNumber] nvarchar(100) NULL,
    [IsActive] bit NOT NULL,
    [IsService] bit NOT NULL,
    [PurchasePrice] decimal(18,2) NOT NULL,
    [SalePrice] decimal(18,2) NOT NULL,
    [Valuation] int NULL,
    [SalePrice2] decimal(18,2) NOT NULL,
    [TaxCode] nvarchar(20) NULL,
    [TaxUnitCode] nvarchar(20) NULL,
    [IsVatIncluded] bit NOT NULL,
    [VatRate] decimal(6,2) NOT NULL,
    [InvoiceVatValue] decimal(18,2) NULL,
    [DutyRate] decimal(6,2) NOT NULL,
    [OtherTaxRate] decimal(6,2) NOT NULL,
    [CustomsCode] nvarchar(30) NULL,
    [CountryOfOrigin] nvarchar(80) NULL,
    [WarehouseId] int NULL,
    [ReorderPoint] decimal(18,3) NOT NULL,
    [MaxStock] decimal(18,3) NOT NULL,
    [MinOrderQty] decimal(18,3) NOT NULL,
    [ShelfCode] nvarchar(50) NULL,
    [TrackBatch] bit NOT NULL,
    [TrackSerial] bit NOT NULL,
    [TrackExpiry] bit NOT NULL,
    [ShelfLifeDays] int NULL,
    [Weight] decimal(18,3) NULL,
    [Length] decimal(18,3) NULL,
    [Width] decimal(18,3) NULL,
    [Height] decimal(18,3) NULL,
    [Description] nvarchar(max) NULL,
    [Note] nvarchar(max) NULL,
    [ImageUrl] nvarchar(300) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_TotallProducts] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TotallProducts_TotallProductCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [TotallProductCategories] ([Id]),
    CONSTRAINT [FK_TotallProducts_TotallWarehouses_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [TotallWarehouses] ([Id])
);
GO

CREATE TABLE [TotallProductAttributeOptions] (
    [Id] int NOT NULL IDENTITY,
    [AttributeId] int NOT NULL,
    [Title] nvarchar(150) NOT NULL,
    [SortOrder] int NOT NULL,
    CONSTRAINT [PK_TotallProductAttributeOptions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TotallProductAttributeOptions_TotallProductAttributes_AttributeId] FOREIGN KEY ([AttributeId]) REFERENCES [TotallProductAttributes] ([Id])
);
GO

CREATE TABLE [TotallInvDocLines] (
    [Id] int NOT NULL IDENTITY,
    [DocId] int NOT NULL,
    [RowNo] int NOT NULL,
    [ProductId] int NOT NULL,
    [Quantity] decimal(18,3) NOT NULL,
    [UnitPrice] decimal(18,2) NOT NULL,
    [Discount] decimal(18,2) NOT NULL,
    [IsVatIncluded] bit NOT NULL,
    [VatRate] decimal(9,4) NOT NULL,
    [VatAmount] decimal(18,2) NOT NULL,
    [BatchNo] nvarchar(50) NULL,
    [SerialNo] nvarchar(80) NULL,
    [ExpiryDate] datetime2 NULL,
    [Description] nvarchar(300) NULL,
    [OutCost] decimal(18,4) NULL,
    CONSTRAINT [PK_TotallInvDocLines] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TotallInvDocLines_TotallInvDocs_DocId] FOREIGN KEY ([DocId]) REFERENCES [TotallInvDocs] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_TotallInvDocLines_TotallProducts_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [TotallProducts] ([Id])
);
GO

CREATE TABLE [TotallInvStocks] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [WarehouseId] int NOT NULL,
    [Quantity] decimal(18,3) NOT NULL,
    [Value] decimal(18,2) NOT NULL,
    [AvgCost] decimal(18,4) NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_TotallInvStocks] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TotallInvStocks_TotallProducts_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [TotallProducts] ([Id]),
    CONSTRAINT [FK_TotallInvStocks_TotallWarehouses_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [TotallWarehouses] ([Id])
);
GO

CREATE TABLE [TotallProductAttributeValues] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [AttributeId] int NOT NULL,
    [OptionId] int NULL,
    [TextValue] nvarchar(max) NULL,
    [NumberValue] decimal(18,4) NULL,
    [BoolValue] bit NULL,
    [DateValue] datetime2 NULL,
    CONSTRAINT [PK_TotallProductAttributeValues] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TotallProductAttributeValues_TotallProductAttributeOptions_OptionId] FOREIGN KEY ([OptionId]) REFERENCES [TotallProductAttributeOptions] ([Id]),
    CONSTRAINT [FK_TotallProductAttributeValues_TotallProductAttributes_AttributeId] FOREIGN KEY ([AttributeId]) REFERENCES [TotallProductAttributes] ([Id]),
    CONSTRAINT [FK_TotallProductAttributeValues_TotallProducts_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [TotallProducts] ([Id])
);
GO

CREATE TABLE [TotallInvLedger] (
    [Id] bigint NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [WarehouseId] int NOT NULL,
    [Date] datetime2 NOT NULL,
    [DocId] int NOT NULL,
    [DocLineId] int NOT NULL,
    [DocTypeId] int NOT NULL,
    [Nature] int NOT NULL,
    [Number] nvarchar(30) NOT NULL,
    [Description] nvarchar(300) NULL,
    [QtyIn] decimal(18,3) NOT NULL,
    [QtyOut] decimal(18,3) NOT NULL,
    [UnitCost] decimal(18,4) NOT NULL,
    [ValueIn] decimal(18,2) NOT NULL,
    [ValueOut] decimal(18,2) NOT NULL,
    [BalanceQty] decimal(18,3) NOT NULL,
    [BalanceValue] decimal(18,2) NOT NULL,
    [RemainingQty] decimal(18,3) NOT NULL,
    [Seq] int NOT NULL,
    CONSTRAINT [PK_TotallInvLedger] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TotallInvLedger_TotallInvDocLines_DocLineId] FOREIGN KEY ([DocLineId]) REFERENCES [TotallInvDocLines] ([Id]),
    CONSTRAINT [FK_TotallInvLedger_TotallInvDocTypes_DocTypeId] FOREIGN KEY ([DocTypeId]) REFERENCES [TotallInvDocTypes] ([Id]),
    CONSTRAINT [FK_TotallInvLedger_TotallInvDocs_DocId] FOREIGN KEY ([DocId]) REFERENCES [TotallInvDocs] ([Id]),
    CONSTRAINT [FK_TotallInvLedger_TotallProducts_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [TotallProducts] ([Id]),
    CONSTRAINT [FK_TotallInvLedger_TotallWarehouses_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [TotallWarehouses] ([Id])
);
GO

CREATE INDEX [IX_TotallInvDocLines_DocId] ON [TotallInvDocLines] ([DocId]);
GO

CREATE INDEX [IX_TotallInvDocLines_ProductId] ON [TotallInvDocLines] ([ProductId]);
GO

CREATE INDEX [IX_TotallInvDocs_CounterWarehouseId] ON [TotallInvDocs] ([CounterWarehouseId]);
GO

CREATE INDEX [IX_TotallInvDocs_DocTypeId] ON [TotallInvDocs] ([DocTypeId]);
GO

CREATE UNIQUE INDEX [IX_TotallInvDocs_Number] ON [TotallInvDocs] ([Number]);
GO

CREATE INDEX [IX_TotallInvDocs_Status_Date] ON [TotallInvDocs] ([Status], [Date]);
GO

CREATE INDEX [IX_TotallInvDocs_WarehouseId] ON [TotallInvDocs] ([WarehouseId]);
GO

CREATE UNIQUE INDEX [IX_TotallInvDocTypes_Code] ON [TotallInvDocTypes] ([Code]);
GO

CREATE INDEX [IX_TotallInvLedger_DocId] ON [TotallInvLedger] ([DocId]);
GO

CREATE INDEX [IX_TotallInvLedger_DocLineId] ON [TotallInvLedger] ([DocLineId]);
GO

CREATE INDEX [IX_TotallInvLedger_DocTypeId] ON [TotallInvLedger] ([DocTypeId]);
GO

CREATE INDEX [IX_TotallInvLedger_ProductId_WarehouseId_Date] ON [TotallInvLedger] ([ProductId], [WarehouseId], [Date]);
GO

CREATE INDEX [IX_TotallInvLedger_WarehouseId] ON [TotallInvLedger] ([WarehouseId]);
GO

CREATE UNIQUE INDEX [IX_TotallInvStocks_ProductId_WarehouseId] ON [TotallInvStocks] ([ProductId], [WarehouseId]);
GO

CREATE INDEX [IX_TotallInvStocks_WarehouseId] ON [TotallInvStocks] ([WarehouseId]);
GO

CREATE INDEX [IX_TotallParties_Type_Name] ON [TotallParties] ([Type], [Name]);
GO

CREATE INDEX [IX_TotallProductAttributeOptions_AttributeId] ON [TotallProductAttributeOptions] ([AttributeId]);
GO

CREATE INDEX [IX_TotallProductAttributes_CategoryId_SortOrder] ON [TotallProductAttributes] ([CategoryId], [SortOrder]);
GO

CREATE INDEX [IX_TotallProductAttributeValues_AttributeId] ON [TotallProductAttributeValues] ([AttributeId]);
GO

CREATE INDEX [IX_TotallProductAttributeValues_OptionId] ON [TotallProductAttributeValues] ([OptionId]);
GO

CREATE UNIQUE INDEX [IX_TotallProductAttributeValues_ProductId_AttributeId] ON [TotallProductAttributeValues] ([ProductId], [AttributeId]);
GO

CREATE INDEX [IX_TotallProductCategories_Code] ON [TotallProductCategories] ([Code]);
GO

CREATE INDEX [IX_TotallProductCategories_ParentId] ON [TotallProductCategories] ([ParentId]);
GO

CREATE INDEX [IX_TotallProducts_CategoryId] ON [TotallProducts] ([CategoryId]);
GO

CREATE INDEX [IX_TotallProducts_CompanyId_Code] ON [TotallProducts] ([CompanyId], [Code]);
GO

CREATE INDEX [IX_TotallProducts_WarehouseId] ON [TotallProducts] ([WarehouseId]);
GO

CREATE INDEX [IX_TotallWarehouses_Code] ON [TotallWarehouses] ([Code]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261226065325_AddTotallInventoryModule', N'8.0.8');
GO

COMMIT;
GO

