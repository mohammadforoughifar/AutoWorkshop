using AutoWorkshop.Domain;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

/// <summary>
/// ارتباط یک‌طرفه و پایدار: «تعریف کالا» در ERP توتال منبع حقیقت است و کاتالوگ قطعات
/// تعمیرگاه (Parts) بازتاب آن است. هدف این است که هر جایی از پروژه که کالا انتخاب می‌شود
/// (درخواست کالا از انبار در ایستگاه، ردیف‌های Job، فاکتور، صفحات انبار) همان کالاهای ERP را ببیند.
/// همگام‌سازی هم خودکار (هنگام ذخیره/حذف کالا) و هم دستی (اندپوینت sync-to-workshop) اجرا می‌شود.
/// </summary>
public static class ErpCatalogSync
{
    /// <summary>همگام‌سازی یک کالا؛ بعد از ذخیرهٔ کالا در ERP صدا زده می‌شود.</summary>
    public static async Task<bool> SyncProductAsync(WorkshopDbContext db, int productId)
        => await SyncProductsAsync(db, new[] { productId });

    /// <summary>
    /// همگام‌سازی مجموعه‌ای از کالاها؛ بعد از هر قطعی/ابطال سند انبار صدا زده می‌شود تا عدد
    /// موجودی نمایش‌داده‌شده در انتخابگر ایستگاه با ماندهٔ دفتر ERP هم‌خوان بماند.
    /// </summary>
    public static async Task<bool> SyncProductsAsync(WorkshopDbContext db, int[] productIds)
    {
        if (productIds.Length == 0) return false;
        var result = await SyncAsync(db, productIds);
        return result.Created + result.Updated + result.Linked > 0;
    }

    /// <summary>همگام‌سازی کامل (پرکردن اولیه یا اصلاح دستی).</summary>
    public static Task<ErpCatalogSyncResultDto> SyncAllAsync(WorkshopDbContext db) => SyncAsync(db, null);

    /// <summary>
    /// فقط کالاهای فعالی را که هنوز بازتابی در کاتالوگ قطعات ندارند همگام می‌کند
    /// (استفاده در استارت‌آپ؛ جای دکمهٔ دستی «همگام‌سازی با قطعات تعمیرگاه» که حذف شد).
    /// اگر چیزی برای همگام‌سازی نباشد null برمی‌گرداند تا استارت‌آپ هزینه‌ای نپردازد.
    /// </summary>
    public static async Task<ErpCatalogSyncResultDto?> SyncMissingAsync(WorkshopDbContext db, int maxRounds = 10)
    {
        var total = new ErpCatalogSyncResultDto();
        var worked = false;
        for (var round = 0; round < maxRounds; round++)
        {
            var missing = await db.TotallProducts.AsNoTracking()
                .Where(p => !p.IsService && p.IsActive && !db.Parts.Any(pt => pt.TotallProductId == p.Id))
                .OrderBy(p => p.Id).Select(p => p.Id).Take(500).ToListAsync();
            if (missing.Count == 0) break;
            var result = await SyncAsync(db, missing.ToArray());
            worked = true;
            total.Scanned += result.Scanned; total.Created += result.Created; total.Linked += result.Linked;
            total.Updated += result.Updated; total.Skipped += result.Skipped; total.Warnings.AddRange(result.Warnings);
            if (missing.Count < 500) break;
        }
        return worked ? total : null;
    }

    /// <summary>وقتی کالای ERP حذف می‌شود، قطعهٔ بازتاب‌یافته غیرفعال می‌شود تا در درخواست‌ها پیشنهاد نشود.</summary>
    public static async Task<bool> DeactivateMirrorAsync(WorkshopDbContext db, int productId)
    {
        var part = await db.Parts.FirstOrDefaultAsync(p => p.TotallProductId == productId);
        if (part is null || !part.IsActive) return false;
        part.IsActive = false;
        await db.SaveChangesAsync();
        return true;
    }

