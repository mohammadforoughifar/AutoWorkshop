using System.Data;
using System.Globalization;
using System.Text.Json;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

public static class TotallInventoryDocumentEndpoints
{
    public static IEndpointRouteBuilder MapTotallInventoryDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        var types = app.MapGroup("/api/totall-inventory/document-types").WithTags("Totall Inventory · document types");
        types.MapGet("/", async (bool? activeOnly, StockNature? nature, WorkshopDbContext db) =>
        {
            var q = db.TotallInvDocTypes.AsNoTracking();
            if (activeOnly == true) q = q.Where(t => t.IsActive);
            if (nature.HasValue) q = q.Where(t => t.Nature == nature.Value);
            var rows = await q.OrderBy(t => t.Nature).ThenBy(t => t.SortOrder).ThenBy(t => t.Name).ToListAsync();
            var ids = rows.Select(t => t.Id).ToArray();
            var counts = await db.TotallInvDocs.AsNoTracking().Where(d => ids.Contains(d.DocTypeId))
                .GroupBy(d => d.DocTypeId).Select(g => new { Id = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Count);
            return Results.Ok(rows.Select(t => ToTypeDto(t, counts.GetValueOrDefault(t.Id))).ToList());
        });

        types.MapPost("/", async (InvDocTypeInput input, WorkshopDbContext db) =>
        {
            var code = (input.Code ?? "").Trim();
            var name = (input.Name ?? "").Trim();
            if (code.Length == 0) return Results.BadRequest(new { message = "کد نوع سند الزامی است." });
            if (name.Length == 0) return Results.BadRequest(new { message = "نام نوع سند الزامی است." });
            if (!Enum.IsDefined(input.Nature)) return Results.BadRequest(new { message = "ماهیت سند معتبر نیست." });
            if (await db.TotallInvDocTypes.AnyAsync(t => t.Code == code && t.Id != input.Id))
                return Results.Conflict(new { message = $"کد «{code}» برای نوع سند دیگری ثبت شده است." });
            if (input.Id > 0 && !await db.TotallInvDocTypes.AnyAsync(t => t.Id == input.Id)) return Results.NotFound();
            if (input.Id > 0)
            {
                var current = await db.TotallInvDocTypes.FirstAsync(t => t.Id == input.Id);
                if (current.Nature != input.Nature && await db.TotallInvDocs.AnyAsync(d => d.DocTypeId == current.Id && d.Status == InvDocStatus.Confirmed))
                    return Results.Conflict(new { message = "برای این نوع سند سند قطعی ثبت شده؛ تغییر ماهیت مجاز نیست." });
            }
            var entity = input.Id == 0 ? new InvDocType() : await db.TotallInvDocTypes.FirstAsync(t => t.Id == input.Id);
            if (input.Id == 0) db.TotallInvDocTypes.Add(entity);
            entity.Code = code; entity.Name = name; entity.Nature = input.Nature;
            entity.IsTransfer = input.Nature == StockNature.Neutral && input.IsTransfer;
            entity.RequiresParty = input.RequiresParty; entity.RequiresPrice = input.RequiresPrice;
            entity.NumberPrefix = Clean(input.NumberPrefix, 10) ?? code;
            entity.Color = Clean(input.Color, 30); entity.Icon = Clean(input.Icon, 50);
            entity.IsSystem = input.IsSystem; entity.IsActive = input.IsActive; entity.SortOrder = input.SortOrder;
            entity.Description = Clean(input.Description, 2000);
            await db.SaveChangesAsync();
            return Results.Ok(ToTypeDto(entity, await db.TotallInvDocs.CountAsync(d => d.DocTypeId == entity.Id)));
        });

        types.MapDelete("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var type = await db.TotallInvDocTypes.FirstOrDefaultAsync(t => t.Id == id);
            if (type is null) return Results.NotFound();
            if (type.IsSystem) return Results.Conflict(new { message = "نوع سند سیستمی حذف نمی‌شود؛ آن را غیرفعال کنید." });
            if (await db.TotallInvDocs.AnyAsync(d => d.DocTypeId == id))
                return Results.Conflict(new { message = "برای این نوع سند، سند ثبت شده و حذف آن مجاز نیست." });
            db.TotallInvDocTypes.Remove(type);
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });

