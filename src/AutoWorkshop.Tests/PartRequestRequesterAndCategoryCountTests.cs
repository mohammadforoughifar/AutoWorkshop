using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AutoWorkshop.Domain;
using AutoWorkshop.Domain.TotallInventory;
using Microsoft.Extensions.DependencyInjection;
using ErpWarehouse = AutoWorkshop.Domain.TotallInventory.Warehouse;

namespace AutoWorkshop.Tests;

/// <summary>
/// دو خواستهٔ اخیر: (۱) نام درخواست‌دهندهٔ قطعه روی فرم درخواست دیده شود،
/// (۲) درخت گروه کالا شمارندهٔ زیرگروه و کالا داشته باشد تا در UI نمایش داده شود.
/// </summary>
public sealed class PartRequestRequesterAndCategoryCountTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task RequesterFullNameIsSnapshottedOnPartRequest()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var username = "tech-" + suffix;
        const string fullName = "حسن مکانیک تست";

        var userResponse = await _api.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            Username = username,
            FullName = fullName,
            Role = UserRole.Technician,
            Password = "123456"
        });
        Assert.Equal(HttpStatusCode.Created, userResponse.StatusCode);

        var digits = Random.Shared.Next(10000, 99999).ToString();
        var workOrderId = await CreateWorkOrderAsync($"88 ب {digits[..3]}-{digits[3..]}", "0912" + suffix[..7]);
        var parts = await _api.GetFromJsonAsync<List<PartDto>>("/api/parts");
        var part = parts!.First();

        // درخواست با هدر «کاربر جاری» همان‌طور که UI ایستگاه می‌فرستد.
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/workorders/{workOrderId}/partrequests")
        {
            Content = JsonContent.Create(new CreatePartRequestInput { PartId = part.Id, Quantity = 1 })
        };
        request.Headers.Add("X-Acting-User", username);
        var created = await _api.SendAsync(request);
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var requestId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var rows = await _api.GetFromJsonAsync<List<PartRequestDto>>($"/api/partrequests?workOrderId={workOrderId}");
        var row = Assert.Single(rows!);
        Assert.Equal(requestId, row.Id);
        Assert.Equal(fullName, row.RequestedByName);

        // بدون هدر، مقدار خالی می‌ماند (رفتار قبلی حفظ می‌شود).
        var anonymous = await _api.PostAsJsonAsync($"/api/workorders/{workOrderId}/partrequests",
            new CreatePartRequestInput { PartId = part.Id, Quantity = 1 });
        Assert.Equal(HttpStatusCode.Created, anonymous.StatusCode);
        var anonymousId = (await anonymous.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var afterAnonymous = await _api.GetFromJsonAsync<List<PartRequestDto>>($"/api/partrequests?workOrderId={workOrderId}");
        Assert.Null(afterAnonymous!.Single(r => r.Id == anonymousId).RequestedByName);
    }

    [Fact]
    public async Task CategoryTreeExposesChildAndProductCounts()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var parentId = await CreateCategoryAsync("گروه والد " + suffix, null, 1);
        var childOneId = await CreateCategoryAsync("زیرگروه یک " + suffix, parentId, 1);
        var childTwoId = await CreateCategoryAsync("زیرگروه دو " + suffix, parentId, 2);
        await CreateCategoryAsync("نوه " + suffix, childOneId, 1);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AutoWorkshop.Infrastructure.WorkshopDbContext>();
        var warehouse = new ErpWarehouse { Code = "W-" + suffix, Name = "انبار " + suffix };
        db.TotallWarehouses.Add(warehouse);
        await db.SaveChangesAsync();

        for (var i = 0; i < 3; i++)
        {
            var input = new ProductInput
            {
                Code = $"CAT-{suffix}-{i}",
                Name = $"کالای گروه {i} {suffix}",
                Unit = "عدد",
                CategoryId = childTwoId,
                PurchasePrice = 100,
                SalePrice = 150,
                WarehouseId = warehouse.Id
            };
            var saved = await _api.PostAsJsonAsync("/api/totall-inventory/products", input);
            Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        }

        var categories = (await _api.GetFromJsonAsync<List<ProductCategoryDto>>("/api/totall-inventory/categories"))!;
        var parent = categories.Single(c => c.Id == parentId);
        var childOne = categories.Single(c => c.Id == childOneId);
        var childTwo = categories.Single(c => c.Id == childTwoId);

        Assert.Equal(2, parent.ChildCount);   // فقط فرزندان مستقیم
        Assert.Equal(0, parent.ProductCount);
        Assert.Equal(1, childOne.ChildCount); // «نوه» زیر آن است
        Assert.Equal(0, childOne.ProductCount);
        Assert.Equal(0, childTwo.ChildCount);
        Assert.Equal(3, childTwo.ProductCount);
    }

    private async Task<int> CreateCategoryAsync(string name, int? parentId, int sortOrder)
    {
        var response = await _api.PostAsJsonAsync("/api/totall-inventory/categories", new ProductCategoryInput
        {
            Name = name,
            Code = "C-" + Math.Abs(name.GetHashCode() % 100000),
            ParentId = parentId,
            IsActive = true,
            SortOrder = sortOrder
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<int>();
    }

    private async Task<int> CreateWorkOrderAsync(string plate, string mobile)
    {
        var reception = await _api.PostAsJsonAsync("/api/receptions", new CreateReceptionRequest
        {
            PlateNumber = plate, Brand = "پژو", Model = "207", OwnerFullName = "تست درخواست‌دهنده",
            OwnerMobile = mobile, MileageKm = 12, FuelLevelPercent = 50
        });
        Assert.True(reception.StatusCode == HttpStatusCode.Created, await reception.Content.ReadAsStringAsync());
        var receptionId = (await reception.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var stations = await _api.GetFromJsonAsync<List<WorkStationDto>>("/api/workstations");
        var station = stations!.First();
        var workOrder = await _api.PostAsJsonAsync($"/api/receptions/{receptionId}/workorders",
            new AssignWorkOrderRequest { WorkStationId = station.Id });
        Assert.Equal(HttpStatusCode.Created, workOrder.StatusCode);
        var workOrderId = (await workOrder.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await _api.PutAsJsonAsync($"/api/workorders/{workOrderId}/status",
            new ChangeWorkOrderStatusRequest { Status = WorkOrderStatus.Received })).StatusCode);
        return workOrderId;
    }
}
