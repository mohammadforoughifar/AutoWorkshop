using System.Net.Http.Json;
using AutoWorkshop.Api;
using LegacyPart = AutoWorkshop.Domain.Part;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AutoWorkshop.Tests;

public class TotallInventoryDocumentOperationsTests(TestFactory factory) : IClassFixture<TestFactory>
{
    [Fact]
    public async Task ConfirmReceiptBuildsLedgerAndCancelReversesStock()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var ops = scope.ServiceProvider.GetRequiredService<TotallInventoryDocumentOperations>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new Warehouse { Code = "TW-" + suffix, Name = "انبار تست " + suffix };
        var product = new Product { Code = "TP-" + suffix, Name = "محصول تست " + suffix, PurchasePrice = 7m };
        var type = new InvDocType { Code = "TR-" + suffix, Name = "رسید تست", Nature = StockNature.Increase, RequiresPrice = true };
        db.TotallWarehouses.Add(warehouse); db.TotallProducts.Add(product); db.TotallInvDocTypes.Add(type);
        await db.SaveChangesAsync();
        var doc = new InvDoc
        {
            Number = "TR-" + suffix, DocTypeId = type.Id, WarehouseId = warehouse.Id, Date = DateTime.Today,
            Lines = { new InvDocLine { ProductId = product.Id, RowNo = 1, Quantity = 4m, UnitPrice = 12.5m } }
        };
        db.TotallInvDocs.Add(doc); await db.SaveChangesAsync();

        await ops.ConfirmAsync(doc.Id, "test");
        var stock = await db.TotallInvStocks.SingleAsync(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id);
        Assert.Equal(4m, stock.Quantity); Assert.Equal(50m, stock.Value);
        Assert.Single(await db.TotallInvLedger.Where(e => e.DocId == doc.Id).ToListAsync());