    private static async Task<ErpCatalogSyncResultDto> SyncAsync(WorkshopDbContext db, int[]? productIds)
    {
        var result = new ErpCatalogSyncResultDto();

        var query = db.TotallProducts.AsNoTracking().Where(p => !p.IsService);
        if (productIds is not null) query = query.Where(p => productIds.Contains(p.Id));
        var products = await query.OrderBy(p => p.Id).ToListAsync();
        if (products.Count == 0) return result;

        var parts = await db.Parts.ToListAsync();
        // تجمیع سمت کلاینت: SQLite روی Sum اعشاری خطا می‌دهد و این جدول کوچک است.
        var stockRows = await db.TotallInvStocks.AsNoTracking()
            .Select(s => new { s.ProductId, s.Quantity })
            .ToListAsync();
        var stocks = stockRows.GroupBy(s => s.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        // سازگاری با خودروها در فیلد FitsFor قطعه بازتاب داده می‌شود تا سمت درخواست/ایستگاه دیده شود.
        var fitRows = await db.TotallProductVehicleFits.AsNoTracking()
            .Select(f => new { f.ProductId, f.CarKey }).ToListAsync();
        var fitNames = fitRows.GroupBy(f => f.ProductId).ToDictionary(
            g => g.Key,
            g => string.Join("، ", g.Select(x => AutoWorkshop.Domain.CarModels.ByKey(x.CarKey))
                .Where(c => !string.IsNullOrWhiteSpace(c.Model) && c.Key != "default")
                .Select(c => c.Model).Distinct()));

        static string Key(string? value) => string.IsNullOrWhiteSpace(value) ? "" : value.Trim().ToUpperInvariant();

        foreach (var product in products)
        {
            result.Scanned++;
            var code = Key(product.Code);
            if (code.Length == 0)
            {
                result.Skipped++;
                result.Warnings.Add($"کالای «{product.Name}» کد ندارد و به کاتالوگ تعمیرگاه منتقل نشد.");
                continue;
            }

            var part = parts.FirstOrDefault(p => p.TotallProductId == product.Id);
            var linkedByKey = false;
            if (part is null)
            {
                // الحاق قطعهٔ دستیِ هم‌کد/هم‌بارکد (همان پیوند ضمنی قدیمی) تا رکورد تکراری ساخته نشود.
                var barcode = Key(product.Barcode);
                part = parts.FirstOrDefault(p => p.TotallProductId is null
                    && (Key(p.Code) == code || (barcode.Length > 0 && Key(p.Barcode) == barcode)));
                if (part is not null)
                {
                    part.TotallProductId = product.Id;
                    linkedByKey = true;
                    result.Linked++;
                }
            }

            if (part is null)
            {
                // کد قطعه در کاتالوگ یکتاست؛ اگر کد به رکورد دیگری تعلق دارد، کالای جدید ساخته نمی‌شود.
                if (parts.Any(p => Key(p.Code) == code))
                {
                    result.Skipped++;
                    result.Warnings.Add($"کد «{product.Code}» در کاتالوگ تعمیرگاه به قطعهٔ دیگری تعلق دارد؛ انتقال انجام نشد.");
                    continue;
                }

                part = new Part
                {
                    Code = product.Code.Trim(),
                    TotallProductId = product.Id,
                    Location = product.ShelfCode
                };
                db.Parts.Add(part);
                parts.Add(part);
                result.Created++;
            }
            else if (!linkedByKey)
            {
                result.Updated++;
            }

            part.Name = product.Name.Trim();
            part.Barcode = string.IsNullOrWhiteSpace(product.Barcode) ? null : product.Barcode.Trim();
            part.Unit = string.IsNullOrWhiteSpace(product.Unit) ? "عدد" : product.Unit.Trim();
            part.SecondUnit = product.SecondUnit;
            part.UnitFactor = product.UnitFactor;
            part.EnName = product.EnName;
            part.Brand = product.Brand;
            part.Model = product.Model;
            part.PartNumber = product.PartNumber;
            part.Category = product.Category;
            part.PurchasePrice = product.PurchasePrice;
            part.SalePrice = product.SalePrice;
            part.TrackBatch = product.TrackBatch;
            part.TrackSerial = product.TrackSerial;
            part.TrackExpiry = product.TrackExpiry;
            part.ShelfLifeDays = product.ShelfLifeDays;
            part.ReorderPoint = product.ReorderPoint;
            part.MaxStock = product.MaxStock;
            part.MinOrderQty = product.MinOrderQty;
            part.IsActive = product.IsActive;
            // اگر برای کالا مدل خودرو تعریف شده باشد، روی قطعه هم نوشته می‌شود؛ خالی‌بودن آن مقدار قبلی را پاک نمی‌کند.
            if (fitNames.TryGetValue(product.Id, out var fits) && !string.IsNullOrWhiteSpace(fits)) part.FitsFor = fits;
            part.Description = product.Description;
            part.Note = product.Note;
            // موجودی نمایشی کاتالوگ = ماندهٔ دفتر ERP؛ منبع حقیقت موجودی همان اسناد توتال است.
            part.StockQuantity = (int)Math.Floor(stocks.TryGetValue(product.Id, out var quantity) ? quantity : 0m);
        }

        await db.SaveChangesAsync();
        return result;
    }
}
