IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE [Customers] (
    [Id] int NOT NULL IDENTITY,
    [FullName] nvarchar(max) NOT NULL,
    [Mobile] nvarchar(max) NOT NULL,
    [NationalCode] nvarchar(max) NULL,
    [Address] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Customers] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [Parts] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(450) NOT NULL,
    [Name] nvarchar(max) NOT NULL,
    [Unit] nvarchar(max) NULL,
    [SalePrice] decimal(18,0) NOT NULL,
    [StockQuantity] int NOT NULL,
    CONSTRAINT [PK_Parts] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [Vehicles] (
    [Id] int NOT NULL IDENTITY,
    [PlateNumber] nvarchar(450) NOT NULL,
    [Vin] nvarchar(450) NULL,
    [Brand] nvarchar(max) NOT NULL,
    [Model] nvarchar(max) NOT NULL,
    [ProductionYear] int NULL,
    [Color] nvarchar(max) NULL,
    [EngineNumber] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Vehicles] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [WorkStations] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(max) NOT NULL,
    [Description] nvarchar(max) NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_WorkStations] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [InventoryTransactions] (
    [Id] int NOT NULL IDENTITY,
    [PartId] int NOT NULL,
    [QuantityChange] int NOT NULL,
    [BalanceAfter] int NOT NULL,
    [TransactionType] nvarchar(max) NOT NULL,
    [PartRequestId] int NULL,
    [CreatedAt] datetime2 NOT NULL,
    [Note] nvarchar(max) NULL,
    CONSTRAINT [PK_InventoryTransactions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_InventoryTransactions_Parts_PartId] FOREIGN KEY ([PartId]) REFERENCES [Parts] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [Receptions] (
    [Id] int NOT NULL IDENTITY,
    [ReceptionNumber] nvarchar(450) NOT NULL,
    [VehicleId] int NOT NULL,
    [ReceivedByCustomerId] int NOT NULL,
    [EntryAt] datetime2 NOT NULL,
    [ExitAt] datetime2 NULL,
    [MileageKm] int NOT NULL,
    [FuelLevelPercent] int NOT NULL,
    [CustomerDescription] nvarchar(max) NOT NULL,
    [AccompanyingItems] nvarchar(max) NOT NULL,
    [Status] int NOT NULL,
    CONSTRAINT [PK_Receptions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Receptions_Customers_ReceivedByCustomerId] FOREIGN KEY ([ReceivedByCustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Receptions_Vehicles_VehicleId] FOREIGN KEY ([VehicleId]) REFERENCES [Vehicles] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [VehicleOwnerships] (
    [Id] int NOT NULL IDENTITY,
    [VehicleId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [FromDate] datetime2 NOT NULL,
    [ToDate] datetime2 NULL,
    [TransferNote] nvarchar(max) NULL,
    CONSTRAINT [PK_VehicleOwnerships] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_VehicleOwnerships_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_VehicleOwnerships_Vehicles_VehicleId] FOREIGN KEY ([VehicleId]) REFERENCES [Vehicles] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [DamageMarkers] (
    [Id] int NOT NULL IDENTITY,
    [ReceptionId] int NOT NULL,
    [X] float NOT NULL,
    [Y] float NOT NULL,
    [Z] float NOT NULL,
    [NormalX] float NOT NULL,
    [NormalY] float NOT NULL,
    [NormalZ] float NOT NULL,
    [BodyPart] nvarchar(max) NOT NULL,
    [ViewName] nvarchar(max) NOT NULL,
    [DamageType] int NOT NULL,
    [Severity] int NOT NULL,
    [Description] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_DamageMarkers] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DamageMarkers_Receptions_ReceptionId] FOREIGN KEY ([ReceptionId]) REFERENCES [Receptions] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [Invoices] (
    [Id] int NOT NULL IDENTITY,
    [InvoiceNumber] nvarchar(max) NOT NULL,
    [ReceptionId] int NOT NULL,
    [IssuedAt] datetime2 NOT NULL,
    [Discount] decimal(18,0) NOT NULL,
    [TaxPercent] decimal(5,2) NOT NULL,
    [IsPaid] bit NOT NULL,
    CONSTRAINT [PK_Invoices] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Invoices_Receptions_ReceptionId] FOREIGN KEY ([ReceptionId]) REFERENCES [Receptions] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [QualityControls] (
    [Id] int NOT NULL IDENTITY,
    [ReceptionId] int NOT NULL,
    [InspectorName] nvarchar(max) NOT NULL,
    [Result] int NOT NULL,
    [ChecklistJson] nvarchar(max) NOT NULL,
    [Notes] nvarchar(max) NULL,
    [InspectedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_QualityControls] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_QualityControls_Receptions_ReceptionId] FOREIGN KEY ([ReceptionId]) REFERENCES [Receptions] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [VehicleIssues] (
    [Id] int NOT NULL IDENTITY,
    [ReceptionId] int NOT NULL,
    [Source] int NOT NULL,
    [Title] nvarchar(max) NOT NULL,
    [Description] nvarchar(max) NULL,
    [Status] int NOT NULL,
    [WorkStationId] int NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_VehicleIssues] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_VehicleIssues_Receptions_ReceptionId] FOREIGN KEY ([ReceptionId]) REFERENCES [Receptions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_VehicleIssues_WorkStations_WorkStationId] FOREIGN KEY ([WorkStationId]) REFERENCES [WorkStations] ([Id])
);
GO

CREATE TABLE [WorkOrders] (
    [Id] int NOT NULL IDENTITY,
    [ReceptionId] int NOT NULL,
    [WorkStationId] int NOT NULL,
    [Status] int NOT NULL,
    [ReceivedAt] datetime2 NULL,
    [StartedAt] datetime2 NULL,
    [CompletedAt] datetime2 NULL,
    [TechnicianName] nvarchar(max) NULL,
    CONSTRAINT [PK_WorkOrders] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WorkOrders_Receptions_ReceptionId] FOREIGN KEY ([ReceptionId]) REFERENCES [Receptions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_WorkOrders_WorkStations_WorkStationId] FOREIGN KEY ([WorkStationId]) REFERENCES [WorkStations] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [InvoiceLines] (
    [Id] int NOT NULL IDENTITY,
    [InvoiceId] int NOT NULL,
    [LineType] int NOT NULL,
    [Title] nvarchar(max) NOT NULL,
    [Quantity] int NOT NULL,
    [UnitPrice] decimal(18,0) NOT NULL,
    [ServiceRecordId] int NULL,
    [PartRequestId] int NULL,
    CONSTRAINT [PK_InvoiceLines] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_InvoiceLines_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [PartRequests] (
    [Id] int NOT NULL IDENTITY,
    [WorkOrderId] int NOT NULL,
    [PartId] int NOT NULL,
    [Quantity] int NOT NULL,
    [Status] int NOT NULL,
    [WarehouseNote] nvarchar(max) NULL,
    [RequestedAt] datetime2 NOT NULL,
    [DecidedAt] datetime2 NULL,
    [DeliveredAt] datetime2 NULL,
    [ConsumedQuantity] int NOT NULL,
    CONSTRAINT [PK_PartRequests] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PartRequests_Parts_PartId] FOREIGN KEY ([PartId]) REFERENCES [Parts] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_PartRequests_WorkOrders_WorkOrderId] FOREIGN KEY ([WorkOrderId]) REFERENCES [WorkOrders] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [ServiceRecords] (
    [Id] int NOT NULL IDENTITY,
    [WorkOrderId] int NOT NULL,
    [ServiceTitle] nvarchar(max) NOT NULL,
    [Description] nvarchar(max) NULL,
    [LaborCost] decimal(18,0) NOT NULL,
    [DurationMinutes] int NOT NULL,
    [PerformedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ServiceRecords] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ServiceRecords_WorkOrders_WorkOrderId] FOREIGN KEY ([WorkOrderId]) REFERENCES [WorkOrders] ([Id]) ON DELETE CASCADE
);
GO

