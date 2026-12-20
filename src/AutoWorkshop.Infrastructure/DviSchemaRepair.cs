namespace AutoWorkshop.Infrastructure;

/// <summary>
/// Idempotent SQL Server compatibility schema for databases created by older EnsureCreated
/// installations. The normal EF migration uses the same script; SQLite keeps its own migration path.
/// </summary>
public static class DviSchemaRepair
{
    public const string SqlServerScript = @"
IF OBJECT_ID(N'dbo.WorkStations', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.WorkStations', N'DviChecklistJson') IS NULL
BEGIN
    ALTER TABLE dbo.WorkStations ADD DviChecklistJson nvarchar(max) NOT NULL CONSTRAINT DF_WorkStations_DviChecklistJson DEFAULT N'[]';
END;

IF OBJECT_ID(N'dbo.RepairEstimateLines', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.RepairEstimateLines', N'DviInspectionItemId') IS NULL
BEGIN
    ALTER TABLE dbo.RepairEstimateLines ADD DviInspectionItemId int NULL;
END;

IF OBJECT_ID(N'dbo.WorkshopJobLines', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.WorkshopJobLines', N'SourceDviServiceId') IS NULL
BEGIN
    ALTER TABLE dbo.WorkshopJobLines ADD SourceDviServiceId int NULL;
END;

IF OBJECT_ID(N'dbo.Receptions', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.DviInspections', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DviInspections (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_DviInspections PRIMARY KEY,
        ReceptionId int NOT NULL,
        InspectorName nvarchar(120) NOT NULL,
        Notes nvarchar(2000) NULL,
        CreatedAt datetime2 NOT NULL,
        UpdatedAt datetime2 NULL,
        CompletedAt datetime2 NULL,
        CONSTRAINT FK_DviInspections_Receptions_ReceptionId FOREIGN KEY (ReceptionId) REFERENCES dbo.Receptions(Id) ON DELETE NO ACTION
    );
END;

IF OBJECT_ID(N'dbo.DviInspections', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.DamageMarkers', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.DviInspectionItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DviInspectionItems (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_DviInspectionItems PRIMARY KEY,
        InspectionId int NOT NULL,
        Section nvarchar(80) NOT NULL,
        Title nvarchar(200) NOT NULL,
        Result int NOT NULL,
        Notes nvarchar(2000) NULL,
        SortOrder int NOT NULL,
        DamageMarkerId int NULL,
        Disposition int NOT NULL,
        DispositionNote nvarchar(1000) NULL,
        EstimateLineId int NULL,
        CreatedAt datetime2 NOT NULL,
        UpdatedAt datetime2 NOT NULL,
        CONSTRAINT FK_DviInspectionItems_DviInspections_InspectionId FOREIGN KEY (InspectionId) REFERENCES dbo.DviInspections(Id) ON DELETE CASCADE,
        CONSTRAINT FK_DviInspectionItems_DamageMarkers_DamageMarkerId FOREIGN KEY (DamageMarkerId) REFERENCES dbo.DamageMarkers(Id) ON DELETE NO ACTION
    );
END;

IF OBJECT_ID(N'dbo.DviInspectionItems', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.DviServices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DviServices (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_DviServices PRIMARY KEY,
        InspectionItemId int NOT NULL,
        Title nvarchar(200) NOT NULL,
        Category nvarchar(40) NOT NULL,
        Quantity int NOT NULL,
        UnitPrice decimal(18,0) NOT NULL,
        Status int NOT NULL,
        Reason nvarchar(1000) NULL,
        EstimateLineId int NULL,
        WorkshopJobId int NULL,
        CreatedAt datetime2 NOT NULL,
        UpdatedAt datetime2 NOT NULL,
        CONSTRAINT FK_DviServices_DviInspectionItems_InspectionItemId FOREIGN KEY (InspectionItemId) REFERENCES dbo.DviInspectionItems(Id) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'dbo.RepairEstimateLines', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.RepairEstimateLines', N'DviInspectionItemId') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.RepairEstimateLines') AND name = N'IX_RepairEstimateLines_DviInspectionItemId')
BEGIN
    EXEC(N'CREATE INDEX IX_RepairEstimateLines_DviInspectionItemId ON dbo.RepairEstimateLines(DviInspectionItemId)');
END;

IF OBJECT_ID(N'dbo.WorkshopJobLines', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.WorkshopJobLines', N'SourceDviServiceId') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WorkshopJobLines') AND name = N'IX_WorkshopJobLines_SourceDviServiceId')
BEGIN
    EXEC(N'CREATE INDEX IX_WorkshopJobLines_SourceDviServiceId ON dbo.WorkshopJobLines(SourceDviServiceId)');
END;

IF OBJECT_ID(N'dbo.DviInspections', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.DviInspections') AND name = N'IX_DviInspections_ReceptionId')
BEGIN
    EXEC(N'CREATE INDEX IX_DviInspections_ReceptionId ON dbo.DviInspections(ReceptionId)');
END;

IF OBJECT_ID(N'dbo.DviInspectionItems', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.DviInspectionItems') AND name = N'IX_DviInspectionItems_InspectionId')
        EXEC(N'CREATE INDEX IX_DviInspectionItems_InspectionId ON dbo.DviInspectionItems(InspectionId)');
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.DviInspectionItems') AND name = N'IX_DviInspectionItems_DamageMarkerId')
        EXEC(N'CREATE INDEX IX_DviInspectionItems_DamageMarkerId ON dbo.DviInspectionItems(DamageMarkerId)');
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.DviInspectionItems') AND name = N'IX_DviInspectionItems_EstimateLineId')
        EXEC(N'CREATE INDEX IX_DviInspectionItems_EstimateLineId ON dbo.DviInspectionItems(EstimateLineId)');
END;

IF OBJECT_ID(N'dbo.DviServices', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.DviServices') AND name = N'IX_DviServices_InspectionItemId')
        EXEC(N'CREATE INDEX IX_DviServices_InspectionItemId ON dbo.DviServices(InspectionItemId)');
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.DviServices') AND name = N'IX_DviServices_EstimateLineId')
        EXEC(N'CREATE INDEX IX_DviServices_EstimateLineId ON dbo.DviServices(EstimateLineId)');
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.DviServices') AND name = N'IX_DviServices_WorkshopJobId')
        EXEC(N'CREATE INDEX IX_DviServices_WorkshopJobId ON dbo.DviServices(WorkshopJobId)');
END;
";
}
