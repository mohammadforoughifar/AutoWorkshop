using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public sealed class InventoryCategoryTreeTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task CategoryTreeReturnsNestedNodesAndFullPaths()
    {
        var rootId = await CreateCategoryAsync("ROOT");
        var childId = await CreateCategoryAsync("CHILD", rootId);
        var response = await _api.GetFromJsonAsync<InventoryCategoryDto[]>("/api/inventory/categories/tree");
        var root = Assert.Single(response!, c => c.Id == rootId);
        var child = Assert.Single(root.Children, c => c.Id == childId);
        Assert.Equal(root.Name, root.FullPath);
        Assert.Equal($"{root.Name} / {child.Name}", child.FullPath);
        Assert.Equal(1, child.Depth);
    }

    [Fact]
    public async Task MovingCategoryUnderItsDescendantIsRejectedAndValidMoveUpdatesTree()
    {
        var rootId = await CreateCategoryAsync("MOVE-A");
        var childId = await CreateCategoryAsync("MOVE-B", rootId);
        var invalid = await _api.PostAsJsonAsync($"/api/inventory/categories/{rootId}/move",
            new InventoryCategoryMoveInput { NewParentId = childId, SortOrder = 3 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var secondRoot = await CreateCategoryAsync("MOVE-C");
        var valid = await _api.PostAsJsonAsync($"/api/inventory/categories/{childId}/move",
            new InventoryCategoryMoveInput { NewParentId = secondRoot, SortOrder = 7 });
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        var tree = await _api.GetFromJsonAsync<InventoryCategoryDto[]>("/api/inventory/categories/tree");
        var newParent = Assert.Single(tree!, c => c.Id == secondRoot);
        var moved = Assert.Single(newParent.Children, c => c.Id == childId);
        Assert.Equal($"{newParent.Name} / {moved.Name}", moved.FullPath);
    }

    [Fact]
    public async Task CategoryRenameSyncsLegacyPartLabelAndDeleteProtectsLinkedCategories()
    {
        var categoryId = await CreateCategoryAsync("OLD-CAT");
        var code = "CAT-PART-" + Guid.NewGuid().ToString("N")[..8];
        var partResponse = await _api.PostAsJsonAsync("/api/parts", new PartInput
        { Code = code, Name = "قطعهٔ گروه‌بندی‌شده", CategoryId = categoryId });
        Assert.Equal(HttpStatusCode.Created, partResponse.StatusCode);

        var update = await _api.PutAsJsonAsync($"/api/inventory/categories/{categoryId}", new PartCategoryInput
        {
            Code = "OLD-CAT", Name = "NEW-CAT", MinStockLevel = 2, MaxStockLevel = 20, SortOrder = 4
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var parts = await _api.GetFromJsonAsync<PartDto[]>("/api/parts?q=" + code);
        Assert.Equal("NEW-CAT", Assert.Single(parts!).Category);

        var deleteLinked = await _api.DeleteAsync($"/api/inventory/categories/{categoryId}");
        Assert.Equal(HttpStatusCode.Conflict, deleteLinked.StatusCode);
    }

    private async Task<int> CreateCategoryAsync(string suffix, int? parentId = null)
    {
        var token = suffix + "-" + Guid.NewGuid().ToString("N")[..8];
        var response = await _api.PostAsJsonAsync("/api/inventory/categories", new PartCategoryInput
        { Code = token, Name = token, ParentId = parentId, MinStockLevel = 0, SortOrder = 0 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }
}
