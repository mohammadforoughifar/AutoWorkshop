using AutoWorkshop.Domain;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class TotallInventoryProductEndpoints
{
    public static IEndpointRouteBuilder MapTotallInventoryProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/totall-inventory/products").WithTags("Totall Inventory · products");
        // below/activeOnly اختیاری‌اند؛ نبودنشان در query نباید درخواست را رد کند
        group.MapGet("/", async (string? search, int? categoryId, int? warehouseId, bool? below, bool? activeOnly, WorkshopDbContext db) =>
        {
            var q = db.TotallProducts.AsNoTracking().AsQueryable();
            if (activeOnly == true) q = q.Where(p => p.IsActive);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();
                q = q.Where(p => p.Name.Contains(s) || p.Code.Contains(s) || (p.Barcode != null && p.Barcode.Contains(s))
                    || (p.Brand != null && p.Brand.Contains(s)) || (p.PartNumber != null && p.PartNumber.Contains(s)));
            }
            if (categoryId is > 0)
            {
                var ids = await CategorySubtreeIdsAsync(db, categoryId.Value);
                q = q.Where(p => p.CategoryId.HasValue && ids.Contains(p.CategoryId.Value));
            }
            if (warehouseId is > 0) q = q.Where(p => p.IsService || p.WarehouseId == warehouseId);
            if (below == true)
                q = q.Where(p => p.ReorderPoint > 0 && (db.TotallInvStocks.Where(s => s.ProductId == p.Id
                    && (warehouseId == null || warehouseId == 0 || s.WarehouseId == warehouseId)).Sum(s => (decimal?)s.Quantity) ?? 0) <= p.ReorderPoint);

            var products = await q.OrderBy(p => p.Name).ThenBy(p => p.Id).Take(500).ToListAsync();
            var idsForStocks = products.Select(p => p.Id).ToArray();
            var stockQuery = db.TotallInvStocks.AsNoTracking().Where(s => idsForStocks.Contains(s.ProductId));
            if (warehouseId is > 0) stockQuery = stockQuery.Where(s => s.WarehouseId == warehouseId);
            var stocks = await stockQuery.ToListAsync();
            var categoryNames = await db.TotallProductCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
            var warehouseNames = await db.TotallWarehouses.AsNoTracking().ToDictionaryAsync(w => w.Id, w => w.Name);
            var result = products.Select(p =>
            {
                var rows = stocks.Where(s => s.ProductId == p.Id).ToList();
                return new ProductDto
                {
                    Id = p.Id, Code = p.Code, Name = p.Name, EnName = p.EnName, Unit = p.Unit, SecondUnit = p.SecondUnit,
                    UnitFactor = p.UnitFactor, Category = p.Category, CategoryId = p.CategoryId,
                    CategoryName = p.CategoryId is int catId && categoryNames.TryGetValue(catId, out var cn) ? cn : p.Category,
                    Barcode = p.Barcode, Brand = p.Brand, Model = p.Model, PartNumber = p.PartNumber,
                    IsActive = p.IsActive, IsService = p.IsService, PurchasePrice = p.PurchasePrice, SalePrice = p.SalePrice,
                    SalePrice2 = p.SalePrice2, Valuation = p.Valuation, TaxCode = p.TaxCode, TaxUnitCode = p.TaxUnitCode,
                    IsVatIncluded = p.IsVatIncluded, VatRate = p.VatRate, InvoiceVatValue = p.InvoiceVatValue,
                    DutyRate = p.DutyRate, OtherTaxRate = p.OtherTaxRate, CustomsCode = p.CustomsCode,
                    CountryOfOrigin = p.CountryOfOrigin, WarehouseId = p.WarehouseId,
                    WarehouseName = p.WarehouseId is int whId && warehouseNames.TryGetValue(whId, out var wn) ? wn : null,
                    ReorderPoint = p.ReorderPoint, MaxStock = p.MaxStock, MinOrderQty = p.MinOrderQty, ShelfCode = p.ShelfCode,
                    TrackBatch = p.TrackBatch, TrackSerial = p.TrackSerial, TrackExpiry = p.TrackExpiry,
                    ShelfLifeDays = p.ShelfLifeDays, Weight = p.Weight, Length = p.Length, Width = p.Width, Height = p.Height,
                    Description = p.Description, Note = p.Note, ImageUrl = p.ImageUrl,
                    TotalStock = rows.Sum(s => s.Quantity), StockValue = rows.Sum(s => s.Value),
                    AvgCost = rows.Sum(s => s.Quantity) != 0 ? rows.Sum(s => s.Value) / rows.Sum(s => s.Quantity) : 0
                };
            }).ToList();
            return Results.Ok(result);
        });

        group.MapGet("/paged", async (string? search, int? categoryId, int? warehouseId, bool? below, bool? activeOnly,
            int? skip, int? take, WorkshopDbContext db) =>
        {
            var offset = Math.Max(0, skip ?? 0);
            var limit = Math.Clamp(take ?? 25, 1, 100);
            var q = db.TotallProducts.AsNoTracking().AsQueryable();
            if (activeOnly == true) q = q.Where(p => p.IsActive);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                q = q.Where(p => p.Name.Contains(term) || p.Code.Contains(term) || (p.Barcode != null && p.Barcode.Contains(term))
                    || (p.Brand != null && p.Brand.Contains(term)) || (p.PartNumber != null && p.PartNumber.Contains(term)));
            }
            if (categoryId is > 0)
            {
                var categoryIds = await CategorySubtreeIdsAsync(db, categoryId.Value);
                q = q.Where(p => p.CategoryId.HasValue && categoryIds.Contains(p.CategoryId.Value));
            }
            if (warehouseId is > 0) q = q.Where(p => p.IsService || p.WarehouseId == warehouseId);
            if (below == true)
                q = q.Where(p => p.ReorderPoint > 0 && (db.TotallInvStocks.Where(s => s.ProductId == p.Id
                    && (warehouseId == null || warehouseId == 0 || s.WarehouseId == warehouseId)).Sum(s => (decimal?)s.Quantity) ?? 0) <= p.ReorderPoint);

            var total = await q.CountAsync();
            var products = await q.OrderBy(p => p.Name).ThenBy(p => p.Id).Skip(offset).Take(limit).ToListAsync();
            var productIds = products.Select(p => p.Id).ToArray();
            var stocks = await db.TotallInvStocks.AsNoTracking().Where(s => productIds.Contains(s.ProductId)
                && (warehouseId == null || warehouseId <= 0 || s.WarehouseId == warehouseId)).ToListAsync();
            var categoryIdsForNames = products.Where(p => p.CategoryId.HasValue).Select(p => p.CategoryId!.Value).Distinct().ToArray();
            var categoryNames = await db.TotallProductCategories.AsNoTracking().Where(c => categoryIdsForNames.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name);
            var items = products.Select(p =>
            {
                var stockRows = stocks.Where(s => s.ProductId == p.Id).ToList();
                return new ProductDto
                {
                    Id = p.Id, Code = p.Code, Name = p.Name, Unit = p.Unit, CategoryId = p.CategoryId,
                    Brand = p.Brand, Barcode = p.Barcode, PartNumber = p.PartNumber, ImageUrl = p.ImageUrl,
                    CategoryName = p.CategoryId is int catId && categoryNames.TryGetValue(catId, out var catName) ? catName : p.Category,
                    IsActive = p.IsActive, IsService = p.IsService, TotalStock = stockRows.Sum(s => s.Quantity),
                    StockValue = stockRows.Sum(s => s.Value), AvgCost = stockRows.Sum(s => s.Quantity) == 0 ? 0 : stockRows.Sum(s => s.Value) / stockRows.Sum(s => s.Quantity)
                };
            }).ToList();
            return Results.Ok(new ProductPageResult { Items = items, TotalCount = total, Skip = offset, Take = limit });
        });

        group.MapGet("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var product = await db.TotallProducts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            if (product is null) return Results.NotFound();
            return Results.Ok(await ToDtoAsync(db, product));
        });

        group.MapPost("/", async (ProductInput input, WorkshopDbContext db) =>
        {
            input.Attributes ??= new();
            var name = (input.Name ?? "").Trim();
            var code = (input.Code ?? "").Trim();
            if (name.Length == 0) return Results.BadRequest(new { message = "نام کالا الزامی است." });
            if (input.CategoryId is > 0 && !await db.TotallProductCategories.AnyAsync(c => c.Id == input.CategoryId))
                return Results.BadRequest(new { message = "گروه کالا پیدا نشد." });
            if (code.Length == 0)
            {
                if (input.Id > 0) return Results.BadRequest(new { message = "کد کالای موجود را نمی‌توان خالی کرد." });
                var settings = await db.TotallWarehousingSettings.AsNoTracking().FirstOrDefaultAsync();
                if (settings?.AutoCodeFromCategory != true) return Results.BadRequest(new { message = "کد کالا الزامی است؛ تولید خودکار کد در تنظیمات فعال نیست." });
                code = await GenerateProductCodeAsync(db, input.CategoryId, settings);
                input.Code = code;
            }
            if (code.Length > 50) return Results.BadRequest(new { message = "کد کالا بیش از حد مجاز است." });
            if (!input.IsService && input.WarehouseId is not > 0)
                return Results.BadRequest(new { message = "برای کالای انباری، انبار اختصاصی را انتخاب کنید." });
            if (input.WarehouseId is > 0 && !await db.TotallWarehouses.AnyAsync(w => w.Id == input.WarehouseId))
                return Results.BadRequest(new { message = "انبار انتخاب‌شده پیدا نشد." });
            if (input.UnitFactor is <= 0) return Results.BadRequest(new { message = "ضریب واحد فرعی باید بزرگ‌تر از صفر باشد." });
            if (await db.TotallProducts.AnyAsync(p => p.Code == code && p.Id != input.Id))
                return Results.Conflict(new { message = $"کالایی با کد «{code}» قبلاً ثبت شده است." });
            if (input.Id > 0 && !await db.TotallProducts.AnyAsync(p => p.Id == input.Id)) return Results.NotFound();

            var attrError = await ValidateAttributesAsync(db, input.Id, input.CategoryId, input.Attributes);
            if (attrError is not null) return Results.BadRequest(new { message = attrError });

            await using var tx = await db.Database.BeginTransactionAsync();
            var entity = input.Id == 0
                ? new Product { CreatedAt = DateTime.UtcNow }
                : await db.TotallProducts.FirstAsync(p => p.Id == input.Id);
            if (input.Id == 0) db.TotallProducts.Add(entity);
            entity.Code = code;
            entity.Name = name;
            entity.EnName = Clean(input.EnName, 200);
            entity.Unit = string.IsNullOrWhiteSpace(input.Unit) ? "عدد" : input.Unit.Trim();
            entity.SecondUnit = Clean(input.SecondUnit, 50);
            entity.UnitFactor = input.UnitFactor;
            entity.CategoryId = input.CategoryId is > 0 ? input.CategoryId : null;
            entity.Category = entity.CategoryId is int categoryId
                ? await db.TotallProductCategories.Where(c => c.Id == categoryId).Select(c => c.Name).FirstOrDefaultAsync() : null;
            entity.Barcode = Clean(input.Barcode, 100);
            entity.Brand = Clean(input.Brand, 100);
            entity.Model = Clean(input.Model, 100);
            entity.PartNumber = Clean(input.PartNumber, 100);
            entity.IsActive = input.IsActive;
            entity.IsService = input.IsService;
            entity.PurchasePrice = input.PurchasePrice;
            entity.SalePrice = input.SalePrice;
            entity.SalePrice2 = input.SalePrice2;
            entity.Valuation = input.Valuation;
            entity.TaxCode = Clean(input.TaxCode, 20);
            entity.TaxUnitCode = Clean(input.TaxUnitCode, 20);
            entity.IsVatIncluded = input.IsVatIncluded;
            entity.VatRate = input.VatRate;
            entity.InvoiceVatValue = input.InvoiceVatValue;
            entity.DutyRate = input.DutyRate;
            entity.OtherTaxRate = input.OtherTaxRate;
            entity.CustomsCode = Clean(input.CustomsCode, 30);
            entity.CountryOfOrigin = Clean(input.CountryOfOrigin, 80);
            entity.WarehouseId = input.IsService ? null : input.WarehouseId;
            entity.ReorderPoint = input.ReorderPoint;
            entity.MaxStock = input.MaxStock;
            entity.MinOrderQty = input.MinOrderQty;
            entity.ShelfCode = Clean(input.ShelfCode, 50);
            entity.TrackBatch = input.TrackBatch;
            entity.TrackSerial = input.TrackSerial;
            entity.TrackExpiry = input.TrackExpiry;
            entity.ShelfLifeDays = input.ShelfLifeDays;
            entity.Weight = input.Weight; entity.Length = input.Length; entity.Width = input.Width; entity.Height = input.Height;
            entity.Description = Clean(input.Description, 4000);
            entity.Note = Clean(input.Note, 2000);
            entity.ImageUrl = Clean(input.ImageUrl, 300);
            await db.SaveChangesAsync();

            var currentValues = await db.TotallProductAttributeValues.Where(v => v.ProductId == entity.Id).ToListAsync();
            var incomingIds = input.Attributes.Select(v => v.AttributeId).ToHashSet();
            db.TotallProductAttributeValues.RemoveRange(currentValues.Where(v => !incomingIds.Contains(v.AttributeId)));
            foreach (var incoming in input.Attributes)
            {
                var value = currentValues.FirstOrDefault(v => v.AttributeId == incoming.AttributeId);
                if (value is null)
                {
                    value = new ProductAttributeValue { ProductId = entity.Id, AttributeId = incoming.AttributeId };
                    db.TotallProductAttributeValues.Add(value);
                }
                value.OptionId = incoming.OptionId is > 0 ? incoming.OptionId : null;
                value.TextValue = Clean(incoming.TextValue, 500);
                value.NumberValue = incoming.NumberValue;
                value.BoolValue = incoming.BoolValue;
                value.DateValue = incoming.DateValue;
            }
            await db.SaveChangesAsync();
            await SaveCompatibilityAsync(db, entity.Id, input);
            await tx.CommitAsync();
            // کالای ERP همین لحظه به کاتالوگ قطعات تعمیرگاه بازتاب می‌شود تا در ایستگاه/انبار قابل انتخاب باشد.
            await ErpCatalogSync.SyncProductAsync(db, entity.Id);
            var saved = await db.TotallProducts.AsNoTracking().FirstAsync(p => p.Id == entity.Id);
            return Results.Ok(await ToDtoAsync(db, saved));
        });

        // انتقال/همگام‌سازی دستی همهٔ کالاهای ERP به کاتالوگ قطعات تعمیرگاه (پرکردن اولیه و اصلاح).
        group.MapPost("/sync-to-workshop", async (WorkshopDbContext db) =>
        {
            var result = await ErpCatalogSync.SyncAllAsync(db);
            return Results.Ok(result);
        })
        .WithSummary("Mirror every active ERP product into the workshop part catalog (Parts)")
        .WithDescription("کالاهایی که در «تعریف کالا» ثبت می‌شوند منبع حقیقت‌اند؛ این عملیات آن‌ها را در جدول قطعات تعمیرگاه بازتاب می‌دهد تا در درخواست ایستگاه و بقیهٔ بخش‌ها دیده شوند.");

        // پیشنهاد جانشین/کالای سازگار برای کالایی که موجودی کافی ندارد
        // (مثلاً درخواست «بوش پراید» و موجود نبودن آن؛ «بوش چرخ شاهین» به‌عنوان گزینه پیشنهاد می‌شود).
        group.MapGet("/{id:int}/alternatives", async (int id, int? warehouseId, WorkshopDbContext db) =>
        {
            var product = await db.TotallProducts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            if (product is null) return Results.NotFound();
            return Results.Ok(await BuildAlternativesAsync(db, product, warehouseId is > 0 ? warehouseId : null));
        })
        .WithSummary("Substitute / compatible products for an out-of-stock item");

        group.MapDelete("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var product = await db.TotallProducts.FirstOrDefaultAsync(p => p.Id == id);
            if (product is null) return Results.NotFound();
            if (await db.TotallInvDocs.AnyAsync(d => d.Lines.Any(l => l.ProductId == id))
                || await db.TotallInvLedger.AnyAsync(e => e.ProductId == id)
                || await db.TotallInvStocks.AnyAsync(s => s.ProductId == id))
                return Results.Conflict(new { message = "این کالا در گردش یا ماندهٔ انبار استفاده شده و قابل حذف نیست." });
            var values = await db.TotallProductAttributeValues.Where(v => v.ProductId == id).ToListAsync();
            db.TotallProductAttributeValues.RemoveRange(values);
            db.TotallProducts.Remove(product);
            await db.SaveChangesAsync();
            await ErpCatalogSync.DeactivateMirrorAsync(db, id);
            return Results.Ok(new { ok = true });
        });
        return app;
    }

    private static async Task<ProductDto> ToDtoAsync(WorkshopDbContext db, Product p)
    {
        var stock = await db.TotallInvStocks.AsNoTracking().Where(s => s.ProductId == p.Id).ToListAsync();
        var categoryName = p.CategoryId is int cid
            ? await db.TotallProductCategories.AsNoTracking().Where(c => c.Id == cid).Select(c => c.Name).FirstOrDefaultAsync() : p.Category;
        var warehouseName = p.WarehouseId is int wid
            ? await db.TotallWarehouses.AsNoTracking().Where(w => w.Id == wid).Select(w => w.Name).FirstOrDefaultAsync() : null;
        var chain = p.CategoryId is int categoryId ? await CategoryChainAsync(db, categoryId) : new List<int>();
        var savedValues = await db.TotallProductAttributeValues.AsNoTracking().Where(v => v.ProductId == p.Id).ToListAsync();
        var savedAttributeIds = savedValues.Select(v => v.AttributeId).ToArray();
        var (vehicleKeys, substituteDetails) = await ReadCompatibilityAsync(db, p.Id);
        var definitions = await db.TotallProductAttributes.AsNoTracking()
            .Where(a => (a.IsActive && (a.CategoryId == null || chain.Contains(a.CategoryId.Value))) || savedAttributeIds.Contains(a.Id))
            .OrderBy(a => a.SortOrder).ThenBy(a => a.Name).ToListAsync();
        var attrIds = definitions.Select(a => a.Id).ToArray();
        var options = await db.TotallProductAttributeOptions.AsNoTracking().Where(o => attrIds.Contains(o.AttributeId))
            .OrderBy(o => o.SortOrder).ToListAsync();
        var attributes = definitions.Select(a =>
        {
            var v = savedValues.FirstOrDefault(x => x.AttributeId == a.Id);
            return new ProductAttributeValueDto
            {
                AttributeId = a.Id, AttributeName = a.Name, ValueType = a.ValueType, Unit = a.Unit,
                IsRequired = a.IsRequired, OptionId = v?.OptionId, TextValue = v?.TextValue,
                NumberValue = v?.NumberValue, BoolValue = v?.BoolValue, DateValue = v?.DateValue,
                Options = options.Where(o => o.AttributeId == a.Id).Select(o => new ProductAttributeOptionInput { Id = o.Id, Title = o.Title, SortOrder = o.SortOrder }).ToList()
            };
        }).ToList();
        return new ProductDto
        {
            Id = p.Id, Code = p.Code, Name = p.Name, EnName = p.EnName, Unit = p.Unit, SecondUnit = p.SecondUnit,
            UnitFactor = p.UnitFactor, Category = p.Category, CategoryId = p.CategoryId, CategoryName = categoryName,
            Barcode = p.Barcode, Brand = p.Brand, Model = p.Model, PartNumber = p.PartNumber, IsActive = p.IsActive,
            IsService = p.IsService, PurchasePrice = p.PurchasePrice, SalePrice = p.SalePrice, SalePrice2 = p.SalePrice2,
            Valuation = p.Valuation, TaxCode = p.TaxCode, TaxUnitCode = p.TaxUnitCode, IsVatIncluded = p.IsVatIncluded,
            VatRate = p.VatRate, InvoiceVatValue = p.InvoiceVatValue, DutyRate = p.DutyRate, OtherTaxRate = p.OtherTaxRate,
            CustomsCode = p.CustomsCode, CountryOfOrigin = p.CountryOfOrigin, WarehouseId = p.WarehouseId, WarehouseName = warehouseName,
            ReorderPoint = p.ReorderPoint, MaxStock = p.MaxStock, MinOrderQty = p.MinOrderQty, ShelfCode = p.ShelfCode,
            TrackBatch = p.TrackBatch, TrackSerial = p.TrackSerial, TrackExpiry = p.TrackExpiry, ShelfLifeDays = p.ShelfLifeDays,
            Weight = p.Weight, Length = p.Length, Width = p.Width, Height = p.Height, Description = p.Description, Note = p.Note,
            ImageUrl = p.ImageUrl, TotalStock = stock.Sum(s => s.Quantity), StockValue = stock.Sum(s => s.Value),
            AvgCost = stock.Sum(s => s.Quantity) != 0 ? stock.Sum(s => s.Value) / stock.Sum(s => s.Quantity) : 0,
            Attributes = attributes.Select(a => new ProductAttributeValueInput { AttributeId = a.AttributeId, OptionId = a.OptionId,
                TextValue = a.TextValue, NumberValue = a.NumberValue, BoolValue = a.BoolValue, DateValue = a.DateValue }).ToList(),
            AttributeDetails = attributes,
            VehicleKeys = vehicleKeys,
            Substitutes = substituteDetails.Select(x => new ProductSubstituteInput
            {
                SubstituteProductId = x.ProductId, IsEquivalent = x.IsEquivalent, Note = x.Note
            }).ToList(),
            SubstituteDetails = substituteDetails
        };
    }

    /// <summary>کلیدهای خودروی سازگار و جانشین‌های کالا (از هر دو جهت پیوند).</summary>
    private static async Task<(List<string> VehicleKeys, List<ProductSubstituteDto> Substitutes)> ReadCompatibilityAsync(WorkshopDbContext db, int productId)
    {
        var vehicleKeys = await db.TotallProductVehicleFits.AsNoTracking()
            .Where(f => f.ProductId == productId).OrderBy(f => f.CarKey).Select(f => f.CarKey).ToListAsync();
        var links = await db.TotallProductSubstitutes.AsNoTracking()
            .Where(l => l.ProductId == productId || l.SubstituteProductId == productId).ToListAsync();
        if (links.Count == 0) return (vehicleKeys, new List<ProductSubstituteDto>());
        var otherIds = links.Select(l => l.ProductId == productId ? l.SubstituteProductId : l.ProductId).Distinct().ToArray();
        var others = await db.TotallProducts.AsNoTracking().Where(p => otherIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Code, p.Name, p.Brand, p.Unit }).ToListAsync();
        var stockRows = await db.TotallInvStocks.AsNoTracking().Where(s => otherIds.Contains(s.ProductId))
            .Select(s => new { s.ProductId, s.Quantity }).ToListAsync();
        var result = new List<ProductSubstituteDto>();
        foreach (var link in links)
        {
            var otherId = link.ProductId == productId ? link.SubstituteProductId : link.ProductId;
            var other = others.FirstOrDefault(o => o.Id == otherId);
            if (other is null) continue;
            result.Add(new ProductSubstituteDto
            {
                ProductId = other.Id, Code = other.Code, Name = other.Name, Brand = other.Brand,
                Unit = string.IsNullOrWhiteSpace(other.Unit) ? "عدد" : other.Unit,
                Stock = stockRows.Where(x => x.ProductId == otherId).Sum(x => x.Quantity),
                IsEquivalent = link.IsEquivalent, Note = link.Note
            });
        }
        return (vehicleKeys, result.OrderByDescending(s => s.IsEquivalent).ThenByDescending(s => s.Stock).ThenBy(s => s.Name).ToList());
    }

    /// <summary>ذخیرهٔ سازگاری خودروها و پیوندهای جانشینی (جفت‌ها نرمال‌سازی می‌شوند).</summary>
    private static async Task SaveCompatibilityAsync(WorkshopDbContext db, int productId, ProductInput input)
    {
        if (input.VehicleKeys is null && input.Substitutes is null) return;

        var keys = (input.VehicleKeys ?? new()).Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim()).Distinct()
            .Where(k => CarModels.All.Any(c => c.Key == k)).ToList();
        if (input.VehicleKeys is not null)
        {
            var currentFits = await db.TotallProductVehicleFits.Where(f => f.ProductId == productId).ToListAsync();
            db.TotallProductVehicleFits.RemoveRange(currentFits.Where(f => !keys.Contains(f.CarKey)));
            foreach (var key in keys.Where(k => currentFits.All(f => f.CarKey != k)))
                db.TotallProductVehicleFits.Add(new ProductVehicleFit { ProductId = productId, CarKey = key });
        }
        if (input.Substitutes is null)
        {
            await db.SaveChangesAsync();
            return;
        }

        var requested = (input.Substitutes ?? new())
            .Where(s => s.SubstituteProductId > 0 && s.SubstituteProductId != productId)
            .GroupBy(s => s.SubstituteProductId).Select(g => g.First()).ToList();
        var validIds = await db.TotallProducts.Where(p => requested.Select(r => r.SubstituteProductId).Contains(p.Id))
            .Select(p => p.Id).ToListAsync();
        var desired = requested.Where(r => validIds.Contains(r.SubstituteProductId))
            .Select(r => new
            {
                PairA = Math.Min(productId, r.SubstituteProductId),
                PairB = Math.Max(productId, r.SubstituteProductId),
                r.IsEquivalent,
                Note = string.IsNullOrWhiteSpace(r.Note) ? null : r.Note!.Trim()
            })
            .GroupBy(r => new { r.PairA, r.PairB }).Select(g => g.First()).ToList();

        var existing = await db.TotallProductSubstitutes
            .Where(l => l.ProductId == productId || l.SubstituteProductId == productId).ToListAsync();
        db.TotallProductSubstitutes.RemoveRange(existing.Where(l =>
            !desired.Any(d => d.PairA == l.ProductId && d.PairB == l.SubstituteProductId)));
        foreach (var d in desired)
        {
            var link = existing.FirstOrDefault(l => l.ProductId == d.PairA && l.SubstituteProductId == d.PairB);
            if (link is null)
            {
                link = new ProductSubstituteLink { ProductId = d.PairA, SubstituteProductId = d.PairB };
                db.TotallProductSubstitutes.Add(link);
            }
            link.IsEquivalent = d.IsEquivalent;
            link.Note = d.Note;
        }
        await db.SaveChangesAsync();
    }

    /// <summary>کالاهای قابل پیشنهاد به‌جای یک کالا: جانشین‌های تعریف‌شده + کالاهای سازگار با همان خودرو + هم‌بارکد.</summary>
    private static async Task<ProductAlternativesResult> BuildAlternativesAsync(WorkshopDbContext db, Product product, int? warehouseId)
    {
        var result = new ProductAlternativesResult { ProductId = product.Id, ProductName = product.Name };
        var rows = await db.TotallInvStocks.AsNoTracking()
            .Where(s => warehouseId == null || s.WarehouseId == warehouseId)
            .Select(s => new { s.ProductId, s.Quantity }).ToListAsync();
        var stockOf = (int pid) => rows.Where(r => r.ProductId == pid).Sum(r => r.Quantity);
        result.ProductStock = stockOf(product.Id);

        var candidates = new Dictionary<int, ProductAlternativeDto>();
        void Add(int productId, string reason, string? note, bool equivalent, List<string>? shared = null)
        {
            if (productId == product.Id || candidates.ContainsKey(productId)) return;
            candidates[productId] = new ProductAlternativeDto
            {
                ProductId = productId, Reason = reason, Note = note, IsEquivalent = equivalent,
                SharedVehicles = shared ?? new List<string>()
            };
        }

        var myKeys = await db.TotallProductVehicleFits.AsNoTracking().Where(f => f.ProductId == product.Id)
            .Select(f => f.CarKey).ToListAsync();
        var links = await db.TotallProductSubstitutes.AsNoTracking()
            .Where(l => l.ProductId == product.Id || l.SubstituteProductId == product.Id).ToListAsync();
        foreach (var link in links)
            Add(link.ProductId == product.Id ? link.SubstituteProductId : link.ProductId,
                "جانشین تعریف‌شده", link.Note, link.IsEquivalent, myKeys);

        if (myKeys.Count > 0)
        {
            var sameVehicle = await db.TotallProductVehicleFits.AsNoTracking()
                .Where(f => myKeys.Contains(f.CarKey) && f.ProductId != product.Id)
                .Select(f => new { f.ProductId, f.CarKey }).ToListAsync();
            foreach (var group in sameVehicle.GroupBy(x => x.ProductId))
                Add(group.Key, "سازگار با همان خودرو", null, false, group.Select(g => g.CarKey).Distinct().ToList());
        }

        var barcode = product.Barcode?.Trim();
        var partNumber = product.PartNumber?.Trim();
        if (!string.IsNullOrWhiteSpace(barcode) || !string.IsNullOrWhiteSpace(partNumber))
        {
            var sameKey = await db.TotallProducts.AsNoTracking()
                .Where(p => p.Id != product.Id && p.IsActive
                    && ((!string.IsNullOrEmpty(barcode) && p.Barcode == barcode)
                        || (!string.IsNullOrEmpty(partNumber) && p.PartNumber == partNumber)))
                .Select(p => p.Id).ToListAsync();
            foreach (var pid in sameKey) Add(pid, "همان بارکد/پارت‌نامبر", null, true, myKeys);
        }

        if (candidates.Count == 0) return result;
        var ids = candidates.Keys.ToArray();
        // اشتراک واقعی خودروها: کلیدهایی که هم کالای مبنا و هم کالای پیشنهادی با آن‌ها سازگارند.
        var candidateFits = await db.TotallProductVehicleFits.AsNoTracking()
            .Where(f => ids.Contains(f.ProductId)).Select(f => new { f.ProductId, f.CarKey }).ToListAsync();
        foreach (var candidate in candidates.Values)
            candidate.SharedVehicles = candidateFits.Where(f => f.ProductId == candidate.ProductId)
                .Select(f => f.CarKey).Where(myKeys.Contains).Distinct().ToList();
        var infos = await db.TotallProducts.AsNoTracking().Where(p => ids.Contains(p.Id) && p.IsActive)
            .Select(p => new { p.Id, p.Code, p.Name, p.Brand, p.Unit }).ToListAsync();
        result.Items = candidates.Values
            .Join(infos, c => c.ProductId, i => i.Id, (c, i) =>
            {
                c.Code = i.Code; c.Name = i.Name; c.Brand = i.Brand;
                c.Unit = string.IsNullOrWhiteSpace(i.Unit) ? "عدد" : i.Unit;
                c.Stock = stockOf(i.Id);
                return c;
            })
            .OrderByDescending(c => c.Stock > 0)
            .ThenByDescending(c => c.IsEquivalent)
            .ThenByDescending(c => c.Stock)
            .ThenBy(c => c.Name)
            .Take(20)
            .ToList();
        return result;
    }

    private static async Task<string?> ValidateAttributesAsync(WorkshopDbContext db, int productId, int? categoryId, List<ProductAttributeValueInput> incoming)
    {
        if (incoming.Select(v => v.AttributeId).Distinct().Count() != incoming.Count) return "یک ویژگی بیش از یک‌بار ارسال شده است.";
        var chain = categoryId is > 0 ? await CategoryChainAsync(db, categoryId.Value) : new List<int>();
        var activeApplicable = await db.TotallProductAttributes.Where(a => a.IsActive && (a.CategoryId == null || chain.Contains(a.CategoryId.Value))).ToListAsync();
        var existingIds = productId > 0
            ? await db.TotallProductAttributeValues.Where(v => v.ProductId == productId).Select(v => v.AttributeId).ToArrayAsync()
            : Array.Empty<int>();
        var historical = existingIds.Length == 0 ? new List<ProductAttributeDef>()
            : await db.TotallProductAttributes.Where(a => existingIds.Contains(a.Id)).ToListAsync();
        var definitions = activeApplicable.Concat(historical).DistinctBy(a => a.Id).ToList();
        var byId = definitions.ToDictionary(a => a.Id);
        foreach (var value in incoming)
        {
            if (!byId.TryGetValue(value.AttributeId, out var def)) return "ویژگی ارسال‌شده برای گروه کالای انتخابی معتبر نیست.";
            var hasValue = value.OptionId is > 0 || !string.IsNullOrWhiteSpace(value.TextValue) || value.NumberValue.HasValue || value.BoolValue.HasValue || value.DateValue.HasValue;
            if (def.IsRequired && !hasValue) return $"مقدار ویژگی «{def.Name}» الزامی است.";
            var otherTypeSet = def.ValueType switch
            {
                AttributeValueType.Text => value.NumberValue.HasValue || value.BoolValue.HasValue || value.DateValue.HasValue || value.OptionId.HasValue,
                AttributeValueType.Number => !string.IsNullOrWhiteSpace(value.TextValue) || value.BoolValue.HasValue || value.DateValue.HasValue || value.OptionId.HasValue,
                AttributeValueType.Boolean => !string.IsNullOrWhiteSpace(value.TextValue) || value.NumberValue.HasValue || value.DateValue.HasValue || value.OptionId.HasValue,
                AttributeValueType.Date => !string.IsNullOrWhiteSpace(value.TextValue) || value.NumberValue.HasValue || value.BoolValue.HasValue || value.OptionId.HasValue,
                AttributeValueType.List => !string.IsNullOrWhiteSpace(value.TextValue) || value.NumberValue.HasValue || value.BoolValue.HasValue || value.DateValue.HasValue,
                _ => true
            };
            if (otherTypeSet) return $"نوع مقدار ویژگی «{def.Name}» با مقدار واردشده سازگار نیست.";
            if (def.ValueType == AttributeValueType.List && value.OptionId is int optionId && optionId > 0
                && !await db.TotallProductAttributeOptions.AnyAsync(o => o.Id == optionId && o.AttributeId == def.Id))
                return $"گزینهٔ انتخابی برای ویژگی «{def.Name}» معتبر نیست.";
        }
        foreach (var required in activeApplicable.Where(a => a.IsRequired))
        {
            var value = incoming.FirstOrDefault(v => v.AttributeId == required.Id);
            if (value is null || !(value.OptionId is > 0 || !string.IsNullOrWhiteSpace(value.TextValue)
                || value.NumberValue.HasValue || value.BoolValue.HasValue || value.DateValue.HasValue))
                return $"مقدار ویژگی «{required.Name}» الزامی است.";
        }
        return null;
    }

    internal static async Task<string> GenerateProductCodeAsync(WorkshopDbContext db, int? categoryId, WarehousingSettings settings)
    {
        var delimiter = settings.CodeDelimiter ?? "";
        var prefix = "";
        if (categoryId is > 0)
        {
            var categories = await db.TotallProductCategories.AsNoTracking().ToListAsync();
            var map = categories.ToDictionary(c => c.Id);
            var chain = new List<ProductCategory>();
            var current = categoryId;
            var seen = new HashSet<int>();
            while (current is > 0 && seen.Add(current.Value) && map.TryGetValue(current.Value, out var category) && chain.Count < 100)
            {
                chain.Add(category); current = category.ParentId;
            }
            chain.Reverse();
            prefix = string.Join(delimiter, chain.Select(c => string.IsNullOrWhiteSpace(c.Code)
                ? c.Id.ToString().PadLeft(Math.Max(1, settings.CategoryCodeLength), '0') : c.Code.Trim()));
        }
        var products = await db.TotallProducts.AsNoTracking().Select(p => p.Code).ToListAsync();
        var max = 0;
        foreach (var existing in products)
        {
            if (string.IsNullOrWhiteSpace(existing)) continue;
            var tail = existing.Trim();
            if (!string.IsNullOrEmpty(prefix))
            {
                if (!tail.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                tail = tail[prefix.Length..];
                if (!string.IsNullOrEmpty(delimiter) && tail.StartsWith(delimiter, StringComparison.Ordinal)) tail = tail[delimiter.Length..];
            }
            else if (categoryId is > 0) continue;
            var digits = new string(tail.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var n) && n > max) max = n;
        }
        var serial = (max + 1).ToString().PadLeft(Math.Clamp(settings.ProductCodeLength, 1, 10), '0');
        return string.IsNullOrEmpty(prefix) ? serial : string.IsNullOrEmpty(delimiter) ? prefix + serial : prefix + delimiter + serial;
    }

    private static async Task<List<int>> CategorySubtreeIdsAsync(WorkshopDbContext db, int categoryId)
    {
        var all = await db.TotallProductCategories.AsNoTracking().Select(c => new { c.Id, c.ParentId }).ToListAsync();
        var result = new HashSet<int> { categoryId };
        bool added;
        do
        {
            added = false;
            foreach (var item in all)
                if (item.ParentId is int parent && result.Contains(parent) && result.Add(item.Id)) added = true;
        } while (added);
        return result.ToList();
    }

    private static async Task<List<int>> CategoryChainAsync(WorkshopDbContext db, int categoryId)
    {
        var parents = await db.TotallProductCategories.AsNoTracking().Select(c => new { c.Id, c.ParentId })
            .ToDictionaryAsync(c => c.Id, c => c.ParentId);
        var chain = new List<int>(); var current = (int?)categoryId;
        while (current is > 0 && chain.Count < 100 && !chain.Contains(current.Value))
        {
            chain.Add(current.Value);
            current = parents.TryGetValue(current.Value, out var parent) ? parent : null;
        }
        return chain;
    }

    private static string? Clean(string? value, int maxLength)
    {
        var clean = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return clean is not null && clean.Length > maxLength ? clean[..maxLength] : clean;
    }
}
