using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class TotallInventoryReportingEndpoints
{
    public static IEndpointRouteBuilder MapTotallInventoryReportingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/totall-inventory/stocks", async (int? warehouseId, int? categoryId, string? search, bool? belowOnly,
            int? page, int? pageSize, WorkshopDbContext db) =>
        {
            var q = from stock in db.TotallInvStocks.AsNoTracking()
                    join product in db.TotallProducts.AsNoTracking() on stock.ProductId equals product.Id
                    join warehouse in db.TotallWarehouses.AsNoTracking() on stock.WarehouseId equals warehouse.Id
                    select new TotallInvStockRow
                    {
                        ProductId = product.Id, ProductCode = product.Code, ProductName = product.Name, Unit = product.Unit,
                        CategoryName = product.Category, WarehouseId = warehouse.Id, WarehouseName = warehouse.Name,
                        Quantity = stock.Quantity, AvgCost = stock.AvgCost, Value = stock.Value, ReorderPoint = product.ReorderPoint
                    };
            if (warehouseId is > 0) q = q.Where(x => x.WarehouseId == warehouseId);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var text = search.Trim();
                q = q.Where(x => x.ProductName.Contains(text) || x.ProductCode.Contains(text));
            }
            if (categoryId is > 0)
            {
                var all = await db.TotallProductCategories.AsNoTracking().Select(c => new { c.Id, c.ParentId }).ToListAsync();
                var ids = Descendants(all.Select(x => (x.Id, x.ParentId)).ToList(), categoryId.Value);
                q = q.Where(x => db.TotallProducts.Any(p => p.Id == x.ProductId && p.CategoryId != null && ids.Contains(p.CategoryId.Value)));
            }
            if (belowOnly == true) q = q.Where(x => x.ReorderPoint > 0 && x.Quantity <= x.ReorderPoint);
            var pageNo = Math.Max(1, page ?? 1); var size = Math.Clamp(pageSize is > 0 ? pageSize.Value : 20, 1, 200);
            var count = await q.CountAsync();
            var items = await q.OrderBy(x => x.ProductName).ThenBy(x => x.ProductId).ThenBy(x => x.WarehouseId)
                .Skip((pageNo - 1) * size).Take(size).ToListAsync();
            return Results.Ok(new TotallInvStockPage { Items = items, TotalCount = count, Page = pageNo, PageSize = size });
        }).WithTags("Totall Inventory · reports");

        app.MapGet("/api/totall-inventory/kardex", async (int productId, int? warehouseId, DateTime? from, DateTime? to, WorkshopDbContext db) =>
        {
            if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
                return Results.BadRequest(new { message = "تاریخ شروع نباید بعد از تاریخ پایان باشد." });
            var product = await db.TotallProducts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
            if (product is null) return Results.NotFound(new { message = "کالا یافت نشد." });
            var ledgerQuery = db.TotallInvLedger.AsNoTracking().Where(e => e.ProductId == productId);
            if (warehouseId is > 0) ledgerQuery = ledgerQuery.Where(e => e.WarehouseId == warehouseId.Value);
            var ledger = await ledgerQuery.OrderBy(e => e.Date).ThenBy(e => e.Seq).ThenBy(e => e.Id).ToListAsync();
            var typeIds = ledger.Select(e => e.DocTypeId).Distinct().ToArray();
            var types = typeIds.Length == 0 ? new Dictionary<int, InvDocType>()
                : await SafeAsync(() => db.TotallInvDocTypes.AsNoTracking().Where(t => typeIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id),
                    _ => new Dictionary<int, InvDocType>());
            var whIds = ledger.Select(e => e.WarehouseId).Distinct().ToArray();
            var whNames = whIds.Length == 0 ? new Dictionary<int, string>()
                : await SafeAsync(() => db.TotallWarehouses.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name),
                    _ => new Dictionary<int, string>());
            var docIds = ledger.Select(e => e.DocId).Distinct().ToArray();
            var docParties = docIds.Length == 0 ? new Dictionary<int, int?>()
                : await SafeAsync(() => db.TotallInvDocs.AsNoTracking().Where(d => docIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.PartyId),
                    _ => new Dictionary<int, int?>());
            var partyIds = docParties.Values.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
            var partyNames = partyIds.Length == 0 ? new Dictionary<int, string>()
                : await SafeAsync(() => db.TotallParties.AsNoTracking().Where(p => partyIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name),
                    _ => new Dictionary<int, string>());
            var categoryValue = product.CategoryId is int cid
                ? await db.TotallProductCategories.AsNoTracking().Where(c => c.Id == cid).Select(c => c.Valuation).FirstOrDefaultAsync()
                : null;
            var settingName = await SafeAsync(() => db.TotallWarehousingSettings.AsNoTracking().Select(s => s.CostingMethod).FirstOrDefaultAsync(),
                _ => (string?)null);
            var method = product.Valuation ?? categoryValue ?? ParseMethod(settingName);
            var methodTitle = method switch { ValuationMethod.Fifo => "FIFO", ValuationMethod.Lifo => "LIFO", _ => "میانگین موزون" };
            var result = new TotallInvKardexResult
            {
                ProductId = product.Id, ProductCode = product.Code, ProductName = product.Name, Unit = product.Unit,
                WarehouseName = warehouseId is > 0 ? await db.TotallWarehouses.Where(w => w.Id == warehouseId).Select(w => w.Name).FirstOrDefaultAsync() : null,
                Method = method, MethodTitle = methodTitle
            };
            decimal balanceQty = 0, balanceValue = 0;
            var start = from?.Date;
            var endExclusive = to?.Date.AddDays(1);
            foreach (var e in ledger)
            {
                if (endExclusive.HasValue && e.Date >= endExclusive.Value) continue;
                if (start.HasValue && e.Date < start.Value)
                {
                    balanceQty += e.QtyIn - e.QtyOut;
                    balanceValue += e.ValueIn - e.ValueOut;
                    continue;
                }
                balanceQty += e.QtyIn - e.QtyOut;
                balanceValue += e.ValueIn - e.ValueOut;
                types.TryGetValue(e.DocTypeId, out var type);
                whNames.TryGetValue(e.WarehouseId, out var whName);
                string? partyName = null;
                if (docParties.TryGetValue(e.DocId, out var partyId) && partyId is int pId) partyNames.TryGetValue(pId, out partyName);
                result.Rows.Add(new TotallInvKardexRow
                {
                    Date = e.Date, DocId = e.DocId, WarehouseId = e.WarehouseId, WarehouseName = whName, PartyName = partyName,
                    Number = e.Number, DocTypeName = type?.Name ?? "—", Nature = e.Nature, Description = e.Description,
                    InQty = e.QtyIn, InPrice = e.QtyIn != 0 ? e.ValueIn / e.QtyIn : 0, InValue = e.ValueIn,
                    OutQty = e.QtyOut, OutPrice = e.QtyOut != 0 ? e.ValueOut / e.QtyOut : 0, OutValue = e.ValueOut,
                    BalanceQty = balanceQty, BalanceValue = balanceValue
                });
            }
            var openingRows = ledger.Where(e => start.HasValue && e.Date < start.Value && (!endExclusive.HasValue || e.Date < endExclusive.Value)).ToList();
            result.OpeningQty = openingRows.Sum(e => e.QtyIn - e.QtyOut);
            result.OpeningValue = openingRows.Sum(e => e.ValueIn - e.ValueOut);
            result.TotalInQty = result.Rows.Sum(r => r.InQty); result.TotalInValue = result.Rows.Sum(r => r.InValue);
            result.TotalOutQty = result.Rows.Sum(r => r.OutQty); result.TotalOutValue = result.Rows.Sum(r => r.OutValue);
            result.ClosingQty = balanceQty; result.ClosingValue = balanceValue;
            return Results.Ok(result);
        }).WithTags("Totall Inventory · reports");

        // بررسی ساختار جدول‌های ماژول انبار توتال؛ «جدول/ستون غایب» رایج‌ترین علت خطای ۵۰۰ است.
        app.MapGet("/api/totall-inventory/diagnostics", async (WorkshopDbContext db) =>
        {
            var isSqlServer = db.Database.IsSqlServer();
            var expected = db.Model.GetEntityTypes()
                .Where(e => e.GetTableName()?.StartsWith("Totall", StringComparison.Ordinal) == true)
                .Select(e => new
                {
                    Table = e.GetTableName()!,
                    Columns = e.GetProperties().Select(p => p.GetColumnName()).OfType<string>().Distinct().ToList()
                })
                .GroupBy(x => x.Table, StringComparer.OrdinalIgnoreCase)
                .Select(g => (Table: g.Key, Columns: g.SelectMany(x => x.Columns).Distinct().ToList()))
                .OrderBy(x => x.Table)
                .ToList();

            var existing = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            var conn = db.Database.GetDbConnection();
            var opened = false;
            try
            {
                if (conn.State != System.Data.ConnectionState.Open) { await conn.OpenAsync(); opened = true; }
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = isSqlServer
                    ? "SELECT TABLE_NAME, COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME LIKE 'Totall%'"
                    : "SELECT m.name, p.name FROM sqlite_master AS m JOIN pragma_table_info(m.name) AS p WHERE m.type = 'table' AND m.name LIKE 'Totall%'";
                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var table = reader.GetString(0);
                    var column = reader.GetString(1);
                    if (!existing.TryGetValue(table, out var set)) existing[table] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    set.Add(column);
                }
            }
            catch (Exception ex)
            {
                return Results.Json(new { message = "خواندن ساختار دیتابیس ناموفق بود: " + ex.GetBaseException().Message },
                    statusCode: StatusCodes.Status500InternalServerError);
            }
            finally { if (opened) await conn.CloseAsync(); }

            var tables = expected.Select(e =>
            {
                existing.TryGetValue(e.Table, out var columns);
                return new
                {
                    table = e.Table,
                    exists = columns is not null,
                    missingColumns = columns is null ? new List<string>() : e.Columns.Where(c => !columns.Contains(c)).OrderBy(c => c).ToList()
                };
            }).ToList();
            return Results.Ok(new
            {
                provider = db.Database.ProviderName,
                isHealthy = tables.All(x => x.exists && x.missingColumns.Count == 0),
                missingTables = tables.Where(x => !x.exists).Select(x => x.table).ToList(),
                tables
            });
        }).WithTags("Totall Inventory · reports");

        return app;
    }

    /// <summary>اجرای امن یک پرس‌وجوی کمکی؛ خطا فقط باعث خالی‌ماندن اطلاعات کمکی می‌شود، نه شکست کل گزارش.</summary>
    private static async Task<T> SafeAsync<T>(Func<Task<T>> query, Func<Exception?, T> fallback)
    {
        try { return await query(); }
        catch (Exception ex) { Console.WriteLine("[Totall kardex] auxiliary lookup failed: " + ex.GetBaseException().Message); return fallback(ex); }
    }

    private static HashSet<int> Descendants(List<(int Id, int? ParentId)> categories, int rootId)
    {
        var result = new HashSet<int> { rootId };
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var category in categories)
                if (category.ParentId is int parent && result.Contains(parent) && result.Add(category.Id)) changed = true;
        }
        return result;
    }

    private static ValuationMethod ParseMethod(string? method) => method?.ToUpperInvariant() switch
    {
        "FIFO" => ValuationMethod.Fifo,
        "LIFO" => ValuationMethod.Lifo,
        _ => ValuationMethod.Average
    };
}
