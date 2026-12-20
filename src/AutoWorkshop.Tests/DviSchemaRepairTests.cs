using AutoWorkshop.Api;
using AutoWorkshop.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Tests;

/// <summary>Regression coverage for the DVI columns used by Portal estimate projections.</summary>
public sealed class DviSchemaRepairTests
{
    [Fact]
    public async Task SqliteRepairRestoresMissingDviColumnsAndIsIdempotent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<WorkshopDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new WorkshopDbContext(options);
        await db.Database.EnsureCreatedAsync();

        // Simulate an older EnsureCreated database that predates the DVI link columns.
        await db.Database.ExecuteSqlRawAsync("DROP INDEX IF EXISTS IX_RepairEstimateLines_DviInspectionItemId");
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE RepairEstimateLines DROP COLUMN DviInspectionItemId");
        await db.Database.ExecuteSqlRawAsync("DROP INDEX IF EXISTS IX_WorkshopJobLines_SourceDviServiceId");
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE WorkshopJobLines DROP COLUMN SourceDviServiceId");

        Assert.False(await ColumnExistsAsync(db, "RepairEstimateLines", "DviInspectionItemId"));
        Assert.False(await ColumnExistsAsync(db, "WorkshopJobLines", "SourceDviServiceId"));
        await Assert.ThrowsAsync<SqliteException>(async () =>
            await db.RepairEstimateLines.AsNoTracking().ToListAsync());

        await DviEndpoints.EnsureSchemaAsync(db, sqlite: true);
        await DviEndpoints.EnsureSchemaAsync(db, sqlite: true); // a startup retry must be safe

        Assert.True(await ColumnExistsAsync(db, "RepairEstimateLines", "DviInspectionItemId"));
        Assert.True(await ColumnExistsAsync(db, "WorkshopJobLines", "SourceDviServiceId"));
        // Materializing the entities selects DviInspectionItemId/SourceDviServiceId,
        // matching the Portal's Include(e => e.Lines) query instead of a COUNT-only query.
        Assert.Empty(await db.RepairEstimateLines.AsNoTracking().ToListAsync());
        Assert.Empty(await db.WorkshopJobLines.AsNoTracking().ToListAsync());
    }

    private static async Task<bool> ColumnExistsAsync(WorkshopDbContext db, string table, string column)
    {
        var connection = db.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info('{table}')";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
