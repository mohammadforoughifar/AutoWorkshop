using System.Net;
using System.Net.Http.Json;
using AutoWorkshop.Domain;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ErpWarehouse = AutoWorkshop.Domain.TotallInventory.Warehouse;

namespace AutoWorkshop.Tests;

/// <summary>
/// کالایی که در «تعریف کالا» (ERP توتال) ثبت می‌شود باید در کاتالوگ قطعات تعمیرگاه بازتاب پیدا کند،
/// چون انتخابگر «درخواست کالا از انبار» ایستگاه‌ها از همان کاتالوگ (/api/parts) می‌خواند.
/// </summary>
public sealed class ErpProductSyncTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private WorkshopDbContext NewScope(out IServiceScope scope)
    {
        scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
    }

    private static ProductInput ProductInputFor(string suffix, int warehouseId, string? code = null) => new()
    {
        Code = code ?? "ERP-" + suffix,
        Name = "کالای ERP " + suffix,
        Barcode = "BC-ERP-" + suffix,
        Unit = "عدد",
        PurchasePrice = 120m,
        SalePrice = 180m,
        TrackSerial = true,
        WarehouseId = warehouseId
    };

    [Fact]
    public async Task ProductSavedInErpIsImmediatelyVisibleInWorkshopCatalog()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        using var api = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new ErpWarehouse { Code = "W-" + suffix, Name = "انبار " + suffix };
        db.TotallWarehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var input = ProductInputFor(suffix, warehouse.Id);
        var created = await api.PostAsJsonAsync("/api/totall-inventory/products", input);
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var product = (await created.Content.ReadFromJsonAsync<ProductDto>())!;

        // همین حالا (بدون همگام‌سازی دستی) باید در انتخابگر ایستگاه باشد.
        var parts = await api.GetFromJsonAsync<PartDto[]>("/api/parts?q=" + Uri.EscapeDataString(input.Code));
        var mirror = Assert.Single(parts!);
        Assert.Equal(product.Id, mirror.TotallProductId);
        Assert.Equal(180m, mirror.SalePrice);
        Assert.Equal("عدد", mirror.Unit);
        Assert.True(mirror.TrackSerial);
        Assert.True(mirror.IsActive);
    }

    [Fact]
    public async Task EditingProductUpdatesMirrorWithoutDuplicatingIt()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        using var api = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new ErpWarehouse { Code = "W2-" + suffix, Name = "انبار ۲ " + suffix };
        db.TotallWarehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var input = ProductInputFor(suffix, warehouse.Id);
        var created = await api.PostAsJsonAsync("/api/totall-inventory/products", input);
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var product = (await created.Content.ReadFromJsonAsync<ProductDto>())!;

        input.Id = product.Id;
        input.Name = "نام ویرایش‌شده " + suffix;
        input.SalePrice = 250m;
        input.TrackSerial = false;
        var updated = await api.PostAsJsonAsync("/api/totall-inventory/products", input);
        Assert.True(updated.IsSuccessStatusCode, await updated.Content.ReadAsStringAsync());

        var parts = await api.GetFromJsonAsync<PartDto[]>("/api/parts?q=" + Uri.EscapeDataString(input.Code));
        var mirror = Assert.Single(parts!);
        Assert.Equal("نام ویرایش‌شده " + suffix, mirror.Name);
        Assert.Equal(250m, mirror.SalePrice);
        Assert.False(mirror.TrackSerial);

        // همگام‌سازی دستی هم رکورد تکراری نمی‌سازد.
        var sync = await api.PostAsync("/api/totall-inventory/products/sync-to-workshop", null);
        Assert.True(sync.IsSuccessStatusCode, await sync.Content.ReadAsStringAsync());
        var result = (await sync.Content.ReadFromJsonAsync<ErpCatalogSyncResultDto>())!;
        Assert.Equal(0, result.Created);
        var afterSync = await api.GetFromJsonAsync<PartDto[]>("/api/parts?q=" + Uri.EscapeDataString(input.Code));
        Assert.Single(afterSync!);
    }

    [Fact]
    public async Task ServiceProductsAreNotMirroredAndDeletedProductsDeactivateTheirPart()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        using var api = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new ErpWarehouse { Code = "W3-" + suffix, Name = "انبار ۳ " + suffix };
        db.TotallWarehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var serviceInput = ProductInputFor(suffix + "S", warehouse.Id, "SRV-" + suffix);
        serviceInput.IsService = true;
        serviceInput.WarehouseId = null;
        var serviceCreated = await api.PostAsJsonAsync("/api/totall-inventory/products", serviceInput);
        Assert.True(serviceCreated.IsSuccessStatusCode, await serviceCreated.Content.ReadAsStringAsync());
        var serviceParts = await api.GetFromJsonAsync<PartDto[]>("/api/parts?q=" + Uri.EscapeDataString(serviceInput.Code));
        Assert.Empty(serviceParts!);

        var stockInput = ProductInputFor(suffix, warehouse.Id);
        var stockCreated = await api.PostAsJsonAsync("/api/totall-inventory/products", stockInput);
        Assert.True(stockCreated.IsSuccessStatusCode, await stockCreated.Content.ReadAsStringAsync());
        var product = (await stockCreated.Content.ReadFromJsonAsync<ProductDto>())!;
        var beforeDelete = await api.GetFromJsonAsync<PartDto[]>("/api/parts?q=" + Uri.EscapeDataString(stockInput.Code));
        Assert.True(Assert.Single(beforeDelete!).IsActive);

        var deleted = await api.DeleteAsync($"/api/totall-inventory/products/{product.Id}");
        Assert.True(deleted.IsSuccessStatusCode, await deleted.Content.ReadAsStringAsync());

        var afterDelete = await api.GetFromJsonAsync<PartDto[]>("/api/parts?q=" + Uri.EscapeDataString(stockInput.Code));
        Assert.False(Assert.Single(afterDelete!).IsActive);
    }

    [Fact]
    public async Task ExistingManualPartWithSameCodeIsLinkedInsteadOfDuplicated()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        using var api = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new ErpWarehouse { Code = "W4-" + suffix, Name = "انبار ۴ " + suffix };
        db.TotallWarehouses.Add(warehouse);
        var code = "SHARED-" + suffix;
        var manualPart = new Part { Code = code, Name = "قطعهٔ دستی " + suffix, Unit = "عدد" };
        db.Parts.Add(manualPart);
        await db.SaveChangesAsync();

        var input = ProductInputFor(suffix, warehouse.Id, code);
        var created = await api.PostAsJsonAsync("/api/totall-inventory/products", input);
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());

        var parts = await api.GetFromJsonAsync<PartDto[]>("/api/parts?q=" + Uri.EscapeDataString(code));
        var mirror = Assert.Single(parts!);
        Assert.Equal(manualPart.Id, mirror.Id);
        Assert.NotNull(mirror.TotallProductId);
        Assert.Equal("کالای ERP " + suffix, mirror.Name);
    }
}
