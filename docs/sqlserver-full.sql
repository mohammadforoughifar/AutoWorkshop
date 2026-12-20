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

BEGIN TRANSACTION;
GO

ALTER TABLE [PartRequests] ADD [ReturnedQuantity] int NOT NULL DEFAULT 0;
GO

ALTER TABLE [PartRequests] ADD [UnitPrice] decimal(18,0) NOT NULL DEFAULT 0.0;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215080718_PartRequestPricingAndReturns', N'8.0.8');
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE [AppUsers] (
    [Id] int NOT NULL IDENTITY,
    [Username] nvarchar(450) NOT NULL,
    [PasswordHash] nvarchar(max) NOT NULL,
    [FullName] nvarchar(max) NOT NULL,
    [Role] int NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [LastLoginAt] datetime2 NULL,
    CONSTRAINT [PK_AppUsers] PRIMARY KEY ([Id])
);
GO

CREATE UNIQUE INDEX [IX_AppUsers_Username] ON [AppUsers] ([Username]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215083550_AddAppUsers', N'8.0.8');
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE [AuditLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [Username] nvarchar(450) NOT NULL,
    [FullName] nvarchar(max) NULL,
    [Role] nvarchar(max) NULL,
    [Action] nvarchar(max) NOT NULL,
    [EntityType] nvarchar(max) NOT NULL,
    [EntityId] nvarchar(max) NULL,
    [Description] nvarchar(max) NOT NULL,
    [Success] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
);
GO

CREATE INDEX [IX_AuditLogs_CreatedAt] ON [AuditLogs] ([CreatedAt]);
GO

CREATE INDEX [IX_AuditLogs_Username] ON [AuditLogs] ([Username]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215095539_AddAuditLogs', N'8.0.8');
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE [Parts] ADD [Brand] nvarchar(max) NULL;
GO

ALTER TABLE [Parts] ADD [Category] nvarchar(max) NULL;
GO

ALTER TABLE [Parts] ADD [FitsFor] nvarchar(max) NULL;
GO

ALTER TABLE [Parts] ADD [IsActive] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [Parts] ADD [Location] nvarchar(max) NULL;
GO

ALTER TABLE [Parts] ADD [MinStockLevel] int NOT NULL DEFAULT 0;
GO

ALTER TABLE [Parts] ADD [PurchasePrice] decimal(18,0) NOT NULL DEFAULT 0.0;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215123320_PartCatalogFields', N'8.0.8');
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE [PartRequests] ADD [Priority] int NOT NULL DEFAULT 0;
GO

ALTER TABLE [PartRequests] ADD [RequestNote] nvarchar(max) NULL;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215194529_PartRequestPriority', N'8.0.8');
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE [DamagePhotos] (
    [Id] int NOT NULL IDENTITY,
    [ReceptionId] int NOT NULL,
    [DamageMarkerId] int NULL,
    [StoredFileName] nvarchar(max) NOT NULL,
    [OriginalFileName] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_DamagePhotos] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DamagePhotos_DamageMarkers_DamageMarkerId] FOREIGN KEY ([DamageMarkerId]) REFERENCES [DamageMarkers] ([Id]),
    CONSTRAINT [FK_DamagePhotos_Receptions_ReceptionId] FOREIGN KEY ([ReceptionId]) REFERENCES [Receptions] ([Id]) ON DELETE CASCADE
);
GO

CREATE INDEX [IX_DamagePhotos_DamageMarkerId] ON [DamagePhotos] ([DamageMarkerId]);
GO

CREATE INDEX [IX_DamagePhotos_ReceptionId] ON [DamagePhotos] ([ReceptionId]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261216034502_AddDamagePhotos', N'8.0.8');
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

ALTER TABLE [WorkOrders] ADD [TechnicianId] int NULL;
GO

CREATE TABLE [AccompanyingItems] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(max) NOT NULL,
    [IsActive] bit NOT NULL,
    [SortOrder] int NOT NULL,
    CONSTRAINT [PK_AccompanyingItems] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [AppNotifications] (
    [Id] bigint NOT NULL IDENTITY,
    [Title] nvarchar(max) NOT NULL,
    [Message] nvarchar(max) NOT NULL,
    [ForRole] nvarchar(max) NOT NULL,
    [RelatedType] nvarchar(max) NULL,
    [RelatedId] int NULL,
    [IsRead] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_AppNotifications] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [PartShortages] (
    [Id] int NOT NULL IDENTITY,
    [PartRequestId] int NOT NULL,
    [ReceptionId] int NOT NULL,
    [WorkOrderId] int NOT NULL,
    [PartId] int NOT NULL,
    [MissingQuantity] int NOT NULL,
    [Decision] int NOT NULL,
    [DecisionNote] nvarchar(max) NULL,
    [CustomerContactedAt] datetime2 NULL,
    [Status] int NOT NULL,
    [SupplierName] nvarchar(max) NULL,
    [PurchaseOrderedAt] datetime2 NULL,
    [ExpectedArrivalDate] datetime2 NULL,
    [PurchasedQuantity] int NOT NULL,
    [ReceivedQuantity] int NOT NULL,
    [ArrivedAt] datetime2 NULL,
    [CustomerNotifiedAt] datetime2 NULL,
    [SmsPhone] nvarchar(max) NULL,
    [SmsText] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ResolvedAt] datetime2 NULL,
    CONSTRAINT [PK_PartShortages] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PartShortages_PartRequests_PartRequestId] FOREIGN KEY ([PartRequestId]) REFERENCES [PartRequests] ([Id]),
    CONSTRAINT [FK_PartShortages_Parts_PartId] FOREIGN KEY ([PartId]) REFERENCES [Parts] ([Id]),
    CONSTRAINT [FK_PartShortages_Receptions_ReceptionId] FOREIGN KEY ([ReceptionId]) REFERENCES [Receptions] ([Id])
);
GO