        var docs = app.MapGroup("/api/totall-inventory/documents").WithTags("Totall Inventory · documents");
        docs.MapGet("/", async (StockNature? nature, int? docTypeId, int? warehouseId, InvDocStatus? status,
            string? search, DateTime? from, DateTime? to, int? page, int? pageSize, WorkshopDbContext db) =>
        {
            if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
                return Results.BadRequest(new { message = "تاریخ شروع نباید بعد از تاریخ پایان باشد." });
            var q = db.TotallInvDocs.AsNoTracking().AsQueryable();
            if (docTypeId is > 0) q = q.Where(d => d.DocTypeId == docTypeId);
            else if (nature.HasValue)
            {
                var typeIds = await db.TotallInvDocTypes.AsNoTracking().Where(t => t.Nature == nature.Value).Select(t => t.Id).ToListAsync();
                q = q.Where(d => typeIds.Contains(d.DocTypeId));
            }
            if (warehouseId is > 0) q = q.Where(d => d.WarehouseId == warehouseId || d.CounterWarehouseId == warehouseId);
            if (status.HasValue) q = q.Where(d => d.Status == status.Value);
            if (from.HasValue) q = q.Where(d => d.Date >= from.Value.Date);
            if (to.HasValue) q = q.Where(d => d.Date < to.Value.Date.AddDays(1));
            if (!string.IsNullOrWhiteSpace(search))
            {
                var text = search.Trim();
                q = q.Where(d => d.Number.Contains(text) || (d.RefNumber != null && d.RefNumber.Contains(text))
                    || (d.Description != null && d.Description.Contains(text)));
            }
            var pageNo = Math.Max(1, page ?? 1); var size = Math.Clamp(pageSize is > 0 ? pageSize.Value : 15, 1, 200);
            var total = await q.CountAsync();
            var list = await q.OrderByDescending(d => d.Date).ThenByDescending(d => d.Id)
                .Skip((pageNo - 1) * size).Take(size).ToListAsync();
            var items = new List<InvDocDto>();
            foreach (var doc in list) items.Add(await ToDocDtoAsync(db, doc, includeLines: false));
            return Results.Ok(new InvDocPageResult { Items = items, TotalCount = total, Page = pageNo, PageSize = size });
        });

