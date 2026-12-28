using System.Net;
using System.Net.Http.Json;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AutoWorkshop.Tests;

/// <summary>
/// رگرسیون باگ «ساختار فعلی گروه‌ها چرخه دارد» برای گروه کالا:
/// ذخیرهٔ زیرگروه نباید پیام چرخه بدهد، اما چرخهٔ واقعی و انتخاب زیرگروه به‌عنوان والد باید رد شود.
/// </summary>
public sealed class TotallInventoryCategoryTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private const string CategoriesUrl = "/api/totall-inventory/categories";
    private readonly HttpClient _api = factory.CreateApiClient();

    [Fact]
    public async Task SubCategoryAndGrandChildAreSavedWithoutCycleError()
    {
        var root = await CreateAsync("گروه ریشه تست");
        var child = await CreateAsync("زیرگروه تست", root);
        var grandChild = await CreateAsync("زیرگروه سطح سه تست", child);

        var list = await _api.GetFromJsonAsync<ProductCategoryDto[]>(CategoriesUrl);
        Assert.Equal<int?>(root, Assert.Single(list!, c => c.Id == child).ParentId);
        Assert.Equal<int?>(child, Assert.Single(list!, c => c.Id == grandChild).ParentId);
    }

    [Fact]
    public async Task ParentThatIsOwnDescendantIsRejectedAsBadRequest()
    {
        var root = await CreateAsync("والد غیرمجاز ریشه");
        var child = await CreateAsync("والد غیرمجاز فرزند", root);

        var response = await _api.PostAsJsonAsync(CategoriesUrl,
            new ProductCategoryInput { Id = root, Name = "والد غیرمجاز ریشه", ParentId = child, IsActive = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("زیرگروه", await ReadMessageAsync(response));
    }

    [Fact]
    public async Task GroupCannotBeItsOwnParent()
    {
        var root = await CreateAsync("خودوالد تست");

        var response = await _api.PostAsJsonAsync(CategoriesUrl,
            new ProductCategoryInput { Id = root, Name = "خودوالد تست", ParentId = root, IsActive = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RealCycleInStoredTreeIsStillReportedAsConflictWithReadableMessage()
    {
        var a = await CreateAsync("چرخه الف");
        var b = await CreateAsync("چرخه ب", a);
        await ForceParentAsync(a, b); // a → b و b → a : چرخهٔ واقعی در دادهٔ ذخیره‌شده

        var response = await _api.PostAsJsonAsync(CategoriesUrl,
            new ProductCategoryInput { Name = "چرخه ج", ParentId = b, IsActive = true });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("چرخه", await ReadMessageAsync(response));
    }

    private async Task<int> CreateAsync(string name, int? parentId = null)
    {
        var response = await _api.PostAsJsonAsync(CategoriesUrl,
            new ProductCategoryInput { Name = name, ParentId = parentId, IsActive = true });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<int>();
    }

    // پیام خطا را از بدنهٔ JSON می‌خوانیم تا به encoding/escape وابسته نباشیم.
    private static async Task<string> ReadMessageAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        return body is not null && body.TryGetValue("message", out var message) ? message : "";
    }

    private async Task ForceParentAsync(int categoryId, int? parentId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var entity = await db.TotallProductCategories.FirstAsync(c => c.Id == categoryId);
        entity.ParentId = parentId;
        await db.SaveChangesAsync();
    }
}