CREATE TABLE [Technicians] (
    [Id] int NOT NULL IDENTITY,
    [FullName] nvarchar(max) NOT NULL,
    [Mobile] nvarchar(max) NULL,
    [PhotoFileName] nvarchar(max) NULL,
    [WorkStationId] int NOT NULL,
    [Username] nvarchar(max) NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Technicians] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Technicians_WorkStations_WorkStationId] FOREIGN KEY ([WorkStationId]) REFERENCES [WorkStations] ([Id]) ON DELETE CASCADE
);
GO

CREATE INDEX [IX_WorkOrders_TechnicianId] ON [WorkOrders] ([TechnicianId]);
GO

CREATE INDEX [IX_PartShortages_PartId] ON [PartShortages] ([PartId]);
GO

CREATE INDEX [IX_PartShortages_PartRequestId] ON [PartShortages] ([PartRequestId]);
GO

CREATE INDEX [IX_PartShortages_ReceptionId] ON [PartShortages] ([ReceptionId]);
GO

CREATE INDEX [IX_Technicians_WorkStationId] ON [Technicians] ([WorkStationId]);
GO

ALTER TABLE [WorkOrders] ADD CONSTRAINT [FK_WorkOrders_Technicians_TechnicianId] FOREIGN KEY ([TechnicianId]) REFERENCES [Technicians] ([Id]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261216044455_SettingsTechniciansShortages', N'8.0.8');
GO

COMMIT;
GO


-- برآورد تعمیر و تأیید/امضای مشتری (migration: 20261219000000_AddRepairEstimates)
IF OBJECT_ID(N'dbo.RepairEstimates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RepairEstimates (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_RepairEstimates PRIMARY KEY,
        ReceptionId int NOT NULL,
        Revision int NOT NULL,
        IsCurrent bit NOT NULL,
        Title nvarchar(120) NOT NULL,
        Note nvarchar(1000) NULL,
        Discount decimal(18,0) NOT NULL,
        TaxPercent decimal(5,2) NOT NULL,
        Status int NOT NULL,
        PublicTokenHash nvarchar(64) NULL,
        CreatedAt datetime2 NOT NULL,
        SentAt datetime2 NULL,
        ExpiresAt datetime2 NULL,
        RespondedAt datetime2 NULL,
        RespondedName nvarchar(120) NULL,
        RespondedMobile nvarchar(30) NULL,
        ResponseNote nvarchar(1000) NULL,
        SignaturePngBase64 nvarchar(max) NULL,
        SignatureSha256 nvarchar(64) NULL,
        SignatureConsent nvarchar(2000) NULL,
        SignatureIp nvarchar(64) NULL,
        SignatureUserAgent nvarchar(500) NULL,
        InPersonSignatureImageBase64 nvarchar(max) NULL,
        InPersonSignatureContentType nvarchar(50) NULL,
        InPersonSignatureSha256 nvarchar(64) NULL,
        InPersonSignatureFileName nvarchar(255) NULL,
        InPersonSignatureAttachedAt datetime2 NULL,
        CONSTRAINT UQ_RepairEstimates_Reception_Revision UNIQUE (ReceptionId, Revision),
        CONSTRAINT FK_RepairEstimates_Receptions_ReceptionId FOREIGN KEY (ReceptionId) REFERENCES dbo.Receptions(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_RepairEstimates_PublicTokenHash ON dbo.RepairEstimates(PublicTokenHash);
END;
IF OBJECT_ID(N'dbo.RepairEstimateLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RepairEstimateLines (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_RepairEstimateLines PRIMARY KEY,
        RepairEstimateId int NOT NULL,
        PartId int NULL,
        Category nvarchar(40) NOT NULL,
        Title nvarchar(200) NOT NULL,
        Quantity int NOT NULL,
        UnitPrice decimal(18,0) NOT NULL,
        CONSTRAINT FK_RepairEstimateLines_RepairEstimates_RepairEstimateId FOREIGN KEY (RepairEstimateId) REFERENCES dbo.RepairEstimates(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_RepairEstimateLines_RepairEstimateId ON dbo.RepairEstimateLines(RepairEstimateId);
END;
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261219000000_AddRepairEstimates')
    INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'20261219000000_AddRepairEstimates', N'8.0.8');
GO

-- فاز ۵: OTP، تنظیمات پیامک، گزارش ارسال و یادآوری برآورد
IF COL_LENGTH(N'dbo.RepairEstimates', N'OtpCodeHash') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD OtpCodeHash nvarchar(64) NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'OtpSalt') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD OtpSalt nvarchar(32) NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'OtpSentAt') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD OtpSentAt datetime2 NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'OtpExpiresAt') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD OtpExpiresAt datetime2 NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'OtpWindowStartedAt') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD OtpWindowStartedAt datetime2 NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'OtpSendCount') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD OtpSendCount int NOT NULL CONSTRAINT DF_RepairEstimates_OtpSendCount DEFAULT 0;
IF COL_LENGTH(N'dbo.RepairEstimates', N'OtpAttempts') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD OtpAttempts int NOT NULL CONSTRAINT DF_RepairEstimates_OtpAttempts DEFAULT 0;
IF COL_LENGTH(N'dbo.RepairEstimates', N'OtpVerifiedAt') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD OtpVerifiedAt datetime2 NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'OtpProofHash') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD OtpProofHash nvarchar(64) NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'OtpProofExpiresAt') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD OtpProofExpiresAt datetime2 NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'ReminderAttemptedAt') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD ReminderAttemptedAt datetime2 NULL;
IF OBJECT_ID(N'dbo.SmsGatewaySettings', N'U') IS NULL
    CREATE TABLE dbo.SmsGatewaySettings (Id int NOT NULL CONSTRAINT PK_SmsGatewaySettings PRIMARY KEY, Enabled bit NOT NULL, SenderNumber nvarchar(30) NOT NULL, VerifyTemplate nvarchar(100) NOT NULL, EstimateReminderHours int NOT NULL, UpdatedAt datetime2 NOT NULL);
