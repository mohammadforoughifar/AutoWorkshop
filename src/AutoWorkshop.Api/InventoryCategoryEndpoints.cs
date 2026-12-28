using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class InventoryCategoryEndpoints
{
    public static IEndpointRouteBuilder MapInventoryCategoryTreeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/inventory/categories/tree", async (bool? activeOnly, WorkshopDbContext db) =>
        {
            var all = await db.PartCategories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync();
            var included = activeOnly == true ? all.Where(c => c.IsActive).ToList() : all;
            var byId = included.ToDictionary(c => c.Id, c => new InventoryCategoryDto
            {
                Id = c.Id, Code = c.Code, Name = c.Name, ParentId = c.ParentId,
                ParentName = c.ParentId is int parentId ? all.FirstOrDefault(x => x.Id == parentId)?.Name : null,
                MinStockLevel = c.MinStockLevel, MaxStockLevel = c.MaxStockLevel,
                SortOrder = c.SortOrder, IsActive = c.IsActive
            });

            foreach (var category in included)
            {
                if (category.ParentId is int parentId && byId.TryGetValue(parentId, out var parent))
                    parent.Children.Add(byId[category.Id]);
            }
            foreach (var dto in byId.Values) dto.Children = dto.Children.OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToList();

            var roots = byId.Values.Where(c => !c.ParentId.HasValue || !byId.ContainsKey(c.ParentId.Value))
                .OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToList();
            foreach (var root in roots) FillPaths(root, 0, "", new HashSet<int>());
            return Results.Ok(roots);
        }).WithTags("Inventory · categories");

        app.MapPost("/api/inventory/categories/{id:int}/move", async (int id, InventoryCategoryMoveInput input, WorkshopDbContext db) =>
        {
            var category = await db.PartCategories.FirstOrDefaultAsync(c => c.Id == id);
            if (category is null) return Results.NotFound();
            if (input.NewParentId is > 0)
            {
                if (input.NewParentId == id) return Results.BadRequest(new { message = "گروه نمی‌تواند والد خودش باشد." });
                var parent = await db.PartCategories.FirstOrDefaultAsync(c => c.Id == input.NewParentId);
                if (parent is null || !parent.IsActive) return Results.BadRequest(new { message = "گروه والد معتبر یا فعال نیست." });
                var current = parent.Id;
                var visited = new HashSet<int>();
                // چرخه فقط وقتی است که در زنجیرهٔ والدها به گرهٔ تکراری برسیم؛ رسیدن به ریشه چرخه نیست.
                while (true)
                {
                    if (!visited.Add(current))
                        return Results.Conflict(new { message = "ساختار فعلی گروه‌ها چرخه دارد؛ ابتدا آن را اصلاح کنید." });
                    if (current == id) return Results.BadRequest(new { message = "گروه والد نمی‌تواند خود گروه یا یکی از زیرگروه‌های آن باشد." });
                    var parentId = await db.PartCategories.Where(c => c.Id == current).Select(c => c.ParentId).FirstOrDefaultAsync();
                    if (!parentId.HasValue) break;
                    current = parentId.Value;
                }
            }
            category.ParentId = input.NewParentId is > 0 ? input.NewParentId : null;
            category.SortOrder = input.SortOrder;
            await db.SaveChangesAsync();
            return Results.Ok(new { category.Id, category.ParentId, category.SortOrder });
        }).WithTags("Inventory · categories");

        app.MapDelete("/api/inventory/categories/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var category = await db.PartCategories.FirstOrDefaultAsync(c => c.Id == id);
            if (category is null) return Results.NotFound();
            if (await db.PartCategories.AnyAsync(c => c.ParentId == id))
                return Results.Conflict(new { message = "این گروه زیرگروه دارد؛ ابتدا زیرگروه‌ها را حذف یا جابه‌جا کنید." });
            if (await db.Parts.AnyAsync(p => p.CategoryId == id))
                return Results.Conflict(new { message = "برای این گروه کالا ثبت شده است؛ امکان حذف وجود ندارد." });
            if (await db.InventoryProductAttributes.AnyAsync(a => a.CategoryId == id))
                return Results.Conflict(new { message = "ویژگی‌هایی به این گروه وابسته‌اند؛ ابتدا گروه ویژگی‌ها را تغییر دهید." });
            db.PartCategories.Remove(category);
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        }).WithTags("Inventory · categories");

        return app;
    }

    private static void FillPaths(InventoryCategoryDto node, int depth, string parentPath, HashSet<int> ancestors)
    {
        if (!ancestors.Add(node.Id)) return;
        node.Depth = depth;
        node.FullPath = string.IsNullOrEmpty(parentPath) ? node.Name : parentPath + " / " + node.Name;
        foreach (var child in node.Children) FillPaths(child, depth + 1, node.FullPath, ancestors);
        ancestors.Remove(node.Id);
    }
}
