-- برای SQL Serverهایی که Migration خودکار API روی آن‌ها اجرا نمی‌شود.
-- اجرا پس از ساخت جدول‌های اصلی و قبل از اجرای نسخهٔ جدید API.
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
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
    CREATE TABLE dbo.__EFMigrationsHistory (
        MigrationId nvarchar(150) NOT NULL CONSTRAINT PK___EFMigrationsHistory PRIMARY KEY,
        ProductVersion nvarchar(32) NOT NULL
    );
GO
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261219000000_AddRepairEstimates')
    INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'20261219000000_AddRepairEstimates', N'8.0.8');
GO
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
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261219000001_AddEstimateOtp')
    INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'20261219000001_AddEstimateOtp', N'8.0.8');
GO
IF COL_LENGTH(N'dbo.RepairEstimates', N'ReminderAttemptedAt') IS NULL
    ALTER TABLE dbo.RepairEstimates ADD ReminderAttemptedAt datetime2 NULL;
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261219000001_AddEstimateOtp')
    INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'20261219000001_AddEstimateOtp', N'8.0.8');
IF OBJECT_ID(N'dbo.SmsGatewaySettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SmsGatewaySettings (
        Id int NOT NULL CONSTRAINT PK_SmsGatewaySettings PRIMARY KEY,
        Enabled bit NOT NULL,
        SenderNumber nvarchar(30) NOT NULL,
        VerifyTemplate nvarchar(100) NOT NULL,
        EstimateReminderHours int NOT NULL,
        UpdatedAt datetime2 NOT NULL
    );
END;
IF OBJECT_ID(N'dbo.SmsDeliveryLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SmsDeliveryLogs (
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_SmsDeliveryLogs PRIMARY KEY,
        ReceptionId int NULL,
        EstimateId int NULL,
        MessageType nvarchar(60) NOT NULL,
        MaskedPhone nvarchar(30) NOT NULL,
        Success bit NOT NULL,
        ProviderMessageId nvarchar(100) NULL,
        ErrorMessage nvarchar(500) NULL,
        AttemptedAt datetime2 NOT NULL
    );
    CREATE INDEX IX_SmsDeliveryLogs_AttemptedAt ON dbo.SmsDeliveryLogs(AttemptedAt);
END;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.RepairEstimates') AND name=N'IX_RepairEstimates_ExpiresAt')
    CREATE INDEX IX_RepairEstimates_ExpiresAt ON dbo.RepairEstimates(ExpiresAt);
IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261219000002_AddSmsGateway')
    INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'20261219000002_AddSmsGateway', N'8.0.8');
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
