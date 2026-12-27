using System.Net;
using System.Net.Http.Json;
using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public sealed class PartInventoryCatalogTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task InventoryCatalogFieldsRoundTripThroughCreateEditAndSearch()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var code = "CATALOG-" + suffix;
        var input = new PartInput
        {
            Code = code, Name = "قطعهٔ کامل", EnName = "Full Part", Brand = "Brand X", Model = "M-1",
            PartNumber = "PN-" + suffix, Barcode = "BC-" + suffix, SecondUnit = "بسته", UnitFactor = 6,
            Unit = "عدد", ReorderPoint = 2.5m, MaxStock = 40.5m, MinOrderQty = 3m,
            TrackBatch = true, TrackSerial = true, TrackExpiry = true, ShelfLifeDays = 365,
            Weight = 1.25m, Length = 10.5m, Width = 4.25m, Height = 2.75m,
            Location = "A-02", Description = "شرح مشخصات", Note = "یادداشت انبار"
        };
        var createResponse = await _api.PostAsJsonAsync("/api/parts", input);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var search = await _api.GetFromJsonAsync<PartDto[]>("/api/parts?q=" + Uri.EscapeDataString(input.Barcode!));
        var created = Assert.Single(search!);
        Assert.Equal(input.EnName, created.EnName);
        Assert.Equal(input.SecondUnit, created.SecondUnit);
        Assert.Equal(6m, created.UnitFactor);
        Assert.Equal(input.Barcode, created.Barcode);
        Assert.Equal(2.5m, created.ReorderPoint);
        Assert.Equal(40.5m, created.MaxStock);
        Assert.True(created.TrackBatch && created.TrackSerial && created.TrackExpiry);
        Assert.Equal(365, created.ShelfLifeDays);
        Assert.Equal(10.5m, created.Length);
        Assert.Equal("شرح مشخصات", created.Description);

        input.Name = "قطعهٔ ویرایش‌شده";
        input.UnitFactor = 12;
        input.SecondUnit = "کارتن";
        input.TrackSerial = false;
        var updateResponse = await _api.PutAsJsonAsync($"/api/parts/{created.Id}", input);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<PartDto>();
        Assert.Equal("قطعهٔ ویرایش‌شده", updated!.Name);
        Assert.Equal(12m, updated.UnitFactor);
        Assert.Equal("کارتن", updated.SecondUnit);
        Assert.False(updated.TrackSerial);
    }

    [Fact]
    public async Task InvalidUnitConversionAndNegativeStockThresholdsAreRejected()
    {
        var badFactor = await _api.PostAsJsonAsync("/api/parts", new PartInput
        {
            Code = "BAD-FACTOR-" + Guid.NewGuid().ToString("N")[..8], Name = "ضریب نامعتبر",
            SecondUnit = "کارتن", UnitFactor = 0
        });
        Assert.Equal(HttpStatusCode.BadRequest, badFactor.StatusCode);

        var negativeThreshold = await _api.PostAsJsonAsync("/api/parts", new PartInput
        {
            Code = "BAD-THRESHOLD-" + Guid.NewGuid().ToString("N")[..8], Name = "نقطه سفارش منفی",
            ReorderPoint = -1
        });
        Assert.Equal(HttpStatusCode.BadRequest, negativeThreshold.StatusCode);
    }
}
