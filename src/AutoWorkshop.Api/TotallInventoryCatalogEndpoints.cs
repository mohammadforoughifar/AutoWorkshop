using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class TotallInventoryCatalogEndpoints
{
    public static IEndpointRouteBuilder MapTotallInventoryCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var categories = app.MapGroup("/api/totall-inventory/categories").WithTags("Totall Inventory · categories");
        categories.MapGet("/", async (bool? activeOnly, WorkshopDbContext db) =>
        {
            var query = db.TotallProductCategories.AsNoTracking();
            if (activeOnly == true) query = query.Where(c => c.IsActive);
            var rows = await query.OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync();
            var parentNames = rows.ToDictionary(c => c.Id, c => c.ParentId is int p ? rows.FirstOrDefault(x => x.Id == p)?.Name : null);
            var map = rows.ToDictionary(c => c.Id);
            var childCounts = rows.Where(c => c.ParentId is > 0).GroupBy(c => c.ParentId!.Value)
                .ToDictionary(g => g.Key, g => g.Count());
            var productCounts = await db.TotallProducts.AsNoTracking().Where(p => p.CategoryId != null)
                .GroupBy(p => p.CategoryId!.Value).Select(g => new { CategoryId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CategoryId, x => x.Count);
            var result = rows.Select(c => new ProductCategoryDto
            {
                Id = c.Id, Code = c.Code, Name = c.Name, ParentId = c.ParentId,
                ParentName = parentNames[c.Id], Description = c.Description, IsActive = c.IsActive,
                SortOrder = c.SortOrder, Valuation = c.Valuation, IsVatIncluded = c.IsVatIncluded, VatRate = c.VatRate,
                Depth = GetDepth(c, map), FullPath = GetPath(c, map),
                ChildCount = childCounts.TryGetValue(c.Id, out var children) ? children : 0,
                ProductCount = productCounts.TryGetValue(c.Id, out var products) ? products : 0
            }).ToList();
            return Results.Ok(result);
        });

        categories.MapPost("/", async (ProductCategoryInput input, WorkshopDbContext db) =>
        {
            var name = (input.Name ?? "").Trim();
            if (name.Length == 0) return Results.BadRequest(new { message = "نام گروه کالا الزامی است." });
            if (await db.TotallProductCategories.AnyAsync(c => c.Name == name && c.Id != input.Id))
                return Results.Conflict(new { message = $"گروه کالایی با نام «{name}» قبلاً ثبت شده است." });
            if (input.Id > 0 && !await db.TotallProductCategories.AnyAsync(c => c.Id == input.Id)) return Results.NotFound();
            if (input.ParentId is > 0)
            {
                if (input.ParentId == input.Id) return Results.BadRequest(new { message = "گروه نمی‌تواند والد خودش باشد." });
                if (!await db.TotallProductCategories.AnyAsync(c => c.Id == input.ParentId)) return Results.BadRequest(new { message = "گروه والد پیدا نشد." });
                var map = await db.TotallProductCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.ParentId);
                // زنجیرهٔ والدها را تا ریشه بالا می‌رویم؛ چرخه فقط وقتی است که به گرهٔ تکراری برسیم،
                // نه وقتی زنجیره به گروه ریشه (بدون والد) می‌رسد.
                var current = input.ParentId.Value;
                var visited = new HashSet<int>();
                while (true)
                {
                    if (!visited.Add(current))
                        return Results.Conflict(new { message = "ساختار فعلی گروه‌ها چرخه دارد؛ ابتدا آن را اصلاح کنید." });
                    if (current == input.Id || (map.TryGetValue(current, out var seenParent) && seenParent == input.Id))
                        return Results.BadRequest(new { message = "گروه والد نمی‌تواند یکی از زیرگروه‌های همین گروه باشد." });
                    if (!map.TryGetValue(current, out var parent) || parent is not > 0) break;
                    current = parent.Value;
                }
            }

            var entity = input.Id == 0
                ? new ProductCategory { CreatedAt = DateTime.UtcNow }
                : await db.TotallProductCategories.FirstAsync(c => c.Id == input.Id);
            if (input.Id == 0) db.TotallProductCategories.Add(entity);
            var oldName = entity.Name;
            entity.Name = name;
            entity.Code = Clean(input.Code, 30);
            entity.ParentId = input.ParentId is > 0 ? input.ParentId : null;
            entity.Description = Clean(input.Description, 2000);
            entity.IsActive = input.IsActive;
            entity.SortOrder = input.SortOrder;
            entity.Valuation = input.Valuation;
            entity.IsVatIncluded = input.IsVatIncluded;
            entity.VatRate = input.VatRate;
            await db.SaveChangesAsync();
            if (oldName.Length > 0 && oldName != name)
            {
                var products = await db.TotallProducts.Where(p => p.CategoryId == entity.Id).ToListAsync();
                foreach (var product in products) product.Category = name;
                await db.SaveChangesAsync();
            }
            return Results.Ok(entity.Id);
        });

        categories.MapDelete("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var category = await db.TotallProductCategories.FirstOrDefaultAsync(c => c.Id == id);
            if (category is null) return Results.NotFound();
            if (await db.TotallProductCategories.AnyAsync(c => c.ParentId == id))
                return Results.Conflict(new { message = "این گروه زیرگروه دارد؛ ابتدا زیرگروه‌ها را حذف یا جابه‌جا کنید." });
            if (await db.TotallProducts.AnyAsync(p => p.CategoryId == id))
                return Results.Conflict(new { message = "برای این گروه کالا ثبت شده است؛ امکان حذف وجود ندارد." });
            if (await db.TotallProductAttributes.AnyAsync(a => a.CategoryId == id))
                return Results.Conflict(new { message = "ویژگی‌هایی به این گروه وابسته‌اند؛ ابتدا گروه ویژگی‌ها را تغییر دهید." });
            db.TotallProductCategories.Remove(category);
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        var attributes = app.MapGroup("/api/totall-inventory/attributes").WithTags("Totall Inventory · attributes");
        attributes.MapGet("/", async (bool? activeOnly, int? categoryId, WorkshopDbContext db) =>
        {
            var query = db.TotallProductAttributes.AsNoTracking();
            if (activeOnly == true) query = query.Where(a => a.IsActive);
            if (categoryId is > 0)
            {
                var categoryIds = await CategoryChainAsync(db, categoryId.Value);
                query = query.Where(a => a.CategoryId == null || categoryIds.Contains(a.CategoryId.Value));
            }
            var defs = await query.OrderBy(a => a.SortOrder).ThenBy(a => a.Name).ToListAsync();
            return Results.Ok(await AttributeDtosAsync(db, defs));
        });

        attributes.MapPost("/", async (ProductAttributeInput input, WorkshopDbContext db) =>
        {
            input.Options ??= new();
            var name = (input.Name ?? "").Trim();
            if (name.Length == 0) return Results.BadRequest(new { message = "نام ویژگی الزامی است." });
            if (!Enum.IsDefined(input.ValueType)) return Results.BadRequest(new { message = "نوع ویژگی معتبر نیست." });
            var options = input.Options.Where(o => !string.IsNullOrWhiteSpace(o.Title)).ToList();
            if (input.ValueType == AttributeValueType.List && options.Count == 0)
                return Results.BadRequest(new { message = "برای ویژگی فهرستی حداقل یک گزینه تعریف کنید." });
            if (options.Select(o => o.Title.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Count)
                return Results.BadRequest(new { message = "عنوان گزینه‌های یک ویژگی باید یکتا باشد." });
            if (input.CategoryId is > 0 && !await db.TotallProductCategories.AnyAsync(c => c.Id == input.CategoryId))
                return Results.BadRequest(new { message = "گروه کالای مرتبط پیدا نشد." });

            var entity = input.Id == 0
                ? new ProductAttributeDef { CreatedAt = DateTime.UtcNow }
                : await db.TotallProductAttributes.Include(a => a.Options).FirstOrDefaultAsync(a => a.Id == input.Id) ?? null!;
            if (entity is null) return Results.NotFound();
            await using var tx = await db.Database.BeginTransactionAsync();
            if (input.Id == 0) db.TotallProductAttributes.Add(entity);
            entity.Name = name;
            entity.Code = Clean(input.Code, 50);
            entity.ValueType = input.ValueType;
            entity.Unit = Clean(input.Unit, 50);
            entity.CategoryId = input.CategoryId is > 0 ? input.CategoryId : null;
            entity.IsRequired = input.IsRequired;
            entity.ShowInList = input.ShowInList;
            entity.SortOrder = input.SortOrder;
            entity.IsActive = input.IsActive;
            entity.Description = Clean(input.Description, 2000);
            await db.SaveChangesAsync();

            var existing = entity.Options.ToList();
            foreach (var optionInput in options)
            {
                if (optionInput.Id > 0 && existing.All(o => o.Id != optionInput.Id))
                    return Results.BadRequest(new { message = "یکی از گزینه‌ها به این ویژگی تعلق ندارد." });
            }
            var retainedIds = options.Where(o => o.Id > 0).Select(o => o.Id).ToHashSet();
            var removed = existing.Where(o => !retainedIds.Contains(o.Id)).ToList();
            if (removed.Count > 0)
            {
                var removedIds = removed.Select(o => o.Id).ToArray();
                var values = await db.TotallProductAttributeValues.Where(v => removedIds.Contains(v.OptionId ?? 0)).ToListAsync();
                db.TotallProductAttributeValues.RemoveRange(values);
                db.TotallProductAttributeOptions.RemoveRange(removed);
            }
            var order = 0;
            foreach (var item in options)
            {
                var option = item.Id > 0 ? existing.FirstOrDefault(o => o.Id == item.Id) : null;
                if (option is null)
                {
                    option = new ProductAttributeOption { AttributeId = entity.Id };
                    db.TotallProductAttributeOptions.Add(option);
                }
                option.Title = item.Title.Trim();
                option.SortOrder = order++;
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            var saved = await db.TotallProductAttributes.AsNoTracking().FirstAsync(a => a.Id == entity.Id);
            return Results.Ok((await AttributeDtosAsync(db, new[] { saved })).Single());
        });

        attributes.MapDelete("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var entity = await db.TotallProductAttributes.FirstOrDefaultAsync(a => a.Id == id);
            if (entity is null) return Results.NotFound();
            await using var tx = await db.Database.BeginTransactionAsync();
            var values = await db.TotallProductAttributeValues.Where(v => v.AttributeId == id).ToListAsync();
            var options = await db.TotallProductAttributeOptions.Where(o => o.AttributeId == id).ToListAsync();
            db.TotallProductAttributeValues.RemoveRange(values);
            db.TotallProductAttributeOptions.RemoveRange(options);
            db.TotallProductAttributes.Remove(entity);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.Ok(new { ok = true });
        });
        return app;
    }

    private static async Task<List<ProductAttributeDto>> AttributeDtosAsync(WorkshopDbContext db, IEnumerable<ProductAttributeDef> defs)
    {
        var list = defs.ToList();
        var ids = list.Select(a => a.Id).ToArray();
        var options = await db.TotallProductAttributeOptions.AsNoTracking().Where(o => ids.Contains(o.AttributeId))
            .OrderBy(o => o.SortOrder).ThenBy(o => o.Id).ToListAsync();
        var usage = await db.TotallProductAttributeValues.AsNoTracking().Where(v => ids.Contains(v.AttributeId))
            .GroupBy(v => v.AttributeId).Select(g => new { Id = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Count);
        var cats = await db.TotallProductCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
        return list.Select(a => new ProductAttributeDto
        {
            Id = a.Id, Name = a.Name, Code = a.Code, ValueType = a.ValueType, Unit = a.Unit,
            CategoryId = a.CategoryId, CategoryName = a.CategoryId is int categoryId && cats.TryGetValue(categoryId, out var n) ? n : null,
            IsRequired = a.IsRequired, ShowInList = a.ShowInList, SortOrder = a.SortOrder, IsActive = a.IsActive,
            Description = a.Description, UsageCount = usage.GetValueOrDefault(a.Id),
            Options = options.Where(o => o.AttributeId == a.Id)
                .Select(o => new ProductAttributeOptionInput { Id = o.Id, Title = o.Title, SortOrder = o.SortOrder }).ToList()
        }).ToList();
    }

    private static async Task<List<int>> CategoryChainAsync(WorkshopDbContext db, int categoryId)
    {
        var parents = await db.TotallProductCategories.AsNoTracking().Select(c => new { c.Id, c.ParentId })
            .ToDictionaryAsync(c => c.Id, c => c.ParentId);
        var chain = new List<int>();
        var current = (int?)categoryId;
        while (current is > 0 && chain.Count < 100 && !chain.Contains(current.Value))
        {
            chain.Add(current.Value);
            current = parents.TryGetValue(current.Value, out var parentId) ? parentId : null;
        }
        return chain;
    }

    private static int GetDepth(ProductCategory category, Dictionary<int, ProductCategory> map)
    {
        var depth = 0;
        var current = category;
        var seen = new HashSet<int> { category.Id };
        while (current.ParentId is int parentId && map.TryGetValue(parentId, out var parent) && seen.Add(parentId) && depth < 100)
        {
            current = parent;
            depth++;
        }
        return depth;
    }

    private static string GetPath(ProductCategory category, Dictionary<int, ProductCategory> map)
    {
        var names = new List<string>();
        var current = category;
        var seen = new HashSet<int>();
        while (seen.Add(current.Id) && names.Count < 100)
        {
            names.Add(current.Name);
            if (current.ParentId is not int parentId || !map.TryGetValue(parentId, out var parent)) break;
            current = parent;
        }
        names.Reverse();
        return string.Join(" / ", names);
    }

    private static string? Clean(string? value, int maxLength)
    {
        var clean = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return clean is not null && clean.Length > maxLength ? clean[..maxLength] : clean;
    }
}
