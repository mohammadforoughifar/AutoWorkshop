using System.Globalization;
using System.Text;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

/// <summary>
/// ورود/خروجی اکسل صفحهٔ «تعریف کالا»:
/// ۱) نمونهٔ اکسل (سرصفحه + چند سطر نمونه + شیت راهنما)
/// ۲) خروجی اکسل از کل کالاها (به‌همراه گروه، انبار و مانده)
/// ۳) ورود دسته‌ای از اکسل با تطبیق سرصفحهٔ ستون‌ها و کلید «کد کالا»
/// </summary>
public static class TotallInventoryProductExcel
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private sealed record Col(string Key, string Header, double Width, string Hint);

    // کلیدها همان نام فیلدهای ProductInput هستند تا نگاشت ورود ساده بماند.
    private static readonly Col[] InputCols =
    [
        new("code",           "کد کالا",              16, "اختیاری؛ اگر خالی باشد و «تولید خودکار کد» فعال باشد، خودکار ساخته می‌شود. کلید تطبیق در ورود."),
        new("name",           "نام کالا",             28, "الزامی."),
        new("enName",         "نام لاتین",            20, "اختیاری."),
        new("unit",           "واحد",                 10, "پیش‌فرض: عدد"),
        new("secondUnit",     "واحد فرعی",            12, "اختیاری."),
        new("unitFactor",     "ضریب واحد فرعی",       12, "بزرگ‌تر از صفر؛ پیش‌فرض ۱"),
        new("categoryName",   "گروه کالا",            24, "نام یا مسیر کامل گروه (مثل «مایعات / روغن»). باید از قبل ساخته شده باشد."),
        new("barcode",        "بارکد",                16, "اختیاری."),
        new("brand",          "برند",                 14, "اختیاری."),
        new("model",          "مدل",                  14, "اختیاری."),
        new("partNumber",     "شمارهٔ فنی",           16, "اختیاری."),
        new("warehouseName",  "انبار",                18, "برای کالای انباری الزامی؛ نام انبار موجود."),
        new("isService",      "کالای خدماتی",         12, "بله/خیر؛ پیش‌فرض خیر"),
        new("isActive",       "فعال",                 10, "بله/خیر؛ پیش‌فرض بله"),
        new("purchasePrice",  "قیمت خرید",            14, "ریال"),
        new("salePrice",      "قیمت فروش",            14, "ریال"),
        new("salePrice2",     "قیمت فروش ۲",          14, "ریال"),
        new("valuation",      "روش قیمت‌گذاری",       14, "میانگین / FIFO / LIFO؛ خالی = پیش‌فرض سیستم"),
        new("vatRate",        "نرخ مالیات",           12, "درصد"),
        new("isVatIncluded",  "قیمت شامل مالیات",     14, "بله/خیر"),
        new("taxCode",        "کد مالیاتی",           14, "اختیاری."),
        new("taxUnitCode",    "کد واحد مالیاتی",      14, "اختیاری."),
        new("customsCode",    "کد گمرکی",             14, "اختیاری."),
        new("countryOfOrigin","کشور سازنده",          16, "اختیاری."),
        new("dutyRate",       "حقوق ورودی",           12, "درصد"),
        new("otherTaxRate",   "عوارض دیگر",           12, "درصد"),
        new("reorderPoint",   "حد سفارش",             12, "نقطهٔ سفارش"),
        new("maxStock",       "حداکثر موجودی",        14, "اختیاری."),
        new("minOrderQty",    "حداقل مقدار سفارش",    16, "اختیاری."),
        new("shelfCode",      "کد قفسه",              12, "اختیاری."),
        new("trackBatch",     "ردیابی بچ",            12, "بله/خیر"),
        new("trackSerial",    "ردیابی سریال",         12, "بله/خیر"),
        new("trackExpiry",    "ردیابی انقضا",         12, "بله/خیر"),
        new("shelfLifeDays",  "عمر مفید (روز)",       14, "عدد"),
        new("weight",         "وزن",                  10, "اختیاری."),
        new("length",         "طول",                  10, "اختیاری."),
        new("width",          "عرض",                  10, "اختیاری."),
        new("height",         "ارتفاع",               10, "اختیاری."),
        new("description",    "توضیحات",              30, "اختیاری."),
        new("note",           "یادداشت",              30, "اختیاری.")
    ];

    private static readonly Col[] ExportOnlyCols =
    [
        new("fullCategory", "گروه (مسیر کامل)", 30, "فقط در خروجی؛ در ورود نادیده گرفته می‌شود."),
        new("totalStock",   "موجودی فعلی",      14, "فقط خواندنی."),
        new("avgCost",      "بهای تمام‌شده",    16, "فقط خواندنی."),
        new("stockValue",   "ارزش موجودی",      16, "فقط خواندنی."),
        new("createdAt",    "تاریخ ثبت",        18, "فقط خواندنی.")
    ];

    private static readonly Dictionary<string, string> HeaderToKey =
        InputCols.Concat(ExportOnlyCols).GroupBy(c => NormalizeKey(c.Header))
            .ToDictionary(g => g.Key, g => g.First().Key);

    // ============================ Endpoints ============================

    public static IEndpointRouteBuilder MapTotallInventoryProductExcelEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/totall-inventory/products/excel").WithTags("Totall Inventory · products · Excel");

        group.MapGet("/template", () =>
        {
            var bytes = BuildTemplate();
            return Results.File(bytes, ContentType, $"نمونه-ورود-کالا-{DateTime.Now:yyyyMMdd}.xlsx");
        })
        .WithSummary("دانلود نمونهٔ اکسل ورود کالا");

        group.MapGet("/export", async (WorkshopDbContext db, CancellationToken ct) =>
        {
            var bytes = await BuildExportAsync(db, ct);
            return Results.File(bytes, ContentType, $"کالاها-{DateTime.Now:yyyyMMdd-HHmm}.xlsx");
        })
        .WithSummary("خروجی اکسل از کل کالاها");

        // ورود دسته‌ای: فایل در فیلد file و پرچم dryRun (پیش‌نمایش بدون ذخیره) اختیاری است.
        group.MapPost("/import", async (HttpRequest request, WorkshopDbContext db, CancellationToken ct) =>
        {
            if (!request.HasFormContentType) return Results.BadRequest(new { message = "فایل اکسل ارسال نشده است." });
            var form = await request.ReadFormAsync(ct);
            var file = form.Files.FirstOrDefault();
            if (file is null || file.Length == 0) return Results.BadRequest(new { message = "فایل اکسل خالی است." });
            if (file.Length > 20 * 1024 * 1024) return Results.BadRequest(new { message = "حجم فایل اکسل باید کمتر از ۲۰ مگابایت باشد." });
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext is not (".xlsx" or ".xlsm"))
                return Results.BadRequest(new { message = "فقط فایل اکسل با پسوند xlsx یا xlsm پذیرفته می‌شود." });
            var dryRun = form.TryGetValue("dryRun", out var dry) && (dry.ToString() is "true" or "True" or "1" or "on");

            try
            {
                await using var stream = new MemoryStream();
                await file.CopyToAsync(stream, ct);
                stream.Position = 0;
                var result = await ImportAsync(db, stream, file.FileName, dryRun, ct);
                return Results.Ok(result);
            }
            catch (ExcelFormatException ex)
            {
                return Results.BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { message = "خواندن فایل اکسل ممکن نشد: " + ex.Message });
            }
        })
        .WithSummary("ورود دسته‌ای کالا از فایل اکسل")
        .WithDescription("ستون‌ها از سطر سرصفحه تشخیص داده می‌شوند. کلید تطبیق «کد کالا» است: کد موجود = به‌روزرسانی، کد تازه = ایجاد. با dryRun=true فقط گزارش می‌شود و چیزی ذخیره نمی‌شود.");

        return app;
    }

    // ============================ نمونهٔ اکسل ============================

    public static byte[] BuildTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("کالاها");
        ws.RightToLeft = true;

        for (var i = 0; i < InputCols.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = InputCols[i].Header;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8F1FB");
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Column(i + 1).Width = InputCols[i].Width;
        }

        // سه سطر نمونه تا کاربر شکل داده را ببیند (قبل از ورود واقعی حذفشان می‌کند).
        var samples = new List<Dictionary<string, string?>>
        {
            new()
            {
                ["code"] = "01010001", ["name"] = "روغن موتور ۲۰W۵۰ - ۴ لیتری", ["enName"] = "Engine Oil 20W50 4L",
                ["unit"] = "عدد", ["unitFactor"] = "1", ["categoryName"] = "روغن و مایعات", ["brand"] = "بهران",
                ["warehouseName"] = "انبار مرکزی", ["isService"] = "خیر", ["isActive"] = "بله",
                ["purchasePrice"] = "1250000", ["salePrice"] = "1580000", ["vatRate"] = "10",
                ["reorderPoint"] = "5", ["maxStock"] = "60", ["minOrderQty"] = "6", ["shelfCode"] = "A-12",
                ["description"] = "روغن موتور معدنی برای خودروهای بنزینی"
            },
            new()
            {
                ["code"] = "02030004", ["name"] = "فیلتر روغن پژو ۲۰۶", ["enName"] = "Oil Filter 206",
                ["unit"] = "عدد", ["unitFactor"] = "1", ["categoryName"] = "فیلترها", ["brand"] = "سرکان",
                ["model"] = "206 / 405", ["partNumber"] = "1109.CE", ["warehouseName"] = "انبار مرکزی",
                ["isService"] = "خیر", ["isActive"] = "بله", ["purchasePrice"] = "210000", ["salePrice"] = "295000",
                ["vatRate"] = "10", ["reorderPoint"] = "10", ["shelfCode"] = "B-04"
            },
            new()
            {
                ["code"] = "90010001", ["name"] = "سرویس تعویض روغن (اجرت)", ["unit"] = "سرویس",
                ["unitFactor"] = "1", ["categoryName"] = "خدمات", ["isService"] = "بله", ["isActive"] = "بله",
                ["purchasePrice"] = "0", ["salePrice"] = "350000", ["vatRate"] = "10"
            }
        };
        for (var r = 0; r < samples.Count; r++)
        {
            foreach (var (key, value) in samples[r])
            {
                if (value is null) continue;
                var index = Array.FindIndex(InputCols, c => c.Key == key);
                if (index < 0) continue;
                ws.Cell(r + 2, index + 1).Value = value;
                ws.Cell(r + 2, index + 1).Style.NumberFormat.Format = "@";
            }
        }

        var lastRow = samples.Count + 1;
        ws.Range(1, 1, lastRow, InputCols.Length).SetAutoFilter();
        ws.SheetView.FreezeRows(1);
        ws.Row(1).Height = 24;

        var help = wb.Worksheets.Add("راهنما");
        help.RightToLeft = true;
        help.Column(1).Width = 26;
        help.Column(2).Width = 92;
        help.Cell(1, 1).Value = "ستون";
        help.Cell(1, 2).Value = "توضیح";
        help.Row(1).Style.Font.Bold = true;
        help.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#E8F1FB");

        var notes = new List<(string, string)>
        {
            ("قاعدهٔ کلی", "سطر ۱ عنوان ستون‌هاست و نباید تغییر کند. هر سطر پایین‌تر یک کالاست. برای شروع، سطرهای نمونه را پاک کنید."),
            ("کلید تطبیق", "«کد کالا» کلید است: اگر کد در سیستم باشد همان کالا به‌روزرسانی می‌شود، اگر نباشد کالای جدید ساخته می‌شود."),
            ("ستون‌های خالی", "در حالت ویرایش، ستون خالی یعنی «دست نزن». اگر می‌خواهید ستونی اصلاً تغییر نکند، کل آن ستون را از فایل حذف کنید."),
            ("گروه کالا", "باید از قبل در صفحهٔ «گروه کالا» وجود داشته باشد. نام ساده یا مسیر کامل («مایعات / روغن») هر دو پذیرفته می‌شود."),
            ("انبار", "برای کالای انباری (کالای خدماتی = خیر) نام انبار الزامی است؛ برای کالای خدماتی لازم نیست."),
            ("بله / خیر", "می‌توانید بله/خیر، فعال/غیرفعال، true/false یا ۱/۰ بنویسید."),
            ("اعداد", "اعداد فارسی و جداکنندهٔ هزارگان پذیرفته می‌شود؛ درصدها را بدون علامت ٪ بنویسید."),
            ("روش قیمت‌گذاری", "میانگین، FIFO یا LIFO؛ خالی بگذارید تا تنظیمات سیستم اعمال شود."),
            ("سطرهای ناقص", "سطرهایی که نام کالا ندارند یا گروه/انبارشان پیدا نشود، ذخیره نمی‌شوند و در گزارش خطا برمی‌گردند؛ بقیهٔ سطرها ذخیره می‌شوند.")
        };
        var row = 2;
        foreach (var (title, text) in notes)
        {
            help.Cell(row, 1).Value = title;
            help.Cell(row, 2).Value = text;
            help.Cell(row, 1).Style.Font.Bold = true;
            help.Cell(row, 2).Style.Alignment.WrapText = true;
            row++;
        }
        row++;
        help.Cell(row, 1).Value = "ستون‌های ورودی";
        help.Cell(row, 1).Style.Font.Bold = true;
        help.Cell(row, 1).Style.Font.FontSize = 12;
        row++;
        foreach (var col in InputCols)
        {
            help.Cell(row, 1).Value = col.Header;
            help.Cell(row, 2).Value = col.Hint;
            help.Cell(row, 2).Style.Alignment.WrapText = true;
            row++;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    // ============================ خروجی اکسل ============================

    public static async Task<byte[]> BuildExportAsync(WorkshopDbContext db, CancellationToken ct = default)
    {
        var products = await db.TotallProducts.AsNoTracking().OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(ct);
        var categories = await db.TotallProductCategories.AsNoTracking().ToListAsync(ct);
        var warehouses = await db.TotallWarehouses.AsNoTracking().ToListAsync(ct);
        var stocks = await db.TotallInvStocks.AsNoTracking().ToListAsync(ct);
        var paths = BuildCategoryPaths(categories);
        var warehouseNames = warehouses.ToDictionary(w => w.Id, w => w.Name);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("کالاها");
        ws.RightToLeft = true;

        var all = InputCols.Concat(ExportOnlyCols).ToArray();
        for (var i = 0; i < all.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = all[i].Header;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = i < InputCols.Length
                ? XLColor.FromHtml("#E8F1FB") : XLColor.FromHtml("#FFF4E0");
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Column(i + 1).Width = all[i].Width;
        }

        var r = 2;
        foreach (var p in products)
        {
            var rows = stocks.Where(s => s.ProductId == p.Id).ToList();
            var qty = rows.Sum(s => s.Quantity);
            var value = rows.Sum(s => s.Value);
            var text = new Dictionary<string, string?>
            {
                ["code"] = p.Code,
                ["name"] = p.Name,
                ["enName"] = p.EnName,
                ["unit"] = p.Unit,
                ["secondUnit"] = p.SecondUnit,
                ["unitFactor"] = Num(p.UnitFactor),
                ["categoryName"] = p.CategoryId is int cid && paths.TryGetValue(cid, out var path) ? path : p.Category,
                ["barcode"] = p.Barcode,
                ["brand"] = p.Brand,
                ["model"] = p.Model,
                ["partNumber"] = p.PartNumber,
                ["warehouseName"] = p.WarehouseId is int wid && warehouseNames.TryGetValue(wid, out var wn) ? wn : null,
                ["isService"] = YesNo(p.IsService),
                ["isActive"] = YesNo(p.IsActive),
                ["purchasePrice"] = Num(p.PurchasePrice),
                ["salePrice"] = Num(p.SalePrice),
                ["salePrice2"] = Num(p.SalePrice2),
                ["valuation"] = ValuationText(p.Valuation),
                ["vatRate"] = Num(p.VatRate),
                ["isVatIncluded"] = YesNo(p.IsVatIncluded),
                ["taxCode"] = p.TaxCode,
                ["taxUnitCode"] = p.TaxUnitCode,
                ["customsCode"] = p.CustomsCode,
                ["countryOfOrigin"] = p.CountryOfOrigin,
                ["dutyRate"] = Num(p.DutyRate),
                ["otherTaxRate"] = Num(p.OtherTaxRate),
                ["reorderPoint"] = Num(p.ReorderPoint),
                ["maxStock"] = Num(p.MaxStock),
                ["minOrderQty"] = Num(p.MinOrderQty),
                ["shelfCode"] = p.ShelfCode,
                ["trackBatch"] = YesNo(p.TrackBatch),
                ["trackSerial"] = YesNo(p.TrackSerial),
                ["trackExpiry"] = YesNo(p.TrackExpiry),
                ["shelfLifeDays"] = p.ShelfLifeDays?.ToString(CultureInfo.InvariantCulture),
                ["weight"] = Num(p.Weight),
                ["length"] = Num(p.Length),
                ["width"] = Num(p.Width),
                ["height"] = Num(p.Height),
                ["description"] = p.Description,
                ["note"] = p.Note,
                ["fullCategory"] = p.CategoryId is int catId2 && paths.TryGetValue(catId2, out var full) ? full : p.Category,
                ["totalStock"] = Num(qty),
                ["avgCost"] = Num(qty == 0 ? 0 : value / qty),
                ["stockValue"] = Num(value),
                ["createdAt"] = p.CreatedAt.ToLocalTime().ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture)
            };
            for (var i = 0; i < all.Length; i++)
            {
                var cell = ws.Cell(r, i + 1);
                cell.Value = text.TryGetValue(all[i].Key, out var v) && v is not null ? v : "";
                cell.Style.NumberFormat.Format = "@";
            }
            r++;
        }

        ws.Range(1, 1, Math.Max(1, r - 1), all.Length).SetAutoFilter();
        ws.SheetView.FreezeRows(1);
        ws.Row(1).Height = 24;

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    // ============================ ورود اکسل ============================

    public static async Task<ProductExcelImportResultDto> ImportAsync(WorkshopDbContext db, Stream stream,
        string fileName, bool dryRun, CancellationToken ct = default)
    {
        var result = new ProductExcelImportResultDto { DryRun = dryRun, FileName = fileName };
        using var wb = new XLWorkbook(stream);

        IXLWorksheet? sheet = null;
        var headerRow = 0;
        Dictionary<string, int> map = new();
        foreach (var candidate in wb.Worksheets)
        {
            var (row, found) = FindHeader(candidate);
            if (!found.ContainsKey("name")) continue;
            // شیتی که هم «نام کالا» و هم «کد کالا» دارد اولویت دارد؛ شیت راهنما نادیده گرفته می‌شود.
            if (found.ContainsKey("code"))
            {
                sheet = candidate; headerRow = row; map = found; break;
            }
            if (sheet is null) { sheet = candidate; headerRow = row; map = found; }
        }
        if (sheet is null || map.Count == 0)
            throw new ExcelFormatException("سرصفحهٔ ستون‌ها در فایل پیدا نشد. از دکمهٔ «نمونهٔ اکسل» فایل درست را بگیرید.");

        var categories = await db.TotallProductCategories.AsNoTracking().ToListAsync(ct);
        var paths = BuildCategoryPaths(categories);
        var catByPath = new Dictionary<string, int>();
        foreach (var (id, path) in paths)
        {
            var key = NormalizeKey(path);
            if (key.Length > 0) catByPath[key] = id;
        }
        var catByName = categories.GroupBy(c => NormalizeKey(c.Name))
            .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First().Id);
        var warehouses = await db.TotallWarehouses.AsNoTracking().ToListAsync(ct);
        var whByName = warehouses.GroupBy(w => NormalizeKey(w.Name))
            .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First());
        var settings = await db.TotallWarehousingSettings.AsNoTracking().FirstOrDefaultAsync(ct);

        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rows = sheet.RowsUsed().Where(rw => rw.RowNumber() > headerRow).ToList();

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        foreach (var row in rows)
        {
            string? Get(string key) => map.TryGetValue(key, out var idx) ? CellText(row.Cell(idx)) : null;
            bool Has(string key) => map.ContainsKey(key);
            var values = map.Values.Select(i => CellText(row.Cell(i))).ToList();
            if (values.All(string.IsNullOrWhiteSpace)) continue;
            result.Total++;

            try
            {
                var name = (Get("name") ?? "").Trim();
                if (name.Length == 0) throw new RowIssue("نام کالا خالی است.");
                var code = (Get("code") ?? "").Trim();
                if (code.Length > 0 && !seenCodes.Add(code))
                    throw new RowIssue($"کد «{code}» در همین فایل تکرار شده است.");
                if (code.Length > 50) throw new RowIssue("کد کالا بیش از ۵۰ نویسه است.");

                int? categoryId = null;
                var categoryText = (Get("categoryName") ?? "").Trim();
                if (categoryText.Length > 0)
                {
                    var key = NormalizeKey(categoryText);
                    if (catByPath.TryGetValue(key, out var byPath)) categoryId = byPath;
                    else if (catByName.TryGetValue(key, out var byName)) categoryId = byName;
                    else throw new RowIssue($"گروه کالا «{categoryText}» پیدا نشد؛ اول آن را در «گروه کالا» بسازید.");
                }

                var isServiceValue = Has("isService") ? ParseBool(Get("isService")) : null;
                int? warehouseId = null;
                var warehouseText = (Get("warehouseName") ?? "").Trim();
                if (warehouseText.Length > 0)
                {
                    if (!whByName.TryGetValue(NormalizeKey(warehouseText), out var wh))
                        throw new RowIssue($"انبار «{warehouseText}» پیدا نشد.");
                    warehouseId = wh.Id;
                }

                var isNew = code.Length == 0 || !await db.TotallProducts.AnyAsync(p => p.Code == code, ct);
                var entity = isNew
                    ? new Product { CreatedAt = DateTime.UtcNow, Unit = "عدد", UnitFactor = 1m, IsActive = true }
                    : await db.TotallProducts.FirstAsync(p => p.Code == code, ct);

                if (isNew && code.Length == 0)
                {
                    if (settings?.AutoCodeFromCategory != true)
                        throw new RowIssue("کد کالا خالی است و «تولید خودکار کد» در تنظیمات انبار فعال نیست.");
                    entity.Code = await TotallInventoryProductEndpoints.GenerateProductCodeAsync(db, categoryId, settings);
                }
                else if (code.Length > 0) entity.Code = code;

                entity.Name = name;
                if (Has("enName")) entity.EnName = Trim(Get("enName"), 200);
                if (Has("unit")) entity.Unit = string.IsNullOrWhiteSpace(Get("unit")) ? "عدد" : Get("unit")!.Trim();
                if (Has("secondUnit")) entity.SecondUnit = Trim(Get("secondUnit"), 50);
                if (Has("unitFactor"))
                {
                    var factor = ParseDecimal(Get("unitFactor"));
                    if (factor is <= 0) throw new RowIssue("ضریب واحد فرعی باید بزرگ‌تر از صفر باشد.");
                    entity.UnitFactor = factor ?? 1m;
                }
                entity.UnitFactor ??= 1m;
                if (Has("categoryName"))
                {
                    entity.CategoryId = categoryId;
                    entity.Category = categoryId is int cidTxt
                        ? categories.FirstOrDefault(c => c.Id == cidTxt)?.Name : null;
                }
                if (Has("barcode")) entity.Barcode = Trim(Get("barcode"), 100);
                if (Has("brand")) entity.Brand = Trim(Get("brand"), 100);
                if (Has("model")) entity.Model = Trim(Get("model"), 100);
                if (Has("partNumber")) entity.PartNumber = Trim(Get("partNumber"), 100);
                if (isServiceValue is bool svc) entity.IsService = svc;
                if (Has("isActive")) entity.IsActive = ParseBool(Get("isActive")) ?? entity.IsActive;
                if (Has("purchasePrice")) entity.PurchasePrice = ParseDecimal(Get("purchasePrice")) ?? 0m;
                if (Has("salePrice")) entity.SalePrice = ParseDecimal(Get("salePrice")) ?? 0m;
                if (Has("salePrice2")) entity.SalePrice2 = ParseDecimal(Get("salePrice2")) ?? 0m;
                if (Has("valuation"))
                {
                    var text = (Get("valuation") ?? "").Trim();
                    entity.Valuation = text.Length == 0 ? entity.Valuation : ParseValuation(text)
                        ?? throw new RowIssue($"روش قیمت‌گذاری «{text}» شناخته نشد (میانگین / FIFO / LIFO).");
                }
                if (Has("vatRate")) entity.VatRate = ParseDecimal(Get("vatRate")) ?? 0m;
                if (Has("isVatIncluded")) entity.IsVatIncluded = ParseBool(Get("isVatIncluded")) ?? false;
                if (Has("taxCode")) entity.TaxCode = Trim(Get("taxCode"), 20);
                if (Has("taxUnitCode")) entity.TaxUnitCode = Trim(Get("taxUnitCode"), 20);
                if (Has("customsCode")) entity.CustomsCode = Trim(Get("customsCode"), 30);
                if (Has("countryOfOrigin")) entity.CountryOfOrigin = Trim(Get("countryOfOrigin"), 80);
                if (Has("dutyRate")) entity.DutyRate = ParseDecimal(Get("dutyRate")) ?? 0m;
                if (Has("otherTaxRate")) entity.OtherTaxRate = ParseDecimal(Get("otherTaxRate")) ?? 0m;
                if (Has("reorderPoint")) entity.ReorderPoint = ParseDecimal(Get("reorderPoint")) ?? 0m;
                if (Has("maxStock")) entity.MaxStock = ParseDecimal(Get("maxStock")) ?? 0m;
                if (Has("minOrderQty")) entity.MinOrderQty = ParseDecimal(Get("minOrderQty")) ?? 0m;
                if (Has("shelfCode")) entity.ShelfCode = Trim(Get("shelfCode"), 50);
                if (Has("trackBatch")) entity.TrackBatch = ParseBool(Get("trackBatch")) ?? false;
                if (Has("trackSerial")) entity.TrackSerial = ParseBool(Get("trackSerial")) ?? false;
                if (Has("trackExpiry")) entity.TrackExpiry = ParseBool(Get("trackExpiry")) ?? false;
                if (Has("shelfLifeDays")) entity.ShelfLifeDays = ParseInt(Get("shelfLifeDays"));
                if (Has("weight")) entity.Weight = ParseDecimal(Get("weight"));
                if (Has("length")) entity.Length = ParseDecimal(Get("length"));
                if (Has("width")) entity.Width = ParseDecimal(Get("width"));
                if (Has("height")) entity.Height = ParseDecimal(Get("height"));
                if (Has("description")) entity.Description = Trim(Get("description"), 4000);
                if (Has("note")) entity.Note = Trim(Get("note"), 2000);

                if (warehouseId is int widValue) entity.WarehouseId = widValue;
                if (entity.IsService) entity.WarehouseId = null;
                else if (entity.WarehouseId is not > 0)
                    throw new RowIssue("برای کالای انباری، ستون «انبار» را پر کنید (یا کالای خدماتی = بله).");

                if (isNew) db.TotallProducts.Add(entity);
                await db.SaveChangesAsync(ct);
                await ErpCatalogSync.SyncProductAsync(db, entity.Id);

                if (isNew) result.Added++; else result.Updated++;
            }
            catch (RowIssue issue)
            {
                result.Skipped++;
                if (result.Errors.Count < 200)
                    result.Errors.Add(new ProductExcelErrorDto { Row = row.RowNumber(), Message = issue.Message });
                RevertPendingChanges(db);
            }
            catch (DbUpdateException ex)
            {
                result.Skipped++;
                if (result.Errors.Count < 200)
                    result.Errors.Add(new ProductExcelErrorDto
                    {
                        Row = row.RowNumber(),
                        Message = "ذخیره نشد: " + (ex.InnerException?.Message ?? ex.Message)
                    });
                RevertPendingChanges(db);
            }
        }

        if (dryRun) await tx.RollbackAsync(ct);
        else await tx.CommitAsync(ct);
        return result;
    }

    // ============================ کمک‌کننده‌ها ============================

    private sealed class RowIssue(string message) : Exception(message);
    public sealed class ExcelFormatException(string message) : Exception(message);

    /// <summary>سطر خطادار نباید تغییرات نیمه‌کاره‌اش با ذخیرهٔ سطر بعدی روی دیتابیس بنشیند.</summary>
    private static void RevertPendingChanges(WorkshopDbContext db)
    {
        foreach (var entry in db.ChangeTracker.Entries<Product>().ToList())
        {
            if (entry.State == EntityState.Added) entry.State = EntityState.Detached;
            else if (entry.State == EntityState.Modified)
            {
                entry.CurrentValues.SetValues(entry.OriginalValues);
                entry.State = EntityState.Unchanged;
            }
        }
    }

    private static (int HeaderRow, Dictionary<string, int> Map) FindHeader(IXLWorksheet sheet)
    {
        var firstRow = sheet.FirstRowUsed()?.RowNumber() ?? 1;
        var lastCandidate = Math.Min(firstRow + 9, sheet.LastRowUsed()?.RowNumber() ?? firstRow);
        for (var r = firstRow; r <= lastCandidate; r++)
        {
            var found = new Dictionary<string, int>();
            foreach (var cell in sheet.Row(r).CellsUsed())
            {
                var key = NormalizeKey(cell.GetFormattedString());
                if (key.Length == 0) continue;
                if (HeaderToKey.TryGetValue(key, out var mapped) && !found.ContainsKey(mapped))
                    found[mapped] = cell.Address.ColumnNumber;
            }
            if (found.ContainsKey("name") && found.Count >= 2) return (r, found);
        }
        return (0, new Dictionary<string, int>());
    }

    private static Dictionary<int, string> BuildCategoryPaths(List<ProductCategory> categories)
    {
        var map = categories.ToDictionary(c => c.Id);
        var result = new Dictionary<int, string>();
        foreach (var category in categories)
        {
            var chain = new List<string>();
            var current = category;
            var guard = 0;
            while (current is not null && guard++ < 60)
            {
                chain.Add(current.Name);
                current = current.ParentId is int pid && map.TryGetValue(pid, out var parent) ? parent : null!;
            }
            chain.Reverse();
            result[category.Id] = string.Join(" / ", chain);
        }
        return result;
    }

    private static string CellText(IXLCell cell)
    {
        if (cell.IsEmpty()) return "";
        var text = cell.DataType switch
        {
            XLDataType.Number => cell.GetDouble().ToString("0.####", CultureInfo.InvariantCulture),
            XLDataType.DateTime => cell.GetDateTime().ToString("yyyy/MM/dd", CultureInfo.InvariantCulture),
            XLDataType.Boolean => cell.GetBoolean() ? "بله" : "خیر",
            _ => cell.GetFormattedString()
        };
        return (text ?? "").Trim();
    }

    /// <summary>نرمال‌سازی عنوان ستون: حذف فاصله، نیم‌فاصله، نشانه‌ها و یکسان‌سازی ی/ک عربی.</summary>
    private static string NormalizeKey(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.Trim())
        {
            switch (ch)
            {
                case ' ' or '\u200c' or '\u200f' or '\u200e' or '\t' or '\n' or '\r': continue;
                case 'ي': sb.Append('ی'); continue;
                case 'ك': sb.Append('ک'); continue;
                case '٪' or '%' or '*' or '(' or ')' or ':' or '.' or '،' or '-': continue;
                default: sb.Append(char.ToLowerInvariant(ch)); continue;
            }
        }
        return sb.ToString();
    }

    private static string? Trim(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim();
        return text.Length <= max ? text : text[..max];
    }

    private static string Num(decimal? value)
        => value is null ? "" : ((decimal)value).ToString("0.###", CultureInfo.InvariantCulture);

    private static string YesNo(bool value) => value ? "بله" : "خیر";

    private static string ValuationText(ValuationMethod? method) => method switch
    {
        ValuationMethod.Fifo => "FIFO",
        ValuationMethod.Lifo => "LIFO",
        ValuationMethod.Average => "میانگین",
        _ => ""
    };

    private static ValuationMethod? ParseValuation(string text)
    {
        var key = NormalizeKey(text).ToUpperInvariant();
        if (key.Length == 0) return null;
        if (key is "FIFO" or "FIRSTINFIRSTOUT" or "اولینصادرهازاولینوارده") return ValuationMethod.Fifo;
        if (key is "LIFO" or "LASTINLASTOUT") return ValuationMethod.Lifo;
        if (key.Contains("میانگین") || key.Contains("AVERAGE") || key.Contains("WEIGHTED")) return ValuationMethod.Average;
        return null;
    }

    private static bool? ParseBool(string? text)
    {
        var key = NormalizeKey(text);
        if (key.Length == 0) return null;
        return key switch
        {
            "بله" or "1" or "true" or "yes" or "y" or "فعال" or "دارد" => true,
            "خیر" or "0" or "false" or "no" or "n" or "غیرفعال" or "ندارد" => false,
            _ => null
        };
    }

    private static decimal? ParseDecimal(string? text)
    {
        var digits = PersianDigitsToAscii(text);
        if (digits.Length == 0) return null;
        var cleaned = new string(digits.Where(ch => char.IsDigit(ch) || ch is '.' or '-').ToArray());
        if (cleaned.Length == 0) return null;
        return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private static int? ParseInt(string? text)
    {
        var value = ParseDecimal(text);
        return value is null ? null : (int)Math.Round(value.Value);
    }

    private static string PersianDigitsToAscii(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.Trim())
        {
            switch (ch)
            {
                case '\u06F0' or '\u0660': sb.Append('0'); break;
                case '\u06F1' or '\u0661': sb.Append('1'); break;
                case '\u06F2' or '\u0662': sb.Append('2'); break;
                case '\u06F3' or '\u0663': sb.Append('3'); break;
                case '\u06F4' or '\u0664': sb.Append('4'); break;
                case '\u06F5' or '\u0665': sb.Append('5'); break;
                case '\u06F6' or '\u0666': sb.Append('6'); break;
                case '\u06F7' or '\u0667': sb.Append('7'); break;
                case '\u06F8' or '\u0668': sb.Append('8'); break;
                case '\u06F9' or '\u0669': sb.Append('9'); break;
                case '\u066B' or '\u066C' or ',' or '\u060C' or '٬': continue;
                case '\u2212': sb.Append('-'); break;
                default: sb.Append(ch); break;
            }
        }
        return sb.ToString().Trim();
    }
}