        docs.MapGet("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var doc = await db.TotallInvDocs.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
            return doc is null ? Results.NotFound() : Results.Ok(await ToDocDtoAsync(db, doc, includeLines: true));
        });

        docs.MapPost("/", async (InvDocInput input, HttpContext context, WorkshopDbContext db) =>
        {
            input.Lines ??= new();
            var type = await db.TotallInvDocTypes.FirstOrDefaultAsync(t => t.Id == input.DocTypeId);
            if (type is null) return Results.BadRequest(new { message = "نوع سند را انتخاب کنید." });
            if (!type.IsActive) return Results.BadRequest(new { message = "این نوع سند غیرفعال است." });
            if (!await db.TotallWarehouses.AnyAsync(w => w.Id == input.WarehouseId))
                return Results.BadRequest(new { message = "انبار را انتخاب کنید." });
            if (type.IsTransfer)
            {
                if (input.CounterWarehouseId is not > 0) return Results.BadRequest(new { message = "برای انتقال، انبار مقصد را انتخاب کنید." });
                if (input.CounterWarehouseId == input.WarehouseId) return Results.BadRequest(new { message = "انبار مبدأ و مقصد نمی‌توانند یکی باشند." });
                if (!await db.TotallWarehouses.AnyAsync(w => w.Id == input.CounterWarehouseId)) return Results.BadRequest(new { message = "انبار مقصد پیدا نشد." });
            }
            if (type.RequiresParty && input.PartyId is not > 0)
                return Results.BadRequest(new { message = "طرف حساب برای این نوع سند الزامی است." });
            if (input.PartyId is > 0 && !await db.TotallParties.AnyAsync(p => p.Id == input.PartyId && p.IsActive))
                return Results.BadRequest(new { message = "طرف حساب انتخاب‌شده فعال نیست یا پیدا نشد." });
            var lines = input.Lines.Where(l => l.ProductId > 0 && l.Quantity != 0).ToList();
            if (lines.Count == 0) return Results.BadRequest(new { message = "حداقل یک سطر کالا وارد کنید." });
            if (lines.Any(l => l.Quantity <= 0)) return Results.BadRequest(new { message = "مقدار هر سطر باید بیشتر از صفر باشد." });
            if (type.RequiresPrice && lines.Any(l => l.UnitPrice <= 0)) return Results.BadRequest(new { message = "برای این نوع سند، مبلغ واحد همهٔ سطرها الزامی است." });
            var productIds = lines.Select(l => l.ProductId).Distinct().ToArray();
            var products = await db.TotallProducts.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
            if (products.Count != productIds.Length) return Results.BadRequest(new { message = "یکی از کالاهای سند پیدا نشد." });
            if (products.Values.Any(p => p.IsService)) return Results.BadRequest(new { message = "خدمت را نمی‌توان به سند موجودی افزود." });
            var linkedRequestIds = lines.Where(l => l.PartRequestId.HasValue).Select(l => l.PartRequestId!.Value).Distinct().ToArray();
            if (linkedRequestIds.Length > 0)
            {
                if (type.Nature != StockNature.Decrease || type.IsTransfer)
                    return Results.BadRequest(new { message = "پیوند درخواست تعمیرگاه فقط برای سند حوالهٔ خروج مجاز است." });
                if (await db.TotallInvDocLines.AnyAsync(l => l.PartRequestId.HasValue && linkedRequestIds.Contains(l.PartRequestId.Value) && (input.Id == 0 || l.DocId != input.Id)))
                    return Results.Conflict(new { message = "این درخواست قبلاً به حوالهٔ توتال دیگری پیوند خورده است." });
                var linkedRequests = await db.PartRequests.Include(r => r.Part).Where(r => linkedRequestIds.Contains(r.Id)).ToListAsync();
                if (linkedRequests.Count != linkedRequestIds.Length)
                    return Results.BadRequest(new { message = "یکی از درخواست‌های پیوندشده پیدا نشد." });
                foreach (var line in lines.Where(l => l.PartRequestId.HasValue))
                {
                    var request = linkedRequests.First(r => r.Id == line.PartRequestId!.Value);
                    var product = products[line.ProductId];
                    static string? Key(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();
                    var matches = (Key(request.Part?.Code) is string code && code == Key(product.Code))
                        || (Key(request.Part?.Barcode) is string barcode && barcode == Key(product.Barcode));
                    if (!matches) return Results.BadRequest(new { message = "کالای سطر سند با کالای درخواست پیوندشده یکی نیست." });
                }
            }
            if (lines.Any(l => l.DiscountInput < 0 || l.Discount < 0)) return Results.BadRequest(new { message = "تخفیف نمی‌تواند منفی باشد." });
            if (lines.Any(l => l.VatRate < 0 || l.VatRate > 100)) return Results.BadRequest(new { message = "نرخ مالیات هر سطر باید بین صفر تا صد باشد." });
            if (input.Date == default) input.Date = DateTime.Today;

            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            InvDoc entity;
            if (input.Id == 0)
            {
                entity = new InvDoc
                {
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = context.Request.Headers["X-Acting-User"].FirstOrDefault() ?? "",
                    Number = await NextNumberAsync(db, type)
                };
                db.TotallInvDocs.Add(entity);
            }
            else
            {
                entity = await db.TotallInvDocs.Include(d => d.Lines).FirstOrDefaultAsync(d => d.Id == input.Id) ?? null!;
                if (entity is null) return Results.NotFound();
                if (entity.Status != InvDocStatus.Draft) return Results.Conflict(new { message = "فقط پیش‌نویس قابل ویرایش است." });
                if (input.Number is not null && input.Number != entity.Number)
                    return Results.BadRequest(new { message = "شماره سند پس از ایجاد قابل تغییر نیست." });
            }
            entity.DocTypeId = type.Id; entity.WarehouseId = input.WarehouseId;
            entity.CounterWarehouseId = type.IsTransfer ? input.CounterWarehouseId : null;
            entity.PartyId = input.PartyId is > 0 ? input.PartyId : null;
            entity.Date = input.Date; entity.RefNumber = Clean(input.RefNumber, 50);
            entity.Description = Clean(input.Description, 2000);
            var oldLines = entity.Lines.ToList();
            foreach (var old in oldLines.Where(o => lines.All(l => l.Id != o.Id))) db.TotallInvDocLines.Remove(old);
            var rowNo = 1;
            foreach (var line in lines)
            {
                var row = line.Id > 0 ? oldLines.FirstOrDefault(x => x.Id == line.Id) : null;
                if (line.Id > 0 && row is null) return Results.BadRequest(new { message = "یکی از سطرها به این سند تعلق ندارد." });
                if (row is null) { row = new InvDocLine { Doc = entity }; entity.Lines.Add(row); }
                var gross = line.Quantity * line.UnitPrice;
                var discount = DiscountFor(line, gross);
                row.RowNo = rowNo++; row.ProductId = line.ProductId; row.PartRequestId = line.PartRequestId; row.Quantity = line.Quantity;
                row.UnitPrice = line.UnitPrice; row.Discount = discount;
                row.IsVatIncluded = line.IsVatIncluded; row.VatRate = line.VatRate;
                row.VatAmount = line.IsVatIncluded && line.VatRate > 0 ? Math.Round(Math.Max(0, gross - discount) * line.VatRate / 100m, 0) : 0m;
                row.BatchNo = Clean(line.BatchNo, 50);
                row.SerialNo = Clean(line.SerialNo, 80); row.ExpiryDate = line.ExpiryDate; row.Description = Clean(line.Description, 300);
                row.AttributeValuesJson = line.Attributes is not { Count: > 0 } ? null : JsonSerializer.Serialize(line.Attributes);
            }
            entity.TotalQuantity = lines.Sum(l => l.Quantity);
            entity.TotalValue = lines.Sum(l =>
            {
                var gross = l.Quantity * l.UnitPrice;
                var net = Math.Max(0, gross - DiscountFor(l, gross));
                var vat = l.IsVatIncluded && l.VatRate > 0 ? Math.Round(net * l.VatRate / 100m, 0) : 0m;
                return net + vat;
            });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            var saved = await db.TotallInvDocs.AsNoTracking().FirstAsync(d => d.Id == entity.Id);
            return Results.Ok(await ToDocDtoAsync(db, saved, includeLines: true));
        });

        docs.MapPost("/{id:int}/confirm", async (int id, HttpContext context, TotallInventoryDocumentOperations operations, WorkshopDbContext db) =>
        {
            try
            {
                var doc = await operations.ConfirmAsync(id, context.Request.Headers["X-Acting-User"].FirstOrDefault());
                return Results.Ok(await ToDocDtoAsync(db, doc, includeLines: true));
            }
            catch (InvalidOperationException ex) { return Results.Conflict(new { message = ex.Message }); }
        });
        docs.MapPost("/{id:int}/unconfirm", async (int id, TotallInventoryDocumentOperations operations, WorkshopDbContext db) =>
        {
            try { var doc = await operations.UnconfirmAsync(id); return Results.Ok(await ToDocDtoAsync(db, doc, includeLines: true)); }
            catch (InvalidOperationException ex) { return Results.Conflict(new { message = ex.Message }); }
        });
        docs.MapPost("/{id:int}/cancel", async (int id, TotallInventoryDocumentOperations operations, WorkshopDbContext db) =>
        {
            try { var doc = await operations.CancelAsync(id); return Results.Ok(await ToDocDtoAsync(db, doc, includeLines: true)); }
            catch (InvalidOperationException ex) { return Results.Conflict(new { message = ex.Message }); }
        });
        docs.MapDelete("/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var doc = await db.TotallInvDocs.Include(d => d.Lines).FirstOrDefaultAsync(d => d.Id == id);
            if (doc is null) return Results.NotFound();
            if (doc.Status != InvDocStatus.Draft) return Results.Conflict(new { message = "فقط پیش‌نویس قابل حذف است." });
            db.TotallInvDocLines.RemoveRange(doc.Lines);
            db.TotallInvDocs.Remove(doc);
            await db.SaveChangesAsync();
            return Results.Ok(new { ok = true });
        });
        return app;
    }

    private static InvDocTypeDto ToTypeDto(InvDocType t, int count) => new()
    {
        Id = t.Id, Code = t.Code, Name = t.Name, Nature = t.Nature, IsTransfer = t.IsTransfer,
        RequiresParty = t.RequiresParty, RequiresPrice = t.RequiresPrice, NumberPrefix = t.NumberPrefix,
        Color = t.Color, Icon = t.Icon, IsSystem = t.IsSystem, IsActive = t.IsActive, SortOrder = t.SortOrder,
        Description = t.Description, DocCount = count
    };

    private static async Task<InvDocDto> ToDocDtoAsync(WorkshopDbContext db, InvDoc doc, bool includeLines)
    {
        var type = await db.TotallInvDocTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == doc.DocTypeId);
        var warehouse = await db.TotallWarehouses.AsNoTracking().Where(w => w.Id == doc.WarehouseId).Select(w => w.Name).FirstOrDefaultAsync();
        var counter = doc.CounterWarehouseId is int counterId
            ? await db.TotallWarehouses.AsNoTracking().Where(w => w.Id == counterId).Select(w => w.Name).FirstOrDefaultAsync() : null;
        var party = doc.PartyId is int partyId
            ? await db.TotallParties.AsNoTracking().Where(p => p.Id == partyId).Select(p => p.Name).FirstOrDefaultAsync() : null;
        var result = new InvDocDto
        {
            Id = doc.Id, Number = doc.Number, DocTypeId = doc.DocTypeId, DocTypeName = type?.Name ?? "—",
            DocTypeColor = type?.Color, DocTypeIcon = type?.Icon, Nature = type?.Nature ?? StockNature.Increase,
            IsTransfer = type?.IsTransfer ?? false, WarehouseId = doc.WarehouseId, WarehouseName = warehouse,
            CounterWarehouseId = doc.CounterWarehouseId, CounterWarehouseName = counter, PartyId = doc.PartyId, PartyName = party,
            Date = doc.Date, RefNumber = doc.RefNumber, Description = doc.Description, Status = doc.Status,
            TotalQuantity = doc.TotalQuantity, TotalValue = doc.TotalValue, CreatedBy = doc.CreatedBy,
            CreatedAt = doc.CreatedAt, ConfirmedBy = doc.ConfirmedBy, ConfirmedAt = doc.ConfirmedAt
        };
        if (!includeLines) result.LineCount = await db.TotallInvDocLines.CountAsync(l => l.DocId == doc.Id);
        if (includeLines)
        {
            var lines = await db.TotallInvDocLines.AsNoTracking().Where(l => l.DocId == doc.Id)
                .OrderBy(l => l.RowNo).ThenBy(l => l.Id).ToListAsync();
            var ids = lines.Select(l => l.ProductId).Distinct().ToArray();
            var products = await db.TotallProducts.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
            var stocks = await db.TotallInvStocks.AsNoTracking().Where(s => ids.Contains(s.ProductId) && s.WarehouseId == doc.WarehouseId)
                .ToDictionaryAsync(s => s.ProductId, s => s.Quantity);
            result.Lines = lines.Select(l =>
            {
                products.TryGetValue(l.ProductId, out var p);
                return new InvDocLineDto
                {
                    Id = l.Id, RowNo = l.RowNo, ProductId = l.ProductId, PartRequestId = l.PartRequestId, ProductCode = p?.Code ?? "",
                    ProductName = p?.Name ?? "—", Unit = p?.Unit ?? "", Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice, Discount = l.Discount, IsVatIncluded = l.IsVatIncluded, VatRate = l.VatRate, VatAmount = l.VatAmount,
                    BatchNo = l.BatchNo, SerialNo = l.SerialNo, ExpiryDate = l.ExpiryDate, Description = l.Description,
                    Attributes = string.IsNullOrWhiteSpace(l.AttributeValuesJson) ? new() : JsonSerializer.Deserialize<List<ProductAttributeValueInput>>(l.AttributeValuesJson) ?? new(),
                    OutCost = l.OutCost ?? 0, CurrentStock = stocks.GetValueOrDefault(l.ProductId)
                };
            }).ToList();
            result.LineCount = result.Lines.Count;
        }
        return result;
    }

    private static async Task<string> NextNumberAsync(WorkshopDbContext db, InvDocType type)
    {
        var prefix = string.IsNullOrWhiteSpace(type.NumberPrefix) ? type.Code : type.NumberPrefix!;
        var year = new PersianCalendar().GetYear(DateTime.Today) % 100;
        var head = $"{prefix}-{year:00}-";
        var values = await db.TotallInvDocs.Where(d => d.Number.StartsWith(head)).Select(d => d.Number).ToListAsync();
        var max = 0;
        foreach (var value in values)
            if (value.Length > head.Length && int.TryParse(value[head.Length..], out var n) && n > max) max = n;
        return $"{head}{max + 1:0000}";
    }

    private static decimal DiscountFor(InvDocLineInput line, decimal gross) => line.DiscountInput > 0
        ? line.DiscountInput <= 100 ? Math.Round(gross * line.DiscountInput / 100m, 2) : Math.Min(gross, line.DiscountInput)
        : Math.Min(gross, line.Discount);

    private static string? Clean(string? value, int maxLength)
    {
        var clean = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return clean is not null && clean.Length > maxLength ? clean[..maxLength] : clean;
    }
}
