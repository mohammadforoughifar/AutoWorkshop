using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class InventoryCutoverGuard
{
    public static bool ShouldBlockStockPosting(bool anyCutoverFlagRequested, bool startupValidated)
        => anyCutoverFlagRequested && !startupValidated;

    public static bool ShouldBlockAutomaticMigration(bool anyCutoverFlagRequested, int pendingMigrationCount)
        => anyCutoverFlagRequested && pendingMigrationCount > 0;

    public static async Task<List<string>> GetBlockingReasonsAsync(WorkshopDbContext db)
    {
        var reasons = new List<string>();
        if (!(db.Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) ?? false))
        {
            reasons.Add("قطعی‌سازی عملیاتی فقط روی SQL Server مجاز است.");
            return reasons;
        }

        if (!await db.Database.CanConnectAsync())
        {
            reasons.Add("اتصال به SQL Server برقرار نشد.");
            return reasons;
        }

        var pendingMigrations = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pendingMigrations.Count > 0)
        {
            reasons.Add($"{pendingMigrations.Count} migration معوق است؛ اجرای خودکار قطعی‌سازی مسدود شد.");
            return reasons;
        }

        var parts = await db.Parts.AsNoTracking().Select(p => new { p.Id, p.StockQuantity }).ToListAsync();
        var stocks = await db.InventoryStocks.AsNoTracking().Select(s => new
        { s.PartId, s.WarehouseId, s.Quantity, s.InventoryValue, s.IsOpeningValueReviewed }).ToListAsync();
        var ledgerEntries = await db.InventoryLedgerEntries.AsNoTracking().Select(e => new
        { e.PartId, e.WarehouseId, e.DocumentId, e.QuantityChange, e.ValueChange }).ToListAsync();
        var ledger = ledgerEntries.GroupBy(e => new { e.PartId, e.WarehouseId }).ToDictionary(g =>
            (g.Key.PartId, g.Key.WarehouseId), g => (Quantity: g.Sum(e => e.QuantityChange), Value: g.Sum(e => e.ValueChange)));
        var stockKeys = stocks.Select(s => (s.PartId, s.WarehouseId)).ToHashSet();
        var stockByPart = stocks.GroupBy(s => s.PartId).ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity));

        if (parts.Any(p => stockByPart.GetValueOrDefault(p.Id) != p.StockQuantity))
            reasons.Add("موجودی تجمیعی legacy با جمع مانده‌های انبار برابر نیست.");
        if (stocks.Any(s => !ledger.TryGetValue((s.PartId, s.WarehouseId), out var movement)
                || movement.Quantity != s.Quantity || decimal.Round(movement.Value, 4) != decimal.Round(s.InventoryValue, 4))
            || ledger.Keys.Any(key => !stockKeys.Contains(key)))
            reasons.Add("ماندهٔ انبار با دفتر گردش از نظر مقدار یا ارزش تطبیق ندارد.");
        if (stocks.Any(s => s.Quantity > 0 && !s.IsOpeningValueReviewed))
            reasons.Add("حداقل یک ماندهٔ مثبت، ارزش افتتاحیهٔ بازبینی‌نشده دارد.");
        if (parts.Any(p => p.StockQuantity < 0))
            reasons.Add("حداقل یک موجودی legacy منفی است.");

        var documents = await db.InventoryDocuments.AsNoTracking().Select(d => new { d.Id, d.Status }).ToListAsync();
        var ledgerDocumentIds = ledgerEntries.Select(e => e.DocumentId).ToHashSet();
        if (documents.Any(d => d.Status == InventoryDocumentStatus.Posted
                ? !ledgerDocumentIds.Contains(d.Id) : ledgerDocumentIds.Contains(d.Id)))
            reasons.Add("وضعیت یک یا چند سند با وجود/عدم وجود گردش دفتر سازگار نیست.");
        if (documents.Any(d => d.Status == InventoryDocumentStatus.Draft))
            reasons.Add("پیش‌نویس سند انبار باز باقی مانده است.");

        return reasons;
    }
}
