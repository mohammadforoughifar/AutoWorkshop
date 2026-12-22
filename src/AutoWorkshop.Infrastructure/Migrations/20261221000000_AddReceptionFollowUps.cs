using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations;

public partial class AddReceptionFollowUps : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // SQL Server installations created earlier with EnsureCreated may already contain
        // the current model's columns even though this migration is absent from history.
        // Add only missing schema objects so startup auto-migration is safe for both
        // partially upgraded and EnsureCreated databases.
        if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.Receptions', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Receptions', N'Type') IS NULL
                    ALTER TABLE dbo.Receptions ADD [Type] int NOT NULL CONSTRAINT DF_Receptions_Type DEFAULT 0;
                IF OBJECT_ID(N'dbo.Receptions', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Receptions', N'RelatedReceptionId') IS NULL
                    ALTER TABLE dbo.Receptions ADD [RelatedReceptionId] int NULL;
                IF OBJECT_ID(N'dbo.Receptions', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Receptions', N'ComebackReason') IS NULL
                    ALTER TABLE dbo.Receptions ADD [ComebackReason] int NULL;
                IF OBJECT_ID(N'dbo.Receptions', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Receptions', N'ComebackDescription') IS NULL
                    ALTER TABLE dbo.Receptions ADD [ComebackDescription] nvarchar(max) NULL;

                IF OBJECT_ID(N'dbo.Receptions', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Receptions', N'RelatedReceptionId') IS NOT NULL
                   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Receptions') AND name = N'IX_Receptions_RelatedReceptionId')
                    CREATE INDEX IX_Receptions_RelatedReceptionId ON dbo.Receptions(RelatedReceptionId);

                IF OBJECT_ID(N'dbo.Receptions', N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.Receptions', N'RelatedReceptionId') IS NOT NULL
                   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID(N'dbo.Receptions') AND name = N'FK_Receptions_Receptions_RelatedReceptionId')
                    ALTER TABLE dbo.Receptions ADD CONSTRAINT FK_Receptions_Receptions_RelatedReceptionId
                        FOREIGN KEY (RelatedReceptionId) REFERENCES dbo.Receptions(Id) ON DELETE NO ACTION;
                """);
            return;
        }

        migrationBuilder.AddColumn<int>(
            name: "Type", table: "Receptions", type: "int", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<int>(
            name: "RelatedReceptionId", table: "Receptions", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(
            name: "ComebackReason", table: "Receptions", type: "int", nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "ComebackDescription", table: "Receptions", type: "nvarchar(max)", nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Receptions_RelatedReceptionId", table: "Receptions", column: "RelatedReceptionId");
        migrationBuilder.AddForeignKey(
            name: "FK_Receptions_Receptions_RelatedReceptionId", table: "Receptions", column: "RelatedReceptionId",
            principalTable: "Receptions", principalColumn: "Id", onDelete: ReferentialAction.NoAction);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_Receptions_Receptions_RelatedReceptionId", table: "Receptions");
        migrationBuilder.DropIndex(name: "IX_Receptions_RelatedReceptionId", table: "Receptions");
        migrationBuilder.DropColumn(name: "Type", table: "Receptions");
        migrationBuilder.DropColumn(name: "RelatedReceptionId", table: "Receptions");
        migrationBuilder.DropColumn(name: "ComebackReason", table: "Receptions");
        migrationBuilder.DropColumn(name: "ComebackDescription", table: "Receptions");
    }
}