CREATE INDEX [IX_DamageMarkers_ReceptionId] ON [DamageMarkers] ([ReceptionId]);
GO

CREATE INDEX [IX_InventoryTransactions_PartId] ON [InventoryTransactions] ([PartId]);
GO

CREATE INDEX [IX_InvoiceLines_InvoiceId] ON [InvoiceLines] ([InvoiceId]);
GO

CREATE UNIQUE INDEX [IX_Invoices_ReceptionId] ON [Invoices] ([ReceptionId]);
GO

CREATE INDEX [IX_PartRequests_PartId] ON [PartRequests] ([PartId]);
GO

CREATE INDEX [IX_PartRequests_WorkOrderId] ON [PartRequests] ([WorkOrderId]);
GO

CREATE UNIQUE INDEX [IX_Parts_Code] ON [Parts] ([Code]);
GO

CREATE INDEX [IX_QualityControls_ReceptionId] ON [QualityControls] ([ReceptionId]);
GO

CREATE INDEX [IX_Receptions_ReceivedByCustomerId] ON [Receptions] ([ReceivedByCustomerId]);
GO

CREATE UNIQUE INDEX [IX_Receptions_ReceptionNumber] ON [Receptions] ([ReceptionNumber]);
GO

CREATE INDEX [IX_Receptions_VehicleId] ON [Receptions] ([VehicleId]);
GO

CREATE INDEX [IX_ServiceRecords_WorkOrderId] ON [ServiceRecords] ([WorkOrderId]);
GO

CREATE INDEX [IX_VehicleIssues_ReceptionId] ON [VehicleIssues] ([ReceptionId]);
GO

CREATE INDEX [IX_VehicleIssues_WorkStationId] ON [VehicleIssues] ([WorkStationId]);
GO

CREATE INDEX [IX_VehicleOwnerships_CustomerId] ON [VehicleOwnerships] ([CustomerId]);
GO

CREATE INDEX [IX_VehicleOwnerships_VehicleId] ON [VehicleOwnerships] ([VehicleId]);
GO

CREATE INDEX [IX_Vehicles_PlateNumber] ON [Vehicles] ([PlateNumber]);
GO

CREATE INDEX [IX_Vehicles_Vin] ON [Vehicles] ([Vin]);
GO

CREATE INDEX [IX_WorkOrders_ReceptionId] ON [WorkOrders] ([ReceptionId]);
GO

CREATE INDEX [IX_WorkOrders_WorkStationId] ON [WorkOrders] ([WorkStationId]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215073931_InitialCreate', N'8.0.8');
GO

COMMIT;
GO

