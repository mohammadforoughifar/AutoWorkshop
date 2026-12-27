using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace AutoWorkshop.Tests;

public class InventoryValuationTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task CutoverPostingStaysBlockedUntilOpeningValueIsReviewed()
    {
        var code = "VAL-" + Guid.NewGuid().ToString("N")[..10];
        var createPart = await _api.PostAsJsonAsync("/api/parts", new PartInput
        { Code = code, Name = "کالای ارزش‌گذاری", PurchasePrice = 100, StockQuantity = 5 });
        Assert.Equal(HttpStatusCode.Created, createPart.StatusCode);
        var partId = (await createPart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
            var stock = db.InventoryStocks.Single(s => s.PartId == partId && s.WarehouseId == 1);
            stock.IsOpeningValueReviewed = false; stock.InventoryValue = 0;
            db.SaveChanges();
        }

        var draftResponse = await _api.PostAsJsonAsync("/api/inventory/documents", new InventoryDocumentInput
        {
            DocumentTypeId = 2, DestinationWarehouseId = 1,
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 1, UnitCost = 200 } }
        });
        Assert.Equal(HttpStatusCode.Created, draftResponse.StatusCode);
        var docId = (await draftResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var blocked = await _api.PostAsync($"/api/inventory/documents/{docId}/post", null);
        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);

        var reviewed = await _api.PutAsJsonAsync($"/api/inventory/stocks/{partId}/1/opening-valuation",
            new InventoryOpeningValuationInput { UnitCost = 100 });
        Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.PostAsync($"/api/inventory/documents/{docId}/post", null)).StatusCode);

        var stocks = await _api.GetFromJsonAsync<InventoryStockDto[]>($"/api/inventory/stocks?partId={partId}");
        var stockNow = Assert.Single(stocks!);
        Assert.True(stockNow.IsOpeningValueReviewed);
        Assert.Equal(6, stockNow.Quantity);
        Assert.Equal(700, stockNow.InventoryValue);
    }

    [Theory]
    [InlineData(InventoryCostingMethod.WeightedAverage, 14, 15.2, 15.2, 1.2)]
    [InlineData(InventoryCostingMethod.Fifo, 20, 14, 20, 0)]
    [InlineData(InventoryCostingMethod.Lifo, 10, 16, 12, 2)]
    public async Task ValuationRebuildPreviewsAndRepricesLaterIssuesBeforeApplying(
        InventoryCostingMethod method, decimal currentValue, decimal issueCost, decimal remainingValue, decimal valueDelta)
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var partResponse = await _api.PostAsJsonAsync("/api/parts", new PartInput
        { Code = $"RBL-{suffix}", Name = "کالای بازسازی ارزش", StockQuantity = 0 });
        Assert.Equal(HttpStatusCode.Created, partResponse.StatusCode);
        var partId = (await partResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var warehouseResponse = await _api.PostAsJsonAsync("/api/inventory/warehouses", new WarehouseInput
        { Code = $"RBL-{suffix}", Name = "انبار بازسازی", CostingMethod = method });
        Assert.Equal(HttpStatusCode.Created, warehouseResponse.StatusCode);
        var warehouseId = (await warehouseResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        async Task<int> CreateAndPostReceiptAsync(DateTime date, decimal quantity, decimal unitCost)
        {
            var response = await _api.PostAsJsonAsync("/api/inventory/documents", new InventoryDocumentInput
            {
                DocumentTypeId = 2, DestinationWarehouseId = warehouseId, DocumentDate = date,
                Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = quantity, UnitCost = unitCost } }
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
            var post = await _api.PostAsync($"/api/inventory/documents/{id}/post", null);
            Assert.True(post.IsSuccessStatusCode, await post.Content.ReadAsStringAsync());
            return id;
        }

        // Post the later receipt first, then a backdated receipt. Replay must honor document date, not ledger insertion order.
        await CreateAndPostReceiptAsync(new DateTime(2024, 2, 3, 9, 0, 0, DateTimeKind.Utc), 2, 20);
        var earlyReceiptId = await CreateAndPostReceiptAsync(new DateTime(2024, 2, 1, 9, 0, 0, DateTimeKind.Utc), 3, 10);
        var issueResponse = await _api.PostAsJsonAsync("/api/inventory/documents", new InventoryDocumentInput
        {
            DocumentTypeId = 3, SourceWarehouseId = warehouseId,
            DocumentDate = new DateTime(2024, 2, 4, 9, 0, 0, DateTimeKind.Utc),
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 4 } }
        });
        Assert.Equal(HttpStatusCode.Created, issueResponse.StatusCode);
        var issueId = (await issueResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var issuePost = await _api.PostAsync($"/api/inventory/documents/{issueId}/post", null);
        Assert.True(issuePost.IsSuccessStatusCode, await issuePost.Content.ReadAsStringAsync());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
            var receiptLine = db.InventoryDocumentLines.Single(l => l.DocumentId == earlyReceiptId);
            receiptLine.UnitCost = 12;
            db.SaveChanges();
        }

        var previewResponse = await _api.PostAsJsonAsync("/api/inventory/valuation/rebuild", new InventoryValuationRebuildInput { Apply = false });
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        var preview = await previewResponse.Content.ReadFromJsonAsync<InventoryValuationRebuildResultDto>();
        Assert.NotNull(preview);
        Assert.True(preview!.CanApply, string.Join(" | ", preview.BlockingIssues));
        Assert.False(preview.Applied);
        Assert.True(preview.ChangedLedgerEntryCount >= 2);
        var unchangedStocks = await _api.GetFromJsonAsync<InventoryStockDto[]>($"/api/inventory/stocks?partId={partId}&warehouseId={warehouseId}");
        Assert.Equal(currentValue, Assert.Single(unchangedStocks!).InventoryValue);

        var applyResponse = await _api.PostAsJsonAsync("/api/inventory/valuation/rebuild", new InventoryValuationRebuildInput { Apply = true });
        Assert.Equal(HttpStatusCode.OK, applyResponse.StatusCode);
        var applied = await applyResponse.Content.ReadFromJsonAsync<InventoryValuationRebuildResultDto>();
        Assert.NotNull(applied);
        Assert.True(applied!.Applied);
        Assert.Equal(valueDelta, applied.RebuiltInventoryValue - applied.CurrentInventoryValue);

        var stockRows = await _api.GetFromJsonAsync<InventoryStockDto[]>($"/api/inventory/stocks?partId={partId}&warehouseId={warehouseId}");
        Assert.Equal(remainingValue, Assert.Single(stockRows!).InventoryValue);
        var issue = await _api.GetFromJsonAsync<JsonElement>($"/api/inventory/documents/{issueId}");
        Assert.Equal(issueCost, issue.GetProperty("lines")[0].GetProperty("unitCost").GetDecimal());
    }
}
