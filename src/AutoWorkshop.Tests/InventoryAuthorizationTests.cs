using System.Net;
using System.Net.Http.Json;
using AutoWorkshop.Domain;

namespace AutoWorkshop.Tests;

public class InventoryAuthorizationTests(TestFactory factory) : IClassFixture<TestFactory>
{
    [Fact]
    public async Task InventoryApiRequiresAdminOrWarehouseKeeperRole()
    {
        using var anonymousRole = factory.CreateApiClient();
        anonymousRole.DefaultRequestHeaders.Remove("X-Acting-Role");
        Assert.Equal(HttpStatusCode.Forbidden,
            (await anonymousRole.GetAsync("/api/inventory/warehouses")).StatusCode);

        using var technician = factory.CreateApiClient();
        technician.DefaultRequestHeaders.Remove("X-Acting-Role");
        technician.DefaultRequestHeaders.Add("X-Acting-Role", nameof(UserRole.Technician));
        Assert.Equal(HttpStatusCode.Forbidden,
            (await technician.GetAsync("/api/inventory/warehouses")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await technician.PostAsJsonAsync("/api/parts", new PartInput
            { Code = "NO-PART-ACCESS", Name = "نباید ثبت شود" })).StatusCode);

        using var warehouseKeeper = factory.CreateApiClient();
        warehouseKeeper.DefaultRequestHeaders.Remove("X-Acting-Role");
        warehouseKeeper.DefaultRequestHeaders.Add("X-Acting-Role", nameof(UserRole.WarehouseKeeper));
        Assert.Equal(HttpStatusCode.OK,
            (await warehouseKeeper.GetAsync("/api/inventory/warehouses")).StatusCode);

        using var admin = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK,
            (await admin.GetAsync("/api/inventory/warehouses")).StatusCode);
    }
}
