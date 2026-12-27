using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public class InventoryDocumentTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task DraftReceiptTransferAndIssuePostAtomicallyToLedger()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var partResponse = await _api.PostAsJsonAsync("/api/parts", new PartInput
        { Code = $"DOC-{suffix}", Name = "قطعه آزمون سند", Category = "آزمایش", StockQuantity = 0 });
        Assert.Equal(HttpStatusCode.Created, partResponse.StatusCode);
        var partId = (await partResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var warehouseResponse = await _api.PostAsJsonAsync("/api/inventory/warehouses", new WarehouseInput
        { Code = $"AUX-{suffix}", Name = "انبار کمکی آزمون" });
        Assert.Equal(HttpStatusCode.Created, warehouseResponse.StatusCode);
        var auxiliaryId = (await warehouseResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var receipt = await CreateDraftAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 2, DestinationWarehouseId = 1, Reference = "رسید آزمون",
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 10, UnitCost = 100 } }
        });
        Assert.Equal(InventoryDocumentStatus.Draft, receipt.GetProperty("status").Deserialize<InventoryDocumentStatus>());
        Assert.Equal(HttpStatusCode.OK, (await _api.PostAsync($"/api/inventory/documents/{receipt.GetProperty("id").GetInt32()}/post", null)).StatusCode);
        await AssertStock(partId, 1, 10, 1000);

        var transfer = await CreateDraftAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 4, SourceWarehouseId = 1, DestinationWarehouseId = auxiliaryId,
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 4 } }
        });
        var transferPost = await _api.PostAsync($"/api/inventory/documents/{transfer.GetProperty("id").GetInt32()}/post", null);
        Assert.True(transferPost.StatusCode == HttpStatusCode.OK, await transferPost.Content.ReadAsStringAsync());
        await AssertStock(partId, 1, 6, 600);
        await AssertStock(partId, auxiliaryId, 4, 400);

        var tooMuch = await CreateDraftAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 3, SourceWarehouseId = auxiliaryId,
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 5 } }
        });
        var rejected = await _api.PostAsync($"/api/inventory/documents/{tooMuch.GetProperty("id").GetInt32()}/post", null);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var stillDraft = await _api.GetFromJsonAsync<JsonElement>($"/api/inventory/documents/{tooMuch.GetProperty("id").GetInt32()}");
        Assert.Equal((int)InventoryDocumentStatus.Draft, stillDraft.GetProperty("status").GetInt32());
        await AssertStock(partId, auxiliaryId, 4, 400);

        var issue = await CreateDraftAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 3, SourceWarehouseId = auxiliaryId,
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 2 } }
        });
        Assert.Equal(HttpStatusCode.OK, (await _api.PostAsync($"/api/inventory/documents/{issue.GetProperty("id").GetInt32()}/post", null)).StatusCode);
        await AssertStock(partId, auxiliaryId, 2, 200);
        var postedIssue = await _api.GetFromJsonAsync<JsonElement>($"/api/inventory/documents/{issue.GetProperty("id").GetInt32()}");
        Assert.Equal(100m, postedIssue.GetProperty("lines")[0].GetProperty("unitCost").GetDecimal());
        var ledger = await _api.GetFromJsonAsync<JsonElement[]>("/api/inventory/ledger?partId=" + partId);
        Assert.Equal(4, ledger!.Length);
        var mirroredPart = await _api.GetFromJsonAsync<JsonElement[]>($"/api/parts?q=DOC-{suffix}");
        Assert.Equal(8, Assert.Single(mirroredPart!).GetProperty("stockQuantity").GetInt32());
        var reconciliationResponse = await _api.GetAsync("/api/inventory/reconciliation");
        Assert.True(reconciliationResponse.IsSuccessStatusCode, await reconciliationResponse.Content.ReadAsStringAsync());
        var reconciliation = await reconciliationResponse.Content.ReadFromJsonAsync<InventoryReconciliationReportDto>();
        Assert.NotNull(reconciliation);
        Assert.True(reconciliation!.DataReconciled, string.Join(" | ", reconciliation.BlockingIssues));
    }

    [Fact]
    public async Task BatchSerialAndExpiryAreRequiredPersistedAndValidatedAcrossMovements()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var partResponse = await _api.PostAsJsonAsync("/api/parts", new PartInput
        {
            Code = $"TRK-{suffix}", Name = "کالای رهگیری‌شده", StockQuantity = 0,
            TrackBatch = true, TrackSerial = true, TrackExpiry = true
        });
        Assert.Equal(HttpStatusCode.Created, partResponse.StatusCode);
        var partId = (await partResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var missingTracking = await _api.PostAsJsonAsync("/api/inventory/documents", new InventoryDocumentInput
        {
            DocumentTypeId = 2, DestinationWarehouseId = 1,
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 1, UnitCost = 25 } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingTracking.StatusCode);

        var expiry = DateTime.UtcNow.Date.AddMonths(6);
        var receipt = await CreateDraftAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 2, DestinationWarehouseId = 1,
            Lines = { new InventoryDocumentLineInput
            { PartId = partId, Quantity = 1, UnitCost = 25, BatchNumber = "LOT-01", SerialNumber = "SER-01", ExpiryDate = expiry } }
        });
        var receiptId = receipt.GetProperty("id").GetInt32();
        var posted = await _api.PostAsync($"/api/inventory/documents/{receiptId}/post", null);
        Assert.True(posted.IsSuccessStatusCode, await posted.Content.ReadAsStringAsync());

        var details = await _api.GetFromJsonAsync<JsonElement>($"/api/inventory/documents/{receiptId}");
        var line = details.GetProperty("lines")[0];
        Assert.Equal("LOT-01", line.GetProperty("batchNumber").GetString());
        Assert.Equal("SER-01", line.GetProperty("serialNumber").GetString());
        Assert.Equal(expiry, line.GetProperty("expiryDate").GetDateTime());

        var duplicateReceipt = await _api.PostAsJsonAsync("/api/inventory/documents", new InventoryDocumentInput
        {
            DocumentTypeId = 2, DestinationWarehouseId = 1,
            Lines = { new InventoryDocumentLineInput
            { PartId = partId, Quantity = 1, UnitCost = 25, BatchNumber = "LOT-01", SerialNumber = "ser-01", ExpiryDate = expiry } }
        });
        Assert.True(duplicateReceipt.IsSuccessStatusCode, await duplicateReceipt.Content.ReadAsStringAsync());
        var duplicateId = (await duplicateReceipt.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var duplicatePost = await _api.PostAsync($"/api/inventory/documents/{duplicateId}/post", null);
        Assert.Equal(HttpStatusCode.BadRequest, duplicatePost.StatusCode);

        var ledger = await _api.GetFromJsonAsync<JsonElement[]>($"/api/inventory/ledger?partId={partId}");
        Assert.Equal("LOT-01", Assert.Single(ledger!).GetProperty("batchNumber").GetString());
        Assert.Equal("SER-01", Assert.Single(ledger!).GetProperty("serialNumber").GetString());
    }

    [Theory]
    [InlineData(InventoryCostingMethod.Fifo, 12.5, 20)]
    [InlineData(InventoryCostingMethod.Lifo, 15, 10)]
    public async Task FifoAndLifoIssueFromTheExpectedReceiptLayers(InventoryCostingMethod method, decimal issueCost, decimal remainingValue)
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var partResponse = await _api.PostAsJsonAsync("/api/parts", new PartInput
        { Code = $"LAY-{suffix}", Name = "کالای لایه‌ای", StockQuantity = 0 });
        Assert.Equal(HttpStatusCode.Created, partResponse.StatusCode);
        var partId = (await partResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var warehouseResponse = await _api.PostAsJsonAsync("/api/inventory/warehouses", new WarehouseInput
        { Code = $"LAY-{suffix}", Name = "انبار لایه‌ای", CostingMethod = method });
        Assert.Equal(HttpStatusCode.Created, warehouseResponse.StatusCode);
        var warehouseId = (await warehouseResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        foreach (var (quantity, cost) in new[] { (3m, 10m), (2m, 20m) })
        {
            var receipt = await CreateDraftAsync(new InventoryDocumentInput
            {
                DocumentTypeId = 2, DestinationWarehouseId = warehouseId,
                Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = quantity, UnitCost = cost } }
            });
            var posted = await _api.PostAsync($"/api/inventory/documents/{receipt.GetProperty("id").GetInt32()}/post", null);
            Assert.True(posted.IsSuccessStatusCode, await posted.Content.ReadAsStringAsync());
        }

        var methodChange = await _api.PutAsJsonAsync($"/api/inventory/warehouses/{warehouseId}", new WarehouseInput
        { Code = $"LAY-{suffix}", Name = "انبار لایه‌ای", CostingMethod = InventoryCostingMethod.WeightedAverage });
        Assert.Equal(HttpStatusCode.BadRequest, methodChange.StatusCode);

        var issue = await CreateDraftAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 3, SourceWarehouseId = warehouseId,
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 4 } }
        });
        var issuePost = await _api.PostAsync($"/api/inventory/documents/{issue.GetProperty("id").GetInt32()}/post", null);
        Assert.True(issuePost.IsSuccessStatusCode, await issuePost.Content.ReadAsStringAsync());
        var postedIssue = await _api.GetFromJsonAsync<JsonElement>($"/api/inventory/documents/{issue.GetProperty("id").GetInt32()}");
        Assert.Equal(issueCost, postedIssue.GetProperty("lines")[0].GetProperty("unitCost").GetDecimal());
        await AssertStock(partId, warehouseId, 1, remainingValue);
    }

    [Theory]
    [InlineData(InventoryCostingMethod.Fifo, 12.5, 20, 50)]
    [InlineData(InventoryCostingMethod.Lifo, 15, 10, 60)]
    public async Task FifoAndLifoTransferCarryTheSourceCostToDestination(
        InventoryCostingMethod sourceMethod, decimal transferUnitCost, decimal sourceRemainingValue, decimal transferValue)
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var partResponse = await _api.PostAsJsonAsync("/api/parts", new PartInput
        { Code = $"XFR-{suffix}", Name = "کالای انتقال لایه‌ای", StockQuantity = 0 });
        Assert.Equal(HttpStatusCode.Created, partResponse.StatusCode);
        var partId = (await partResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        async Task<int> NewWarehouse(string code, InventoryCostingMethod method)
        {
            var response = await _api.PostAsJsonAsync("/api/inventory/warehouses", new WarehouseInput
            { Code = code, Name = code, CostingMethod = method });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        }
        var sourceId = await NewWarehouse($"SRC-{suffix}", sourceMethod);
        var destinationId = await NewWarehouse($"DST-{suffix}", InventoryCostingMethod.Lifo);

        foreach (var (quantity, cost) in new[] { (3m, 10m), (2m, 20m) })
        {
            var receipt = await CreateDraftAsync(new InventoryDocumentInput
            {
                DocumentTypeId = 2, DestinationWarehouseId = sourceId,
                Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = quantity, UnitCost = cost } }
            });
            var post = await _api.PostAsync($"/api/inventory/documents/{receipt.GetProperty("id").GetInt32()}/post", null);
            Assert.True(post.IsSuccessStatusCode, await post.Content.ReadAsStringAsync());
        }

        var transfer = await CreateDraftAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 4, SourceWarehouseId = sourceId, DestinationWarehouseId = destinationId,
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 4 } }
        });
        var transferPost = await _api.PostAsync($"/api/inventory/documents/{transfer.GetProperty("id").GetInt32()}/post", null);
        Assert.True(transferPost.IsSuccessStatusCode, await transferPost.Content.ReadAsStringAsync());
        var postedTransfer = await _api.GetFromJsonAsync<JsonElement>($"/api/inventory/documents/{transfer.GetProperty("id").GetInt32()}");
        Assert.Equal(transferUnitCost, postedTransfer.GetProperty("lines")[0].GetProperty("unitCost").GetDecimal());
        await AssertStock(partId, sourceId, 1, sourceRemainingValue);
        await AssertStock(partId, destinationId, 4, transferValue);
    }

    [Fact]
    public async Task KardexDateRangeCarriesOpeningBalanceAndStockReportFiltersCorrectly()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var partResponse = await _api.PostAsJsonAsync("/api/parts", new PartInput
        { Code = $"KDX-{suffix}", Name = "کالای کاردکس", MinStockLevel = 2, StockQuantity = 0 });
        Assert.Equal(HttpStatusCode.Created, partResponse.StatusCode);
        var partId = (await partResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var warehouseResponse = await _api.PostAsJsonAsync("/api/inventory/warehouses", new WarehouseInput
        { Code = $"KDX-{suffix}", Name = "انبار کاردکس" });
        Assert.Equal(HttpStatusCode.Created, warehouseResponse.StatusCode);
        var warehouseId = (await warehouseResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        async Task PostAsync(InventoryDocumentInput input)
        {
            var draft = await CreateDraftAsync(input);
            var response = await _api.PostAsync($"/api/inventory/documents/{draft.GetProperty("id").GetInt32()}/post", null);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }

        await PostAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 2, DestinationWarehouseId = warehouseId, DocumentDate = new DateTime(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc),
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 3, UnitCost = 10 } }
        });
        await PostAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 2, DestinationWarehouseId = warehouseId, DocumentDate = new DateTime(2024, 1, 3, 9, 0, 0, DateTimeKind.Utc),
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 2, UnitCost = 20 } }
        });
        await PostAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 3, SourceWarehouseId = warehouseId, DocumentDate = new DateTime(2024, 1, 5, 9, 0, 0, DateTimeKind.Utc),
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 4 } }
        });

        var kardex = await _api.GetFromJsonAsync<InventoryKardexReportDto>(
            $"/api/inventory/kardex?partId={partId}&warehouseId={warehouseId}&fromDate=2024-01-03&toDate=2024-01-05");
        Assert.NotNull(kardex);
        Assert.Equal(3, kardex!.OpeningQuantity);
        Assert.Equal(30, kardex.OpeningValue);
        Assert.Equal(-2, kardex.PeriodQuantityChange);
        Assert.Equal(-16, kardex.PeriodValueChange);
        Assert.Equal(1, kardex.ClosingQuantity);
        Assert.Equal(14, kardex.ClosingValue);
        Assert.Equal(2, kardex.Entries.Count);
        Assert.Equal(1, kardex.Entries[^1].BalanceQuantity);

        var report = await _api.GetFromJsonAsync<InventoryStockReportDto>(
            $"/api/inventory/stock-report?warehouseId={warehouseId}&q=KDX-{suffix}&lowStockOnly=true&page=1&pageSize=10");
        Assert.NotNull(report);
        var row = Assert.Single(report!.Items);
        Assert.Equal(partId, row.PartId);
        Assert.True(row.IsLowStock);
        Assert.Equal(1, row.Quantity);
        Assert.Equal(14, row.InventoryValue);
        Assert.Equal(1, report.TotalCount);
        Assert.Equal(1, report.TotalQuantity);
        Assert.Equal(14, report.TotalValue);
    }

    [Fact]
    public async Task PostedReceiptCanOnlyBeCorrectedThroughOneLinkedFullReversalDraft()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var partResponse = await _api.PostAsJsonAsync("/api/parts", new PartInput
        { Code = $"REV-{suffix}", Name = "کالای سند معکوس", StockQuantity = 0 });
        Assert.Equal(HttpStatusCode.Created, partResponse.StatusCode);
        var partId = (await partResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var warehouseResponse = await _api.PostAsJsonAsync("/api/inventory/warehouses", new WarehouseInput
        { Code = $"REV-{suffix}", Name = "انبار سند معکوس" });
        Assert.Equal(HttpStatusCode.Created, warehouseResponse.StatusCode);
        var warehouseId = (await warehouseResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var original = await CreateDraftAsync(new InventoryDocumentInput
        {
            DocumentTypeId = 2, DestinationWarehouseId = warehouseId,
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 3, UnitCost = 100 } }
        });
        var originalId = original.GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await _api.PostAsync($"/api/inventory/documents/{originalId}/post", null)).StatusCode);

        var reverseResponse = await _api.PostAsJsonAsync($"/api/inventory/documents/{originalId}/reverse",
            new InventoryDocumentReversalInput { Reason = "ابطال اشتباه در رسید" });
        Assert.Equal(HttpStatusCode.Created, reverseResponse.StatusCode);
        var reversal = await reverseResponse.Content.ReadFromJsonAsync<JsonElement>();
        var reversalId = reversal!.GetProperty("id").GetInt32();
        Assert.Equal(originalId, reversal.GetProperty("reversalOfDocumentId").GetInt32());
        Assert.Equal((int)InventoryDocumentKind.Issue, reversal.GetProperty("kind").GetInt32());
        Assert.Equal(3, reversal.GetProperty("lines")[0].GetProperty("quantity").GetDecimal());

        var originalDto = await _api.GetFromJsonAsync<JsonElement>($"/api/inventory/documents/{originalId}");
        Assert.Equal(reversalId, originalDto.GetProperty("reversedByDocumentId").GetInt32());
        var duplicate = await _api.PostAsJsonAsync($"/api/inventory/documents/{originalId}/reverse",
            new InventoryDocumentReversalInput { Reason = "تکرار ناخواسته" });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        var editReversal = await _api.PutAsJsonAsync($"/api/inventory/documents/{reversalId}", new InventoryDocumentInput
        {
            DocumentTypeId = 3, SourceWarehouseId = warehouseId,
            Lines = { new InventoryDocumentLineInput { PartId = partId, Quantity = 1 } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, editReversal.StatusCode);

        var postReversal = await _api.PostAsync($"/api/inventory/documents/{reversalId}/post", null);
        Assert.True(postReversal.IsSuccessStatusCode, await postReversal.Content.ReadAsStringAsync());
        await AssertStock(partId, warehouseId, 0, 0);
        var originalStillPosted = await _api.GetFromJsonAsync<JsonElement>($"/api/inventory/documents/{originalId}");
        Assert.Equal((int)InventoryDocumentStatus.Posted, originalStillPosted.GetProperty("status").GetInt32());
    }

    private async Task<JsonElement> CreateDraftAsync(InventoryDocumentInput input)
    {
        var response = await _api.PostAsJsonAsync("/api/inventory/documents", input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }

    private async Task AssertStock(int partId, int warehouseId, decimal quantity, decimal value)
    {
        var response = await _api.GetFromJsonAsync<JsonElement[]>("/api/inventory/stocks?partId=" + partId + "&warehouseId=" + warehouseId);
        var stock = Assert.Single(response!);
        Assert.Equal(quantity, stock.GetProperty("quantity").GetDecimal());
        Assert.Equal(value, stock.GetProperty("inventoryValue").GetDecimal());
    }
}
