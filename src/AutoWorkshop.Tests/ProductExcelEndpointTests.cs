using System.Net.Http.Headers;
using System.Net.Http.Json;
using AutoWorkshop.Api;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AutoWorkshop.Tests;

/// <summary>
/// آزمون‌های ورود/خروجی اکسل «تعریف کالا»: نمونهٔ اکسل، پیش‌نمایش (dryRun)،
/// ایجاد/به‌روزرسانی بر اساس کد کالا، گزارش خطای سطر و خروجی کامل.
/// </summary>
public class ProductExcelEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private const string Url = "/api/totall-inventory/products/excel";

    [Fact]
    public async Task TemplateIsDownloadableAndHasTheFullHeaderRow()
    {
        var client = factory.CreateApiClient();
        var response = await client.GetAsync($"{Url}/template");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.NotEmpty(bytes);
        Assert.Equal(TotallInventoryProductExcel.ContentType, response.Content.Headers.ContentType?.MediaType);

        var headers = ReadHeaders(bytes);
        Assert.Contains("کد کالا", headers);
        Assert.Contains("نام کالا", headers);
        Assert.Contains("گروه کالا", headers);
        Assert.Contains("انبار", headers);
        Assert.Contains("قیمت خرید", headers);
        Assert.True(headers.Count > 30, $"سرصفحه فقط {headers.Count} ستون داشت.");
    }

    [Fact]
    public async Task ImportPreviewDoesNotPersistAndRealImportCreatesThenUpdatesByCode()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new Warehouse { Code = "XW-" + suffix, Name = "انبار اکسل " + suffix };
        var category = new ProductCategory { Name = "گروه اکسل " + suffix, Code = "XG" + suffix };
        db.TotallWarehouses.Add(warehouse);
        db.TotallProductCategories.Add(category);
        await db.SaveChangesAsync();

        var client = factory.CreateApiClient();
        var headers = ReadHeaders(await (await client.GetAsync($"{Url}/template")).Content.ReadAsByteArrayAsync());
        var codeA = "XA-" + suffix;
        var codeB = "XB-" + suffix;

        var sheet = BuildWorkbook(headers,
        [
            new Dictionary<string, string?>
            {
                ["کد کالا"] = codeA, ["نام کالا"] = "کالای اکسل الف " + suffix, ["واحد"] = "عدد",
                ["گروه کالا"] = category.Name, ["انبار"] = warehouse.Name,
                ["قیمت خرید"] = "۱٬۲۵۰٬۰۰۰", ["قیمت فروش"] = "1,500,000", ["فعال"] = "بله"
            },
            new Dictionary<string, string?>
            {
                ["کد کالا"] = codeB, ["نام کالا"] = "کالای اکسل ب " + suffix,
                ["گروه کالا"] = category.Name, ["کالای خدماتی"] = "بله", ["قیمت فروش"] = "۲۹۵۰۰۰"
            },
            // سطر خطادار: گروه کالای ناموجود
            new Dictionary<string, string?>
            {
                ["کد کالا"] = "XC-" + suffix, ["نام کالا"] = "کالای بی‌گروه " + suffix,
                ["گروه کالا"] = "گروه ناموجود " + suffix, ["انبار"] = warehouse.Name
            }
        ]);

        // ۱) پیش‌نمایش: گزارش می‌دهد ولی چیزی ذخیره نمی‌کند.
        var preview = await ImportAsync(client, sheet, dryRun: true);
        Assert.True(preview.DryRun);
        Assert.Equal(3, preview.Total);
        Assert.Equal(2, preview.Added);
        Assert.Equal(0, preview.Updated);
        Assert.Equal(1, preview.Skipped);
        Assert.Contains(preview.Errors, e => e.Message.Contains("گروه کالا"));
        db.ChangeTracker.Clear();
        Assert.False(await db.TotallProducts.AnyAsync(p => p.Code == codeA));

        // ۲) ورود واقعی: کالاها ساخته می‌شوند و اعداد فارسی/جداکننده‌دار درست خوانده می‌شوند.
        var first = await ImportAsync(client, sheet, dryRun: false);
        Assert.Equal(2, first.Added);
        Assert.Equal(0, first.Updated);
        Assert.Equal(1, first.Skipped);

        db.ChangeTracker.Clear();
        var productA = await db.TotallProducts.AsNoTracking().SingleAsync(p => p.Code == codeA);
        Assert.Equal("کالای اکسل الف " + suffix, productA.Name);
        Assert.Equal(warehouse.Id, productA.WarehouseId);
        Assert.Equal(category.Id, productA.CategoryId);
        Assert.Equal(1250000m, productA.PurchasePrice);
        Assert.Equal(1500000m, productA.SalePrice);
        Assert.True(productA.IsActive);
        var productB = await db.TotallProducts.AsNoTracking().SingleAsync(p => p.Code == codeB);
        Assert.True(productB.IsService);
        Assert.Null(productB.WarehouseId);
        Assert.Equal(295000m, productB.SalePrice);

        // ۳) ورود دوباره با همان کدها: به‌روزرسانی می‌شود، کالای تکراری ساخته نمی‌شود و ستون حذف‌شده دست نمی‌خورد.
        var updateSheet = BuildWorkbook(headers,
        [
            new Dictionary<string, string?>
            {
                ["کد کالا"] = codeA, ["نام کالا"] = "کالای اکسل الف - ویرایش " + suffix,
                ["قیمت فروش"] = "1600000"
            }
        ]);
        // ستون «انبار» و «گروه کالا» را از فایل حذف می‌کنیم تا بررسی شود مقدار فعلی حفظ می‌شود.
        var updateBytes = WithoutHeaders(updateSheet, "انبار", "گروه کالا", "قیمت خرید");
        var second = await ImportAsync(client, updateBytes, dryRun: false);
        Assert.Equal(0, second.Added);
        Assert.Equal(1, second.Updated);

        db.ChangeTracker.Clear();
        productA = await db.TotallProducts.AsNoTracking().SingleAsync(p => p.Code == codeA);
        Assert.Equal("کالای اکسل الف - ویرایش " + suffix, productA.Name);
        Assert.Equal(1600000m, productA.SalePrice);
        Assert.Equal(1250000m, productA.PurchasePrice);      // ستون حذف‌شده دست نخورد
        Assert.Equal(warehouse.Id, productA.WarehouseId);     // ستون حذف‌شده دست نخورد
        Assert.Equal(category.Id, productA.CategoryId);
        Assert.Equal(1, await db.TotallProducts.CountAsync(p => p.Code == codeA));
    }

    [Fact]
    public async Task ExportContainsEveryProductWithCategoryAndWarehouseNames()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var warehouse = new Warehouse { Code = "EW-" + suffix, Name = "انبار خروجی " + suffix };
        var product = new Product
        {
            Code = "EX-" + suffix, Name = "کالای خروجی " + suffix, Unit = "عدد", UnitFactor = 1m,
            PurchasePrice = 100m, SalePrice = 180m, Warehouse = warehouse, IsActive = true
        };
        db.TotallProducts.Add(product);
        await db.SaveChangesAsync();

        var client = factory.CreateApiClient();
        var response = await client.GetAsync($"{Url}/export");
        Assert.True(response.IsSuccessStatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.NotEmpty(bytes);

        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var sheet = wb.Worksheet(1);
        var headers = Enumerable.Range(1, sheet.LastColumnUsed()!.ColumnNumber())
            .Select(i => sheet.Cell(1, i).GetFormattedString()).ToList();
        var codeCol = headers.IndexOf("کد کالا") + 1;
        var nameCol = headers.IndexOf("نام کالا") + 1;
        var warehouseCol = headers.IndexOf("انبار") + 1;
        var stockCol = headers.IndexOf("موجودی فعلی") + 1;
        Assert.True(codeCol > 0 && nameCol > 0 && warehouseCol > 0 && stockCol > 0);

        var row = Enumerable.Range(2, Math.Max(0, sheet.LastRowUsed()!.RowNumber() - 1))
            .FirstOrDefault(r => sheet.Cell(r, codeCol).GetFormattedString() == product.Code);
        Assert.True(row > 0, "کالای تازه در خروجی اکسل پیدا نشد.");
        Assert.Equal(product.Name, sheet.Cell(row, nameCol).GetFormattedString());
        Assert.Equal(warehouse.Name, sheet.Cell(row, warehouseCol).GetFormattedString());
        Assert.Equal("0", sheet.Cell(row, stockCol).GetFormattedString());
    }

    [Fact]
    public async Task ImportRejectsNonExcelFileAndMissingHeader()
    {
        var client = factory.CreateApiClient();

        using var bogus = new MultipartFormDataContent();
        bogus.Add(new StringContent("not an excel file"), "file", "products.txt");
        var badExt = await client.PostAsync($"{Url}/import", bogus);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, badExt.StatusCode);

        // فایل xlsx بدون سرصفحهٔ درست
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Sheet1");
        ws.Cell(1, 1).Value = "چیز";
        ws.Cell(2, 1).Value = "نامربوط";
        using var ms = new MemoryStream();
        wb.SaveAs(ms);

        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(ms.ToArray());
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(TotallInventoryProductExcel.ContentType);
        form.Add(fileContent, "file", "wrong.xlsx");
        var badHeader = await client.PostAsync($"{Url}/import", form);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, badHeader.StatusCode);
        // پیام فارسی در JSON به شکل \uXXXX می‌آید؛ پس بعد از پارس بررسی می‌شود.
        var problem = await badHeader.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        var message = problem is not null && problem.TryGetValue("message", out var text) ? text : "";
        Assert.False(string.IsNullOrWhiteSpace(message), "پاسخ خطا پیام ندارد.");
        Assert.True(message.Contains("سرصفحه", StringComparison.Ordinal), $"پیام غیرمنتظره: {message}");
    }

    // ---------------- کمک‌کننده‌ها ----------------

    private static async Task<ProductExcelImportResultDto> ImportAsync(HttpClient client, byte[] workbook, bool dryRun)
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(workbook);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(TotallInventoryProductExcel.ContentType);
        form.Add(fileContent, "file", "products.xlsx");
        form.Add(new StringContent(dryRun ? "true" : "false"), "dryRun");
        var response = await client.PostAsync($"{Url}/import", form);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
        return System.Text.Json.JsonSerializer.Deserialize<ProductExcelImportResultDto>(body,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    private static List<string> ReadHeaders(byte[] template)
    {
        using var wb = new XLWorkbook(new MemoryStream(template));
        var sheet = wb.Worksheets.First();
        return Enumerable.Range(1, sheet.LastColumnUsed()!.ColumnNumber())
            .Select(i => sheet.Cell(1, i).GetFormattedString()).ToList();
    }

    private static byte[] BuildWorkbook(List<string> headers, List<Dictionary<string, string?>> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("کالاها");
        for (var i = 0; i < headers.Count; i++) ws.Cell(1, i + 1).Value = headers[i];
        for (var r = 0; r < rows.Count; r++)
        {
            for (var i = 0; i < headers.Count; i++)
            {
                if (rows[r].TryGetValue(headers[i], out var value) && value is not null)
                    ws.Cell(r + 2, i + 1).Value = value;
            }
        }
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>ساخت نسخه‌ای از فایل با حذف چند ستون (برای آزمون «ستون حذف‌شده = بدون تغییر»).</summary>
    private static byte[] WithoutHeaders(byte[] workbook, params string[] headersToDrop)
    {
        using var source = new XLWorkbook(new MemoryStream(workbook));
        var sourceSheet = source.Worksheets.First();
        var headers = Enumerable.Range(1, sourceSheet.LastColumnUsed()!.ColumnNumber())
            .Select(i => sourceSheet.Cell(1, i).GetFormattedString()).ToList();
        var keep = headers.Select((h, i) => (h, i)).Where(t => !headersToDrop.Contains(t.h)).ToList();

        using var target = new XLWorkbook();
        var ws = target.Worksheets.Add("کالاها");
        for (var c = 0; c < keep.Count; c++)
        {
            ws.Cell(1, c + 1).Value = keep[c].h;
            for (var r = 2; r <= sourceSheet.LastRowUsed()!.RowNumber(); r++)
            {
                var text = sourceSheet.Cell(r, keep[c].i + 1).GetFormattedString();
                if (!string.IsNullOrWhiteSpace(text)) ws.Cell(r, c + 1).Value = text;
            }
        }
        using var ms = new MemoryStream();
        target.SaveAs(ms);
        return ms.ToArray();
    }
}
