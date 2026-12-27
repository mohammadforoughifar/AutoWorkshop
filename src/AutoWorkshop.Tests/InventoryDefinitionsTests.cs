using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;
using AutoWorkshop.Api;
using AutoWorkshop.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Tests;

public class InventoryDefinitionsTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task FreshDatabaseHasDefaultWarehouseAndSystemDocumentKinds()
    {
        var warehouses = await _api.GetFromJsonAsync<JsonElement[]>("/api/inventory/warehouses");
        var warehouse = Assert.Single(warehouses!);
        Assert.Equal("MAIN", warehouse.GetProperty("code").GetString());
        Assert.True(warehouse.GetProperty("isDefault").GetBoolean());

        var types = await _api.GetFromJsonAsync<JsonElement[]>("/api/inventory/document-types");
        Assert.Equal(6, types!.Length);
        Assert.Contains(types, x => x.GetProperty("code").GetString() == "TRANSFER");
    }

    [Fact]
    public async Task CategoryHierarchyCanBeMaintainedAndPartLinkedToDefinitions()
    {
        var parentResponse = await _api.PostAsJsonAsync("/api/inventory/categories", new PartCategoryInput
        { Code = "BRAKE", Name = "ترمز", MinStockLevel = 2, SortOrder = 10 });
        Assert.Equal(HttpStatusCode.Created, parentResponse.StatusCode);
        var parentId = (await parentResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var childResponse = await _api.PostAsJsonAsync("/api/inventory/categories", new PartCategoryInput
        { Code = "BRAKE-PAD", Name = "لنت", ParentId = parentId, MinStockLevel = 3 });
        Assert.Equal(HttpStatusCode.Created, childResponse.StatusCode);
        var childId = (await childResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var cyclicParent = await _api.PutAsJsonAsync($"/api/inventory/categories/{parentId}", new PartCategoryInput
        { Code = "BRAKE", Name = "ترمز", ParentId = childId });
        Assert.Equal(HttpStatusCode.BadRequest, cyclicParent.StatusCode);

        var deactivateParent = await _api.PutAsJsonAsync($"/api/inventory/categories/{parentId}/active?isActive=false", new { });
        Assert.Equal(HttpStatusCode.Conflict, deactivateParent.StatusCode);

        var partResponse = await _api.PostAsJsonAsync("/api/parts", new PartInput
        {
            Code = "TEST-PAD-01", Name = "لنت آزمایشی", CategoryId = childId,
            Unit = "جفت", StockQuantity = 0
        });
        Assert.Equal(HttpStatusCode.Created, partResponse.StatusCode);
        var part = (await partResponse.Content.ReadFromJsonAsync<JsonElement>());
        Assert.Equal(childId, part.GetProperty("categoryId").GetInt32());
    }

    [Fact]
    public async Task SqliteCompatibilityRepairIsRepeatableAndPreservesLegacyCategory()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Parts (Id INTEGER PRIMARY KEY, Category TEXT NULL); INSERT INTO Parts (Id, Category) VALUES (10, 'ترمز');";
            await command.ExecuteNonQueryAsync();
        }
        var options = new DbContextOptionsBuilder<WorkshopDbContext>().UseSqlite(connection).Options;
        await using var db = new WorkshopDbContext(options);

        await InventoryDefinitionSchema.EnsureSqliteAsync(db, false);
        await InventoryDefinitionSchema.EnsureSqliteAsync(db, false);

        await using (var verify = connection.CreateCommand())
        {
            verify.CommandText = "SELECT CategoryId FROM Parts WHERE Id = 10;";
            await using var reader = await verify.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.True(reader.GetInt32(0) > 0);
        }
        Assert.Equal(1, await db.Warehouses.CountAsync(w => w.IsDefault));
        Assert.Equal(1, await db.PartCategories.CountAsync(c => c.Code.StartsWith("LEGACY-")));
    }

    [Fact]
    public async Task DuplicateWarehouseCodeAndInvalidCostingMethodAreRejected()
    {
        var duplicate = await _api.PostAsJsonAsync("/api/inventory/warehouses", new WarehouseInput
        { Code = "MAIN", Name = "تکراری" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var invalid = await _api.PostAsJsonAsync("/api/inventory/warehouses", new WarehouseInput
        { Code = "AUX", Name = "فرعی", CostingMethod = (InventoryCostingMethod)99 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }
}
