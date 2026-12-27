using Xunit;
namespace AutoWorkshop.Tests;
public class SwaggerDocumentTests(TestFactory factory) : IClassFixture<TestFactory>
{
    [Fact]
    public async Task SwaggerJsonLoads()
    {
        using var client = factory.CreateApiClient();
        var response = await client.GetAsync("/swagger/v1/swagger.json");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
    }
}
