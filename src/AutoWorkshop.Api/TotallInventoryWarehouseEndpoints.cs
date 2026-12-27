using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class TotallInventoryWarehouseEndpoints
{
    public static IEndpointRouteBuilder MapTotallInventoryWarehouseEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/totall-inventory/warehouses").WithTags("Totall Inventory · warehouses");
        group.MapGet("/", async (bool? activeOnly, WorkshopDbContext db) =>
        {
            var q = db.TotallWarehouses.AsNoTracking();
            if (activeOnly == true) q = q.Where(w => w.IsActive);
            var warehouses = await q.OrderByDescending(w => w.IsDefault).ThenBy(w => w.Name).ToListAsync();
            var ids = warehouses.Select(w => w.Id).ToArray();
            var stocks = await db.TotallInvStocks.AsNoTracking().Where(s => ids.Contains(s.WarehouseId)).ToListAsync();
            var docCounts = await db.TotallInvDocs.AsNoTracking().GroupBy(d => d.WarehouseId)
                .Select(g => new { Id = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Count);
            return Results.Ok(warehouses.Select(w =>
            {
                var rows = stocks.Where(s => s.WarehouseId == w.Id).ToList();
                return new WarehouseDto
                {
                    Id = w.Id, Code = w.Code, Name = w.Name, Kind = w.Kind, Address = w.Address, Phone = w.Phone,
                    KeeperName = w.KeeperName, IsDefault = w.IsDefault, AllowNegative = w.AllowNegative,
                    IsActive = w.IsActive, Note = w.Note, TotalQuantity = rows.Sum(s => s.Quantity),
                    TotalValue = rows.Sum(s => s.Value), ItemCount = rows.Count(s => s.Quantity != 0),
                    DocumentCount = docCounts.GetValueOrDefault(w.Id)
                };
            }).ToList());
        });
        group.MapPost("/", async (WarehouseInput input, WorkshopDbContext db) =>
        {
            var name = (input.Name ?? "").Trim();
            if (name.Length == 0) return Results.BadRequest(new { message = "نام انبار الزامی است." });
            if (await db.TotallWarehouses.AnyAsync(w => w.Name == name && w.Id != input.Id))
                return Results.Conflict(new { message = $"انباری با نام «{name}» قبلاً ثبت شده است." });
            var code = Clean(input.Code, 30);
            if (code is not null && await db.TotallWarehouses.AnyAsync(w => w.Code == code && w.Id != input.Id))
                return Results.Conflict(new { message = $"کد انبار «{code}» تکراری است." });
            if (input.Id > 0 && !await db.TotallWarehouses.AnyAsync(w => w.Id == input.Id)) return Results.NotFound();
            await using var tx = await db.Database.BeginTransactionAsync();
            var entity = input.Id == 0 ? new Warehouse() : await db.TotallWarehouses.FirstAsync(w => w.Id == input.Id);
            if (input.Id == 0) db.TotallWarehouses.Add(entity);
            entity.Name = name; entity.Code = code; entity.Kind = input.Kind;
            entity.Address = Clean(input.Address, 250); entity.Phone = Clean(input.Phone, 50);
            entity.KeeperName = Clean(input.KeeperName, 120); entity.AllowNegative = input.AllowNegative;
            entity.IsActive = input.IsActive; entity.Note = Clean(input.Note, 2000); entity.IsDefault = input.IsDefault;
            await db.SaveChangesAsync();
            if (entity.IsDefault)
            {
                var others = await db.TotallWarehouses.Where(w => w.Id != entity.Id && w.IsDefault).ToListAsync();
                foreach (var other in others) other.IsDefault = false;
                await db.SaveChangesAsync();
            }
            await tx.CommitAsync();
            return Results.Ok(entity.Id);
        });
        group.MapDelete("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var warehouse = await db.TotallWarehouses.FirstOrDefaultAsync(w => w.Id == id);
            if (warehouse is null) return Results.NotFound();
            if (await db.TotallInvDocs.AnyAsync(d => d.WarehouseId == id || d.CounterWarehouseId == id))
                return Results.Conflict(new { message = "برای این انبار سند ثبت شده است؛ امکان حذف وجود ندارد." });
            if (await db.TotallInvStocks.AnyAsync(s => s.WarehouseId == id && (s.Quantity != 0 || s.Value != 0)))
                return Results.Conflict(new { message = "این انبار موجودی دارد؛ امکان حذف وجود ندارد." });
            if (await db.TotallProducts.AnyAsync(p => p.WarehouseId == id))
                return Results.Conflict(new { message = "این انبار به کالا اختصاص یافته است؛ ابتدا انبار کالای وابسته را تغییر دهید." });
            db.TotallWarehouses.Remove(warehouse);
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });
        return app;
    }

    private static string? Clean(string? value, int maxLength)
    {
        var clean = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return clean is not null && clean.Length > maxLength ? clean[..maxLength] : clean;
    }
}
