using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class InventoryProductAttributeEndpoints
{
    public static IEndpointRouteBuilder MapInventoryProductAttributeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory/product-attributes").WithTags("Inventory · product attributes");

        group.MapGet("/", async (bool? activeOnly, int? categoryId, WorkshopDbContext db) =>
        {
            var query = db.InventoryProductAttributes.AsNoTracking().AsQueryable();
            if (activeOnly == true) query = query.Where(a => a.IsActive);
            if (categoryId is > 0)
            {
                var categoryIds = await GetCategoryChainAsync(db, categoryId.Value);
                query = query.Where(a => a.CategoryId == null || categoryIds.Contains(a.CategoryId.Value));
            }
            var definitions = await query.OrderBy(a => a.SortOrder).ThenBy(a => a.Name).ThenBy(a => a.Id).ToListAsync();
            return Results.Ok(await ToDtosAsync(db, definitions));
        });

        group.MapGet("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var definition = await db.InventoryProductAttributes.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
            if (definition is null) return Results.NotFound();
            return Results.Ok((await ToDtosAsync(db, new[] { definition })).Single());
        });

        group.MapPost("/", async (InventoryProductAttributeInput input, WorkshopDbContext db) =>
        {
            var validation = await ValidateAsync(db, input);
            if (validation is not null) return Results.BadRequest(new { message = validation });

            await using var tx = await db.Database.BeginTransactionAsync();
            InventoryProductAttribute entity;
            if (input.Id == 0)
            {
                entity = new InventoryProductAttribute { CreatedAt = DateTime.UtcNow };
                db.InventoryProductAttributes.Add(entity);
            }
            else
            {
                entity = await db.InventoryProductAttributes.Include(a => a.Options)
                    .FirstOrDefaultAsync(a => a.Id == input.Id) ?? null!;
                if (entity is null) return Results.NotFound();
                var incomingIds = input.Options.Where(o => o.Id > 0).Select(o => o.Id).ToHashSet();
                if (entity.Options.Any(o => !incomingIds.Contains(o.Id)
                    && db.InventoryProductAttributeValues.Any(v => v.OptionId == o.Id)))
                    return Results.Conflict(new { message = "گزینه‌ای که برای کالا استفاده شده قابل حذف نیست؛ ابتدا مقدار کالای وابسته را اصلاح کنید." });
            }

            entity.Name = input.Name.Trim();
            entity.Code = Clean(input.Code, 50);
            entity.ValueType = input.ValueType;
            entity.Unit = Clean(input.Unit, 50);
            entity.CategoryId = input.CategoryId is > 0 ? input.CategoryId : null;
            entity.IsRequired = input.IsRequired;
            entity.ShowInList = input.ShowInList;
            entity.SortOrder = input.SortOrder;
            entity.IsActive = input.IsActive;
            entity.Description = Clean(input.Description, 1000);
            await db.SaveChangesAsync();

            var oldOptions = entity.Options.ToList();
            var keepIds = input.Options.Where(o => !string.IsNullOrWhiteSpace(o.Title) && o.Id > 0).Select(o => o.Id).ToHashSet();
            db.InventoryProductAttributeOptions.RemoveRange(oldOptions.Where(o => !keepIds.Contains(o.Id)));
            var order = 0;
            foreach (var optionInput in input.Options.Where(o => !string.IsNullOrWhiteSpace(o.Title)))
            {
                var option = optionInput.Id > 0 ? oldOptions.FirstOrDefault(o => o.Id == optionInput.Id) : null;
                if (option is null)
                {
                    option = new InventoryProductAttributeOption { AttributeId = entity.Id };
                    db.InventoryProductAttributeOptions.Add(option);
                }
                option.Title = optionInput.Title.Trim();
                option.SortOrder = order++;
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            var saved = await db.InventoryProductAttributes.AsNoTracking().FirstAsync(a => a.Id == entity.Id);
            return Results.Ok((await ToDtosAsync(db, new[] { saved })).Single());
        });

        group.MapDelete("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var definition = await db.InventoryProductAttributes.FirstOrDefaultAsync(a => a.Id == id);
            if (definition is null) return Results.NotFound();
            // Matches the source module's explicit delete behavior: deleting a definition removes its values/options.
            await using var tx = await db.Database.BeginTransactionAsync();
            var values = await db.InventoryProductAttributeValues.Where(v => v.AttributeId == id).ToListAsync();
            var options = await db.InventoryProductAttributeOptions.Where(o => o.AttributeId == id).ToListAsync();
            db.InventoryProductAttributeValues.RemoveRange(values);
            db.InventoryProductAttributeOptions.RemoveRange(options);
            db.InventoryProductAttributes.Remove(definition);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.Ok(new { ok = true });
        });

        app.MapGet("/api/inventory/parts/{partId:int}/attributes", async (int partId, int? categoryId, WorkshopDbContext db) =>
        {
            if (partId > 0)
            {
                var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == partId);
                if (part is null) return Results.NotFound();
                categoryId ??= part.CategoryId;
            }
            return Results.Ok(await GetPartValuesAsync(db, partId, categoryId));
        }).WithTags("Inventory · product attributes");

        return app;
    }

    public static async Task<string?> ValidatePartValuesAsync(WorkshopDbContext db, int partId, int? categoryId,
        IReadOnlyCollection<InventoryProductAttributeValueInput>? incoming)
    {
        var existingValues = partId > 0
            ? await db.InventoryProductAttributeValues.AsNoTracking().Where(v => v.PartId == partId).ToListAsync()
            : new List<InventoryProductAttributeValue>();
        // Null from an older caller means preserve saved values, not bypass required-value checks.
        incoming ??= existingValues.Select(v => new InventoryProductAttributeValueInput
        {
            AttributeId = v.AttributeId, OptionId = v.OptionId, TextValue = v.TextValue,
            NumberValue = v.NumberValue, BoolValue = v.BoolValue, DateValue = v.DateValue
        }).ToList();
        if (incoming.Any(v => v.AttributeId <= 0) || incoming.Select(v => v.AttributeId).Distinct().Count() != incoming.Count)
            return "ویژگی تکراری یا نامعتبر در کالا ارسال شده است.";

        var applicableIds = (await GetApplicableDefinitionsAsync(db, categoryId)).Select(a => a.Id).ToHashSet();
        var existingIds = existingValues.Select(v => v.AttributeId).ToList();
        var allowedIds = applicableIds.Concat(existingIds).ToHashSet();
        if (incoming.Any(v => !allowedIds.Contains(v.AttributeId)))
            return "یکی از ویژگی‌ها برای گروه کالای انتخاب‌شده معتبر نیست.";

        var definitions = await db.InventoryProductAttributes.AsNoTracking()
            .Where(a => allowedIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id);
        foreach (var definition in definitions.Values.Where(a => a.IsActive && a.IsRequired && applicableIds.Contains(a.Id)))
        {
            var value = incoming.FirstOrDefault(v => v.AttributeId == definition.Id);
            if (value is null || IsEmpty(value)) return $"مقدار ویژگی «{definition.Name}» الزامی است.";
        }

        var listAttributeIds = definitions.Values.Where(a => a.ValueType == InventoryAttributeValueType.List).Select(a => a.Id).ToArray();
        var optionOwners = await db.InventoryProductAttributeOptions.AsNoTracking()
            .Where(o => listAttributeIds.Contains(o.AttributeId)).ToDictionaryAsync(o => o.Id, o => o.AttributeId);
        foreach (var value in incoming)
        {
            var definition = definitions[value.AttributeId];
            var hasOtherTypeValue = definition.ValueType switch
            {
                InventoryAttributeValueType.Text => value.NumberValue.HasValue || value.BoolValue.HasValue || value.DateValue.HasValue || value.OptionId.HasValue,
                InventoryAttributeValueType.Number => !string.IsNullOrWhiteSpace(value.TextValue) || value.BoolValue.HasValue || value.DateValue.HasValue || value.OptionId.HasValue,
                InventoryAttributeValueType.Boolean => !string.IsNullOrWhiteSpace(value.TextValue) || value.NumberValue.HasValue || value.DateValue.HasValue || value.OptionId.HasValue,
                InventoryAttributeValueType.Date => !string.IsNullOrWhiteSpace(value.TextValue) || value.NumberValue.HasValue || value.BoolValue.HasValue || value.OptionId.HasValue,
                InventoryAttributeValueType.List => !string.IsNullOrWhiteSpace(value.TextValue) || value.NumberValue.HasValue || value.BoolValue.HasValue || value.DateValue.HasValue,
                _ => true
            };
            if (hasOtherTypeValue) return $"نوع مقدار واردشده با ویژگی «{definition.Name}» سازگار نیست.";
            if (definition.ValueType == InventoryAttributeValueType.Text && value.TextValue?.Length > 500)
                return $"مقدار ویژگی «{definition.Name}» بیشتر از ۵۰۰ نویسه است.";
            if (definition.ValueType == InventoryAttributeValueType.Number && value.NumberValue is decimal number && number != decimal.Round(number, 4))
                return $"مقدار عددی ویژگی «{definition.Name}» حداکثر چهار رقم اعشار می‌پذیرد.";
            if (definition.ValueType == InventoryAttributeValueType.List && value.OptionId is int optionId && optionId > 0
                && (!optionOwners.TryGetValue(optionId, out var ownerId) || ownerId != definition.Id))
                return $"گزینهٔ انتخاب‌شده برای ویژگی «{definition.Name}» معتبر نیست.";
        }
        return null;
    }

    public static async Task SavePartValuesAsync(WorkshopDbContext db, int partId,
        IReadOnlyCollection<InventoryProductAttributeValueInput>? incoming)
    {
        if (incoming is null) return;
        var current = await db.InventoryProductAttributeValues.Where(v => v.PartId == partId).ToListAsync();
        var incomingIds = incoming.Select(v => v.AttributeId).ToHashSet();
        db.InventoryProductAttributeValues.RemoveRange(current.Where(v => !incomingIds.Contains(v.AttributeId)));
        foreach (var input in incoming)
        {
            var value = current.FirstOrDefault(v => v.AttributeId == input.AttributeId);
            if (value is null)
            {
                value = new InventoryProductAttributeValue { PartId = partId, AttributeId = input.AttributeId };
                db.InventoryProductAttributeValues.Add(value);
            }
            value.OptionId = input.OptionId is > 0 ? input.OptionId : null;
            value.TextValue = Clean(input.TextValue, 500);
            value.NumberValue = input.NumberValue;
            value.BoolValue = input.BoolValue;
            value.DateValue = input.DateValue;
        }
        await db.SaveChangesAsync();
    }

    private static async Task<List<InventoryProductAttributeValueDto>> GetPartValuesAsync(
        WorkshopDbContext db, int partId, int? categoryId)
    {
        var definitions = await GetApplicableDefinitionsAsync(db, categoryId);
        var savedValues = partId > 0
            ? await db.InventoryProductAttributeValues.AsNoTracking().Where(v => v.PartId == partId).ToListAsync()
            : new List<InventoryProductAttributeValue>();
        var existingIds = savedValues.Select(v => v.AttributeId).Except(definitions.Select(d => d.Id)).ToArray();
        if (existingIds.Length > 0)
        {
            var extras = await db.InventoryProductAttributes.AsNoTracking().Where(a => existingIds.Contains(a.Id)).ToListAsync();
            definitions.AddRange(extras);
        }
        var ids = definitions.Select(a => a.Id).ToArray();
        var options = await db.InventoryProductAttributeOptions.AsNoTracking().Where(o => ids.Contains(o.AttributeId))
            .OrderBy(o => o.SortOrder).ThenBy(o => o.Id).ToListAsync();
        return definitions.OrderBy(a => a.SortOrder).ThenBy(a => a.Name).Select(a =>
        {
            var saved = savedValues.FirstOrDefault(v => v.AttributeId == a.Id);
            var dto = new InventoryProductAttributeValueDto
            {
                AttributeId = a.Id, AttributeName = a.Name, ValueType = a.ValueType, Unit = a.Unit,
                IsRequired = a.IsRequired, IsActive = a.IsActive, SortOrder = a.SortOrder,
                OptionId = saved?.OptionId, TextValue = saved?.TextValue, NumberValue = saved?.NumberValue,
                BoolValue = saved?.BoolValue, DateValue = saved?.DateValue,
                Options = options.Where(o => o.AttributeId == a.Id)
                    .Select(o => new InventoryProductAttributeOptionInput { Id = o.Id, Title = o.Title, SortOrder = o.SortOrder }).ToList()
            };
            dto.Display = a.ValueType switch
            {
                InventoryAttributeValueType.Text => dto.TextValue ?? "",
                InventoryAttributeValueType.Number => dto.NumberValue?.ToString("0.####") ?? "",
                InventoryAttributeValueType.Boolean => dto.BoolValue is null ? "" : dto.BoolValue.Value ? "بله" : "خیر",
                InventoryAttributeValueType.Date => dto.DateValue?.ToString("yyyy-MM-dd") ?? "",
                InventoryAttributeValueType.List => dto.Options.FirstOrDefault(o => o.Id == dto.OptionId)?.Title ?? "",
                _ => ""
            };
            return dto;
        }).ToList();
    }

    private static async Task<List<InventoryProductAttribute>> GetApplicableDefinitionsAsync(WorkshopDbContext db, int? categoryId)
    {
        var query = db.InventoryProductAttributes.AsNoTracking().Where(a => a.IsActive);
        if (categoryId is not > 0) return await query.Where(a => a.CategoryId == null)
            .OrderBy(a => a.SortOrder).ThenBy(a => a.Name).ToListAsync();
        var categoryIds = await GetCategoryChainAsync(db, categoryId.Value);
        return await query.Where(a => a.CategoryId == null || categoryIds.Contains(a.CategoryId.Value))
            .OrderBy(a => a.SortOrder).ThenBy(a => a.Name).ToListAsync();
    }

    private static bool IsEmpty(InventoryProductAttributeValueInput value)
        => value.OptionId is null or 0 && string.IsNullOrWhiteSpace(value.TextValue)
            && !value.NumberValue.HasValue && !value.BoolValue.HasValue && !value.DateValue.HasValue;

    private static async Task<string?> ValidateAsync(WorkshopDbContext db, InventoryProductAttributeInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) return "نام ویژگی الزامی است.";
        if (!Enum.IsDefined(input.ValueType)) return "نوع مقدار ویژگی معتبر نیست.";
        input.Options ??= new();
        var options = input.Options.Where(o => !string.IsNullOrWhiteSpace(o.Title)).ToList();
        if (input.ValueType == InventoryAttributeValueType.List && options.Count == 0)
            return "برای ویژگی فهرستی حداقل یک گزینه تعریف کنید.";
        if (options.Select(o => o.Title.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Count)
            return "عنوان گزینه‌های یک ویژگی باید یکتا باشد.";
        if (options.Select(o => o.Id).Where(id => id > 0).Distinct().Count() != options.Count(o => o.Id > 0))
            return "شناسهٔ گزینه تکراری است.";
        if (input.CategoryId is > 0 && !await db.PartCategories.AnyAsync(c => c.Id == input.CategoryId))
            return "گروه کالای مرتبط پیدا نشد.";
        if (input.Id > 0)
        {
            var currentIds = await db.InventoryProductAttributeOptions.Where(o => o.AttributeId == input.Id).Select(o => o.Id).ToListAsync();
            if (!await db.InventoryProductAttributes.AnyAsync(a => a.Id == input.Id)) return null; // caller returns 404
            if (options.Any(o => o.Id > 0 && !currentIds.Contains(o.Id))) return "یکی از گزینه‌ها به این ویژگی تعلق ندارد.";
        }
        else if (options.Any(o => o.Id > 0)) return "برای ویژگی تازه، گزینه‌ها نباید شناسهٔ قبلی داشته باشند.";
        return null;
    }

    private static async Task<List<int>> GetCategoryChainAsync(WorkshopDbContext db, int categoryId)
    {
        var parents = await db.PartCategories.AsNoTracking().Select(c => new { c.Id, c.ParentId }).ToDictionaryAsync(c => c.Id, c => c.ParentId);
        var result = new List<int>();
        var current = (int?)categoryId;
        while (current is > 0 && result.Count < 100 && !result.Contains(current.Value))
        {
            result.Add(current.Value);
            current = parents.TryGetValue(current.Value, out var parentId) ? parentId : null;
        }
        return result;
    }

    private static async Task<List<InventoryProductAttributeDto>> ToDtosAsync(WorkshopDbContext db, IEnumerable<InventoryProductAttribute> entities)
    {
        var list = entities.ToList();
        var ids = list.Select(a => a.Id).ToArray();
        var options = await db.InventoryProductAttributeOptions.AsNoTracking().Where(o => ids.Contains(o.AttributeId))
            .OrderBy(o => o.SortOrder).ThenBy(o => o.Id).ToListAsync();
        var usage = await db.InventoryProductAttributeValues.AsNoTracking().Where(v => ids.Contains(v.AttributeId))
            .GroupBy(v => v.AttributeId).Select(g => new { Id = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Count);
        var categoryIds = list.Where(a => a.CategoryId.HasValue).Select(a => a.CategoryId!.Value).Distinct().ToArray();
        var categoryNames = await db.PartCategories.AsNoTracking().Where(c => categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name);
        return list.Select(a => new InventoryProductAttributeDto
        {
            Id = a.Id, Name = a.Name, Code = a.Code, ValueType = a.ValueType, Unit = a.Unit,
            CategoryId = a.CategoryId, CategoryName = a.CategoryId is int category && categoryNames.TryGetValue(category, out var name) ? name : null,
            IsRequired = a.IsRequired, ShowInList = a.ShowInList, SortOrder = a.SortOrder, IsActive = a.IsActive,
            Description = a.Description, UsageCount = usage.GetValueOrDefault(a.Id),
            Options = options.Where(o => o.AttributeId == a.Id)
                .Select(o => new InventoryProductAttributeOptionInput { Id = o.Id, Title = o.Title, SortOrder = o.SortOrder }).ToList()
        }).ToList();
    }

    private static string? Clean(string? value, int max)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(value.Trim().Length, max)];
}
