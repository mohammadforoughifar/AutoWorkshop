BEGIN TRANSACTION;
GO

CREATE TABLE [WorkshopJobs] (
    [Id] int NOT NULL IDENTITY,
    [ReceptionId] int NOT NULL,
    [WorkOrderId] int NULL,
    [RepairEstimateId] int NULL,
    [Title] nvarchar(200) NOT NULL,
    [Note] nvarchar(1000) NULL,
    [Status] int NOT NULL,
    [DeferredReason] nvarchar(1000) NULL,
    [SourceJobId] int NULL,
    [CreatedAt] datetime2 NOT NULL,
    [DeferredAt] datetime2 NULL,
    [TransferredAt] datetime2 NULL,
    CONSTRAINT [PK_WorkshopJobs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WorkshopJobs_Receptions_ReceptionId] FOREIGN KEY ([ReceptionId]) REFERENCES [Receptions] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_WorkshopJobs_RepairEstimates_RepairEstimateId] FOREIGN KEY ([RepairEstimateId]) REFERENCES [RepairEstimates] ([Id]),
    CONSTRAINT [FK_WorkshopJobs_WorkOrders_WorkOrderId] FOREIGN KEY ([WorkOrderId]) REFERENCES [WorkOrders] ([Id]),
    CONSTRAINT [FK_WorkshopJobs_WorkshopJobs_SourceJobId] FOREIGN KEY ([SourceJobId]) REFERENCES [WorkshopJobs] ([Id])
);
GO

CREATE TABLE [WorkshopJobLines] (
    [Id] int NOT NULL IDENTITY,
    [JobId] int NOT NULL,
    [SourceEstimateLineId] int NULL,
    [SourceServiceId] int NULL,
    [SourcePartRequestId] int NULL,
    [PartId] int NULL,
    [LineType] int NOT NULL,
    [Category] nvarchar(40) NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [Quantity] int NOT NULL,
    [UnitPrice] decimal(18,0) NOT NULL,
    [UnitCostPrice] decimal(18,0) NOT NULL,
    [ActualQuantity] int NOT NULL,
    [ActualUnitPrice] decimal(18,0) NOT NULL,
    [ActualUnitCostPrice] decimal(18,0) NOT NULL,
    [IsPriceLocked] bit NOT NULL,
    [IsTransferredSnapshot] bit NOT NULL,
    CONSTRAINT [PK_WorkshopJobLines] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WorkshopJobLines_WorkshopJobs_JobId] FOREIGN KEY ([JobId]) REFERENCES [WorkshopJobs] ([Id]) ON DELETE CASCADE
);
GO

CREATE INDEX [IX_WorkshopJobLines_JobId] ON [WorkshopJobLines] ([JobId]);
GO

CREATE INDEX [IX_WorkshopJobLines_SourcePartRequestId] ON [WorkshopJobLines] ([SourcePartRequestId]);
GO

CREATE INDEX [IX_WorkshopJobLines_SourceServiceId] ON [WorkshopJobLines] ([SourceServiceId]);
GO

CREATE INDEX [IX_WorkshopJobs_ReceptionId] ON [WorkshopJobs] ([ReceptionId]);
GO

CREATE INDEX [IX_WorkshopJobs_RepairEstimateId] ON [WorkshopJobs] ([RepairEstimateId]);
GO

CREATE INDEX [IX_WorkshopJobs_SourceJobId] ON [WorkshopJobs] ([SourceJobId]);
GO

CREATE INDEX [IX_WorkshopJobs_WorkOrderId] ON [WorkshopJobs] ([WorkOrderId]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261219095415_AddWorkshopJobs', N'8.0.8');
GO

COMMIT;
GO