IF OBJECT_ID(N'dbo.SmsDeliveryLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SmsDeliveryLogs (Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_SmsDeliveryLogs PRIMARY KEY, ReceptionId int NULL, EstimateId int NULL, MessageType nvarchar(60) NOT NULL, MaskedPhone nvarchar(30) NOT NULL, Success bit NOT NULL, ProviderMessageId nvarchar(100) NULL, ErrorMessage nvarchar(500) NULL, AttemptedAt datetime2 NOT NULL);
    CREATE INDEX IX_SmsDeliveryLogs_AttemptedAt ON dbo.SmsDeliveryLogs(AttemptedAt);
END;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.RepairEstimates') AND name=N'IX_RepairEstimates_ExpiresAt')
    CREATE INDEX IX_RepairEstimates_ExpiresAt ON dbo.RepairEstimates(ExpiresAt);
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261219000001_AddEstimateOtp')
    INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion) VALUES (N'20261219000001_AddEstimateOtp', N'8.0.8');
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261219000002_AddSmsGateway')
    INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion) VALUES (N'20261219000002_AddSmsGateway', N'8.0.8');
GO

-- پیش‌فاکتور چاپی، انتخاب کالا و امضای حضوری
IF COL_LENGTH(N'dbo.RepairEstimates', N'InPersonSignatureImageBase64') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD InPersonSignatureImageBase64 nvarchar(max) NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'InPersonSignatureContentType') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD InPersonSignatureContentType nvarchar(50) NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'InPersonSignatureSha256') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD InPersonSignatureSha256 nvarchar(64) NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'InPersonSignatureFileName') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD InPersonSignatureFileName nvarchar(255) NULL;
IF COL_LENGTH(N'dbo.RepairEstimates', N'InPersonSignatureAttachedAt') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD InPersonSignatureAttachedAt datetime2 NULL;
IF COL_LENGTH(N'dbo.RepairEstimateLines', N'PartId') IS NULL
    ALTER TABLE dbo.RepairEstimateLines ADD PartId int NULL;
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261219042549_AddEstimatePrintAndInPersonSignature')
    INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'20261219042549_AddEstimatePrintAndInPersonSignature', N'8.0.8');
GO
