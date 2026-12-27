using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public class InventoryCutoverReadinessTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task PreflightIsReadOnlyAndNeverApprovesSqliteAsOperationalCutover()
    {
        var stocksBefore = await _api.GetFromJsonAsync<JsonElement[]>("/api/inventory/stocks");
        var ledgerBefore = await _api.GetFromJsonAsync<JsonElement[]>("/api/inventory/ledger");

        var response = await _api.GetAsync("/api/inventory/cutover-readiness");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var result = await response.Content.ReadFromJsonAsync<InventoryCutoverReadinessDto>();

        Assert.NotNull(result);
        Assert.False(result!.IsSqlServer);
        Assert.False(result.TechnicalPreflightPassed);
        Assert.True(result.ManualOperationalApprovalRequired);
        Assert.False(result.DataChanged);
        Assert.True(result.FeatureFlagsConsistent);
        Assert.Contains(result.Checks, c => c.Code == "sql-server" && !c.Passed);

        var stocksAfter = await _api.GetFromJsonAsync<JsonElement[]>("/api/inventory/stocks");
        var ledgerAfter = await _api.GetFromJsonAsync<JsonElement[]>("/api/inventory/ledger");
        Assert.Equal(JsonSerializer.Serialize(stocksBefore), JsonSerializer.Serialize(stocksAfter));
        Assert.Equal(JsonSerializer.Serialize(ledgerBefore), JsonSerializer.Serialize(ledgerAfter));
    }
}