        await ops.CancelAsync(doc.Id);
        stock = await db.TotallInvStocks.SingleAsync(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id);
        Assert.Equal(0m, stock.Quantity); Assert.Equal(0m, stock.Value);
        Assert.Empty(await db.TotallInvLedger.Where(e => e.DocId == doc.Id).ToListAsync());
        Assert.Equal(InvDocStatus.Cancelled, (await db.TotallInvDocs.FindAsync(doc.Id))!.Status);
    }

    [Fact]
    public async Task TransferCarriesSourceCostIntoDestinationAndUnconfirmRebuildsBothWarehouses()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var ops = scope.ServiceProvider.GetRequiredService<TotallInventoryDocumentOperations>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var source = new Warehouse { Code = "TS-" + suffix, Name = "مبدأ " + suffix };
        var destination = new Warehouse { Code = "TD-" + suffix, Name = "مقصد " + suffix };
        var product = new Product { Code = "TP-" + suffix, Name = "کالای انتقال " + suffix, PurchasePrice = 3m, TrackSerial = true };
        var receiptType = new InvDocType { Code = "TI-" + suffix, Name = "رسید تست", Nature = StockNature.Increase };
        var transferType = new InvDocType { Code = "TX-" + suffix, Name = "انتقال تست", Nature = StockNature.Neutral, IsTransfer = true };
        db.TotallWarehouses.AddRange(source, destination); db.TotallProducts.Add(product); db.TotallInvDocTypes.AddRange(receiptType, transferType);
        await db.SaveChangesAsync();
        var receipt = new InvDoc { Number = "TI-" + suffix, DocTypeId = receiptType.Id, WarehouseId = source.Id, Date = DateTime.Today.AddDays(-1),
            Lines = { new InvDocLine { ProductId = product.Id, RowNo = 1, Quantity = 1m, UnitPrice = 20m, SerialNo = "SN-" + suffix } } };
        db.TotallInvDocs.Add(receipt); await db.SaveChangesAsync(); await ops.ConfirmAsync(receipt.Id, "test");
        var transfer = new InvDoc { Number = "TX-" + suffix, DocTypeId = transferType.Id, WarehouseId = source.Id, CounterWarehouseId = destination.Id, Date = DateTime.Today,
            Lines = { new InvDocLine { ProductId = product.Id, RowNo = 1, Quantity = 1m, SerialNo = "SN-" + suffix } } };
        db.TotallInvDocs.Add(transfer); await db.SaveChangesAsync(); await ops.ConfirmAsync(transfer.Id, "test");

        var sourceStock = await db.TotallInvStocks.SingleAsync(s => s.ProductId == product.Id && s.WarehouseId == source.Id);
        var destinationStock = await db.TotallInvStocks.SingleAsync(s => s.ProductId == product.Id && s.WarehouseId == destination.Id);
        Assert.Equal(0m, sourceStock.Quantity); Assert.Equal(0m, sourceStock.Value);
        Assert.Equal(1m, destinationStock.Quantity); Assert.Equal(20m, destinationStock.Value);
        Assert.Equal(20m, (await db.TotallInvDocLines.SingleAsync(l => l.DocId == transfer.Id)).OutCost);

        await ops.UnconfirmAsync(transfer.Id);
        sourceStock = await db.TotallInvStocks.SingleAsync(s => s.ProductId == product.Id && s.WarehouseId == source.Id);
        Assert.Equal(1m, sourceStock.Quantity);
        Assert.False(await db.TotallInvLedger.AnyAsync(e => e.DocId == transfer.Id));
        Assert.Equal(InvDocStatus.Draft, (await db.TotallInvDocs.FindAsync(transfer.Id))!.Status);
    }

    [Fact]
    public async Task KardexDateRangeReportsOpeningAndClosingBalancesAndStockListHasValue()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var ops = scope.ServiceProvider.GetRequiredService<TotallInventoryDocumentOperations>();
        using var api = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new Warehouse { Code = "KR-" + suffix, Name = "انبار کاردکس " + suffix };
        var product = new Product { Code = "KP-" + suffix, Name = "کالای کاردکس " + suffix };
        var type = new InvDocType { Code = "KI-" + suffix, Name = "رسید کاردکس", Nature = StockNature.Increase };
        db.TotallWarehouses.Add(warehouse); db.TotallProducts.Add(product); db.TotallInvDocTypes.Add(type); await db.SaveChangesAsync();
        var first = new InvDoc { Number = "KI1-" + suffix, DocTypeId = type.Id, WarehouseId = warehouse.Id, Date = DateTime.Today.AddDays(-1),
            Lines = { new InvDocLine { ProductId = product.Id, RowNo = 1, Quantity = 2m, UnitPrice = 10m } } };
        var second = new InvDoc { Number = "KI2-" + suffix, DocTypeId = type.Id, WarehouseId = warehouse.Id, Date = DateTime.Today,
            Lines = { new InvDocLine { ProductId = product.Id, RowNo = 1, Quantity = 1m, UnitPrice = 20m } } };
        db.TotallInvDocs.AddRange(first, second); await db.SaveChangesAsync();
        await ops.ConfirmAsync(first.Id, "test"); await ops.ConfirmAsync(second.Id, "test");

        var stockPage = await api.GetFromJsonAsync<TotallInvStockPage>($"/api/totall-inventory/stocks?warehouseId={warehouse.Id}&search={product.Code}&page=1&pageSize=10&belowOnly=false");
        var stock = Assert.Single(stockPage!.Items);
        Assert.Equal(3m, stock.Quantity); Assert.Equal(40m, stock.Value);
        var kardex = await api.GetFromJsonAsync<TotallInvKardexResult>($"/api/totall-inventory/kardex?productId={product.Id}&warehouseId={warehouse.Id}&from={DateTime.Today:yyyy-MM-dd}");
        Assert.NotNull(kardex);
        Assert.Equal(2m, kardex!.OpeningQty); Assert.Equal(20m, kardex.OpeningValue);
        Assert.Single(kardex.Rows); Assert.Equal(1m, kardex.TotalInQty); Assert.Equal(3m, kardex.ClosingQty); Assert.Equal(40m, kardex.ClosingValue);
    }

    [Fact]
    public async Task ChangingDefaultCostMethodRebuildsConfirmedLedgerAndStock()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var ops = scope.ServiceProvider.GetRequiredService<TotallInventoryDocumentOperations>();
        using var api = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new Warehouse { Code = "CS-" + suffix, Name = "انبار قیمت " + suffix };
        var product = new Product { Code = "CP-" + suffix, Name = "کالای قیمت " + suffix };
        var receiptType = new InvDocType { Code = "CR-" + suffix, Name = "رسید قیمت", Nature = StockNature.Increase };
        var issueType = new InvDocType { Code = "CO-" + suffix, Name = "حواله قیمت", Nature = StockNature.Decrease };
        db.TotallWarehouses.Add(warehouse); db.TotallProducts.Add(product); db.TotallInvDocTypes.AddRange(receiptType, issueType); await db.SaveChangesAsync();
        var receipt1 = new InvDoc { Number = "CR1-" + suffix, DocTypeId = receiptType.Id, WarehouseId = warehouse.Id, Date = DateTime.Today.AddDays(-3),
            Lines = { new InvDocLine { ProductId = product.Id, RowNo = 1, Quantity = 2m, UnitPrice = 10m } } };
        var receipt2 = new InvDoc { Number = "CR2-" + suffix, DocTypeId = receiptType.Id, WarehouseId = warehouse.Id, Date = DateTime.Today.AddDays(-2),
            Lines = { new InvDocLine { ProductId = product.Id, RowNo = 1, Quantity = 2m, UnitPrice = 20m } } };
        var issue = new InvDoc { Number = "CO-" + suffix, DocTypeId = issueType.Id, WarehouseId = warehouse.Id, Date = DateTime.Today.AddDays(-1),
            Lines = { new InvDocLine { ProductId = product.Id, RowNo = 1, Quantity = 3m } } };
        db.TotallInvDocs.AddRange(receipt1, receipt2, issue); await db.SaveChangesAsync();
        await ops.ConfirmAsync(receipt1.Id, "test"); await ops.ConfirmAsync(receipt2.Id, "test"); await ops.ConfirmAsync(issue.Id, "test");

        var response = await api.PutAsJsonAsync("/api/totall-inventory/settings", new WarehousingSettingsInput { CostingMethod = "FIFO" });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var line = await db.TotallInvDocLines.AsNoTracking().SingleAsync(l => l.DocId == issue.Id);
        var stock = await db.TotallInvStocks.AsNoTracking().SingleAsync(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id);
        Assert.InRange(line.OutCost ?? 0m, 13.333m, 13.334m);
        Assert.Equal(40m, (await db.TotallInvLedger.SingleAsync(e => e.DocId == issue.Id)).ValueOut);
        Assert.Equal(1m, stock.Quantity); Assert.Equal(20m, stock.Value); Assert.Equal(20m, stock.AvgCost);
    }

    [Fact]
    public async Task TaxableDocumentPersistsVatAndShowsIndependentPartyName()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>(); using var api = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new Warehouse { Code = "VP-" + suffix, Name = "انبار VAT " + suffix };
        var product = new Product { Code = "VP-" + suffix, Name = "کالای VAT " + suffix };
        var type = new InvDocType { Code = "VR-" + suffix, Name = "رسید مشمول مالیات", Nature = StockNature.Increase, RequiresParty = true, RequiresPrice = true };
        db.TotallWarehouses.Add(warehouse); db.TotallProducts.Add(product); db.TotallInvDocTypes.Add(type); await db.SaveChangesAsync();
        var partyResponse = await api.PostAsJsonAsync("/api/totall-inventory/parties", new TotallPartyInput { Name = "طرف تست " + suffix, Type = TotallPartyType.Supplier });
        Assert.True(partyResponse.IsSuccessStatusCode, await partyResponse.Content.ReadAsStringAsync());
        var party = (await partyResponse.Content.ReadFromJsonAsync<TotallPartyDto>())!;
        var response = await api.PostAsJsonAsync("/api/totall-inventory/documents", new InvDocInput
        {
            DocTypeId=type.Id, WarehouseId=warehouse.Id, PartyId=party.Id, Date=DateTime.Today,
            Lines={ new InvDocLineInput { ProductId=product.Id, Quantity=2m, UnitPrice=50m, Discount=10m, IsVatIncluded=true, VatRate=10m } }
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var doc = (await response.Content.ReadFromJsonAsync<InvDocDto>())!;
        Assert.Equal("طرف تست " + suffix, doc.PartyName); Assert.Equal(99m, doc.TotalValue);
        Assert.Equal(9m, Assert.Single(doc.Lines).VatAmount); Assert.Equal(99m, doc.Lines[0].Amount);
    }

    [Fact]
    public async Task AutoCodeSettingsGenerateCategoryPrefixAndSequenceForNewProduct()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>(); using var api = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new Warehouse { Code = "AC-" + suffix, Name = "انبار کد " + suffix };
        var category = new ProductCategory { Code = "G" + suffix, Name = "گروه کد " + suffix };
        db.TotallWarehouses.Add(warehouse); db.TotallProductCategories.Add(category); await db.SaveChangesAsync();
        var settings = await api.PutAsJsonAsync("/api/totall-inventory/settings", new WarehousingSettingsInput
        { AutoCodeFromCategory=true, CategoryCodeLength=2, ProductCodeLength=4, CodeDelimiter="-", CostingMethod="Average" });
        Assert.True(settings.IsSuccessStatusCode, await settings.Content.ReadAsStringAsync());
        var created = await api.PostAsJsonAsync("/api/totall-inventory/products", new ProductInput
        { Code="", Name="کالای کد خودکار " + suffix, CategoryId=category.Id, WarehouseId=warehouse.Id });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var product = (await created.Content.ReadFromJsonAsync<ProductDto>())!;
        Assert.Equal("G" + suffix + "-0001", product.Code);
    }

    [Fact]
    public async Task OutboundConfirmationRejectsInsufficientStockAndLeavesDraftUnchanged()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var ops = scope.ServiceProvider.GetRequiredService<TotallInventoryDocumentOperations>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new Warehouse { Code = "WO-" + suffix, Name = "انبار خروج " + suffix };
        var product = new Product { Code = "PO-" + suffix, Name = "کالای خروج " + suffix };
        var type = new InvDocType { Code = "TO-" + suffix, Name = "حواله تست", Nature = StockNature.Decrease };
        db.TotallWarehouses.Add(warehouse); db.TotallProducts.Add(product); db.TotallInvDocTypes.Add(type);
        await db.SaveChangesAsync();
        var doc = new InvDoc { Number = "TO-" + suffix, DocTypeId = type.Id, WarehouseId = warehouse.Id, Date = DateTime.Today,
            Lines = { new InvDocLine { ProductId = product.Id, RowNo = 1, Quantity = 1m } } };
        db.TotallInvDocs.Add(doc); await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => ops.ConfirmAsync(doc.Id, "test"));
        Assert.Equal(InvDocStatus.Draft, (await db.TotallInvDocs.FindAsync(doc.Id))!.Status);
        Assert.False(await db.TotallInvLedger.AnyAsync(e => e.DocId == doc.Id));
    }

    [Fact]
    public async Task ProductCatalogPagingAppliesSkipAndTakeOnTheApi()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        using var api = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        db.TotallProducts.AddRange(
            new Product { Code = "PG-A-" + suffix, Name = "صفحه A " + suffix, IsService = true },
            new Product { Code = "PG-B-" + suffix, Name = "صفحه B " + suffix, IsService = true },
            new Product { Code = "PG-C-" + suffix, Name = "صفحه C " + suffix, IsService = true });
        await db.SaveChangesAsync();

        var response = await api.GetAsync($"/api/totall-inventory/products/paged?search={suffix}&skip=1&take=1");
        var responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, responseBody);
        var page = System.Text.Json.JsonSerializer.Deserialize<ProductPageResult>(responseBody,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        Assert.NotNull(page);
        Assert.Equal(3, page!.TotalCount);
        Assert.Equal(1, page.Skip);
        Assert.Equal(1, page.Take);
        Assert.Single(page.Items);
        Assert.Equal("صفحه B " + suffix, page.Items[0].Name);
    }


    [Fact]
    public async Task UnificationDryRunMatchesExactCodeAndDoesNotChangeCatalogOrStock()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        using var api = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var code = "UNIFY-" + suffix;
        var legacy = new LegacyPart { Code = code, Name = "قطعه قدیمی " + suffix, StockQuantity = 3 };
        var canonical = new Product { Code = code, Name = "کالای توتال " + suffix, IsService = true };
        db.Parts.Add(legacy); db.TotallProducts.Add(canonical);
        await db.SaveChangesAsync();
        var partCount = await db.Parts.CountAsync();
        var productCount = await db.TotallProducts.CountAsync();

        var report = await api.GetFromJsonAsync<TotallProductUnificationDryRunDto>(
            "/api/totall-inventory/unification/dry-run");

        Assert.NotNull(report);
        Assert.Contains(report!.ReviewRows, row => row.LegacyPartId == legacy.Id
            && row.TotallProductId == canonical.Id && row.MatchStatus == "Matched but aggregate quantities differ; inspect warehouse-level balances");
        Assert.Equal(partCount, await db.Parts.CountAsync());
        Assert.Equal(productCount, await db.TotallProducts.CountAsync());
        Assert.Equal(3, legacy.StockQuantity);
    }

}
