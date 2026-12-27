using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public sealed class InventoryProductAttributeTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task ListAttributeRoundTripsOptionsAndCanBeUpdatedAndDeleted()
    {
        var input = new InventoryProductAttributeInput
        {
            Name = "رنگ بدنه", Code = "BODY-COLOR", ValueType = InventoryAttributeValueType.List,
            IsRequired = true, ShowInList = true, Options =
            {
                new InventoryProductAttributeOptionInput { Title = "مشکی" },
                new InventoryProductAttributeOptionInput { Title = "سفید" }
            }
        };
        var createdResponse = await _api.PostAsJsonAsync("/api/inventory/product-attributes", input);
        Assert.Equal(HttpStatusCode.OK, createdResponse.StatusCode);
        var created = await createdResponse.Content.ReadFromJsonAsync<InventoryProductAttributeDto>();
        Assert.NotNull(created);
        Assert.True(created!.Id > 0);
        Assert.Equal(2, created.Options.Count);
        Assert.All(created.Options, option => Assert.True(option.Id > 0));

        var listed = await _api.GetFromJsonAsync<InventoryProductAttributeDto[]>("/api/inventory/product-attributes?activeOnly=true");
        var single = Assert.Single(listed!, a => a.Id == created.Id);
        Assert.Equal(InventoryAttributeValueType.List, single.ValueType);
        Assert.True(single.IsRequired);

        var update = new InventoryProductAttributeInput
        {
            Id = created.Id, Name = "رنگ قطعه", Code = "BODY-COLOR", ValueType = InventoryAttributeValueType.List,
            IsRequired = true, ShowInList = false,
            Options =
            {
                new InventoryProductAttributeOptionInput { Id = created.Options[0].Id, Title = "ذغالی" },
                new InventoryProductAttributeOptionInput { Id = created.Options[1].Id, Title = "سفید" },
                new InventoryProductAttributeOptionInput { Title = "نقره‌ای" }
            }
        };
        var updateResponse = await _api.PostAsJsonAsync("/api/inventory/product-attributes", update);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<InventoryProductAttributeDto>();
        Assert.Equal("رنگ قطعه", updated!.Name);
        Assert.Equal(new[] { "ذغالی", "سفید", "نقره‌ای" }, updated.Options.Select(o => o.Title).ToArray());

        Assert.Equal(HttpStatusCode.OK, (await _api.DeleteAsync($"/api/inventory/product-attributes/{created.Id}")).StatusCode);
        var remaining = await _api.GetFromJsonAsync<InventoryProductAttributeDto[]>("/api/inventory/product-attributes") ?? Array.Empty<InventoryProductAttributeDto>();
        Assert.DoesNotContain(remaining, a => a.Id == created.Id);
    }

    [Fact]
    public async Task ListAttributeRequiresOptionsAndOptionNamesMustBeUnique()
    {
        var missingOptions = await _api.PostAsJsonAsync("/api/inventory/product-attributes", new InventoryProductAttributeInput
        { Name = "گزینه‌ای", ValueType = InventoryAttributeValueType.List });
        Assert.Equal(HttpStatusCode.BadRequest, missingOptions.StatusCode);

        var duplicateOptions = await _api.PostAsJsonAsync("/api/inventory/product-attributes", new InventoryProductAttributeInput
        {
            Name = "گزینه‌های تکراری", ValueType = InventoryAttributeValueType.List,
            Options = { new() { Title = "قرمز" }, new() { Title = " قرمز " } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, duplicateOptions.StatusCode);
    }

    [Fact]
    public async Task RequiredAttributeIsEnforcedAndTypedValuePersistsWithPart()
    {
        var definitionResponse = await _api.PostAsJsonAsync("/api/inventory/product-attributes", new InventoryProductAttributeInput
        {
            Name = "کد رنگ", ValueType = InventoryAttributeValueType.Text, IsRequired = true
        });
        Assert.Equal(HttpStatusCode.OK, definitionResponse.StatusCode);
        var definition = await definitionResponse.Content.ReadFromJsonAsync<InventoryProductAttributeDto>();
        Assert.NotNull(definition);

        var missing = await _api.PostAsJsonAsync("/api/parts", new PartInput
        { Code = "ATTR-MISSING-" + Guid.NewGuid().ToString("N")[..8], Name = "کالای بدون ویژگی" });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Contains("الزامی", await missing.Content.ReadAsStringAsync());

        var code = "ATTR-OK-" + Guid.NewGuid().ToString("N")[..8];
        var createdResponse = await _api.PostAsJsonAsync("/api/parts", new PartInput
        {
            Code = code, Name = "قطعه با ویژگی", Attributes = new()
            {
                new InventoryProductAttributeValueInput { AttributeId = definition!.Id, TextValue = "RAL-9005" }
            }
        });
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var created = await createdResponse.Content.ReadFromJsonAsync<JsonElement>();
        var partId = created.GetProperty("id").GetInt32();

        var values = await _api.GetFromJsonAsync<InventoryProductAttributeValueDto[]>($"/api/inventory/parts/{partId}/attributes");
        var value = Assert.Single(values!);
        Assert.Equal("کد رنگ", value.AttributeName);
        Assert.Equal("RAL-9005", value.TextValue);

        var invalidUpdate = await _api.PutAsJsonAsync($"/api/parts/{partId}", new PartInput
        {
            Code = code, Name = "نام نباید ذخیره شود", Attributes = new()
            {
                new InventoryProductAttributeValueInput { AttributeId = definition.Id, NumberValue = 99 }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidUpdate.StatusCode);
        var valuesAfterFailure = await _api.GetFromJsonAsync<InventoryProductAttributeValueDto[]>($"/api/inventory/parts/{partId}/attributes");
        Assert.Equal("RAL-9005", Assert.Single(valuesAfterFailure!).TextValue);
    }

    [Fact]
    public async Task AttributeEndpointsRequireWarehouseOrAdminRole()
    {
        using var client = factory.CreateApiClient();
        client.DefaultRequestHeaders.Remove("X-Acting-Role");
        client.DefaultRequestHeaders.Add("X-Acting-Role", "Technician");
        var response = await client.GetAsync("/api/inventory/product-attributes");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
