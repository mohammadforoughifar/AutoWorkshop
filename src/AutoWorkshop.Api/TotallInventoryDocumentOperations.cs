using System.Data;
using System.Globalization;
using AutoWorkshop.Domain;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Db = AutoWorkshop.Domain.TotallInventory;

namespace AutoWorkshop.Api;

/// <summary>Posting, reversal and ledger rebuilding for the isolated Totall inventory book.</summary>
public sealed class TotallInventoryDocumentOperations(WorkshopDbContext db)
{
    public async Task<WarehousingSettingsDto> SaveSettingsAsync(WarehousingSettingsInput input)
    {
        if (input.CostingMethod is not ("Average" or "FIFO" or "LIFO")) throw new InvalidOperationException("روش قیمت‌گذاری باید Average، FIFO یا LIFO باشد.");
        if (input.DefaultVatRate is < 0 or > 100 || input.DefaultDutyRate is < 0 or > 100) throw new InvalidOperationException("نرخ مالیات و عوارض باید بین صفر تا صد باشد.");
        if (input.CategoryCodeLength is < 1 or > 6 || input.ProductCodeLength is < 1 or > 10) throw new InvalidOperationException("طول کد گروه/کالا خارج از محدودهٔ مجاز است.");
        if (input.CodeDelimiter?.Length > 10) throw new InvalidOperationException("جداکنندهٔ کد حداکثر ۱۰ نویسه است.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var settings = await db.TotallWarehousingSettings.FirstOrDefaultAsync();
            if (settings is null) { settings = new WarehousingSettings(); db.TotallWarehousingSettings.Add(settings); }
            settings.CostingMethod = input.CostingMethod;
            settings.AllowNegativeStock = input.AllowNegativeStock;
            settings.DefaultVatRate = input.DefaultVatRate;
            settings.DefaultDutyRate = input.DefaultDutyRate;
            settings.CategoryCodeLength = input.CategoryCodeLength;
            settings.ProductCodeLength = input.ProductCodeLength;
            settings.AutoCodeFromCategory = input.AutoCodeFromCategory;
            settings.CodeDelimiter = input.CodeDelimiter?.Trim() ?? "";
            await db.SaveChangesAsync();
            var docs = await db.TotallInvDocs.Include(d => d.Lines).Where(d => d.Status == InvDocStatus.Confirmed).ToListAsync();
            var pairs = new List<(int ProductId, int WarehouseId)>();
            foreach (var doc in docs)
                foreach (var productId in doc.Lines.Select(l => l.ProductId).Distinct())
                {
                    pairs.Add((productId, doc.WarehouseId));
                    if (doc.CounterWarehouseId is > 0) pairs.Add((productId, doc.CounterWarehouseId.Value));
                }
            if (pairs.Count > 0) await RebuildManyAsync(pairs);
            await tx.CommitAsync();
            return new WarehousingSettingsDto
            {
                Id=settings.Id, CostingMethod=settings.CostingMethod, AllowNegativeStock=settings.AllowNegativeStock,
                DefaultVatRate=settings.DefaultVatRate, DefaultDutyRate=settings.DefaultDutyRate,
                CategoryCodeLength=settings.CategoryCodeLength, ProductCodeLength=settings.ProductCodeLength,
                AutoCodeFromCategory=settings.AutoCodeFromCategory, CodeDelimiter=settings.CodeDelimiter
            };
        }
        catch
        {
            await tx.RollbackAsync(); db.ChangeTracker.Clear(); throw;
        }
    }

    public async Task<InvDoc> ConfirmAsync(int id, string? user)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var doc = await db.TotallInvDocs.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id)
                ?? throw new InvalidOperationException("سند یافت نشد.");
            await ConfirmWithinTransactionAsync(doc, user);
            await tx.CommitAsync();
            return doc;
        }
        catch
        {
            await tx.RollbackAsync();
            db.ChangeTracker.Clear();
            throw;
        }
    }

    /// <summary>Creates and confirms a Totall issue voucher atomically with the workshop request status.</summary>
    public async Task<InvDoc> DeliverPartRequestAsync(int requestId, PartRequestDeliveryInput input, string? user)
    {
        input.SerialNumbers ??= new();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var request = await db.PartRequests.Include(r => r.Part)
                .Include(r => r.WorkOrder!).ThenInclude(w => w.Reception!).ThenInclude(r => r.Vehicle)
                .FirstOrDefaultAsync(r => r.Id == requestId)
                ?? throw new InvalidOperationException("درخواست قطعه پیدا نشد.");
            if (request.Status == PartRequestStatus.Delivered)
            {
                var priorLine = await db.TotallInvDocLines.Include(l => l.Doc)
                    .Where(l => l.PartRequestId == requestId).OrderBy(l => l.Id).FirstOrDefaultAsync();
                if (priorLine?.Doc is not null) { await tx.CommitAsync(); return priorLine.Doc; }
            }
            if (request.Status != PartRequestStatus.Approved)
                throw new InvalidOperationException("فقط درخواست تأییدشده قابل تحویل است.");

            var prior = await db.TotallInvDocLines.Include(l => l.Doc)
                .Where(l => l.PartRequestId == requestId).OrderBy(l => l.Id).FirstOrDefaultAsync();
            if (prior is not null)
                throw new InvalidOperationException($"برای این درخواست قبلاً حوالهٔ {prior.Doc?.Number ?? "پیش‌نویس"} ساخته شده است؛ از ثبت دوباره جلوگیری شد.");

            var part = request.Part ?? throw new InvalidOperationException("کالای درخواست پیدا نشد.");
            static string? Key(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();
            var partCode = Key(part.Code);
            var partBarcode = Key(part.Barcode);
            var products = await db.TotallProducts.AsNoTracking().Where(p => p.IsActive && !p.IsService).ToListAsync();
            // اگر قطعه پیوند پایدار به کالای ERP دارد (کالا از «تعریف کالا» آمده)، همان مبنا است
            // و جست‌وجوی کد/بارکد و بررسی ابهام لازم نیست.
            var linkedProduct = part.TotallProductId is int linkedId ? products.FirstOrDefault(p => p.Id == linkedId) : null;
            var mapped = linkedProduct is not null
                ? new List<Product> { linkedProduct }
                : products.Where(p => (partCode is not null && Key(p.Code) == partCode)
                    || (partBarcode is not null && Key(p.Barcode) == partBarcode)).DistinctBy(p => p.Id).ToList();
            if (mapped.Count == 0)
                throw new InvalidOperationException($"کالای «{part.Name}» هنوز به کالای متناظر در کاتالوگ توتال وصل نشده است؛ کد/بارکد را تطبیق دهید.");
            if (mapped.Count > 1)
                throw new InvalidOperationException($"تطبیق کالای «{part.Name}» در توتال مبهم است؛ چند کالای هم‌کد/هم‌بارکد پیدا شد.");
            var product = mapped[0];

            if (linkedProduct is null)
            {
                var productKeys = new[] { Key(product.Code), Key(product.Barcode) }.Where(k => k is not null).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var otherParts = await db.Parts.AsNoTracking().Where(p => p.Id != part.Id).ToListAsync();
                if (otherParts.Any(p => new[] { Key(p.Code), Key(p.Barcode) }.Any(k => k is not null && productKeys.Contains(k))))
                    throw new InvalidOperationException($"کالای توتال «{product.Name}» با بیش از یک کالای تعمیرگاه هم‌کد/هم‌بارکد است؛ اتصال باید یکتا شود.");
            }
            if (!string.Equals(Key(part.Unit), Key(product.Unit), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"واحد کالای تعمیرگاه ({part.Unit}) با واحد توتال ({product.Unit}) برابر نیست؛ قبل از حواله، واحدها را یکسان کنید.");
            if (part.TrackBatch != product.TrackBatch || part.TrackSerial != product.TrackSerial || part.TrackExpiry != product.TrackExpiry)
                throw new InvalidOperationException("تنظیمات رهگیری بچ/سریال/انقضا در کاتالوگ تعمیرگاه و توتال یکسان نیست.");

            var serials = input.SerialNumbers.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();
            if (serials.Count != serials.Distinct(StringComparer.OrdinalIgnoreCase).Count())
                throw new InvalidOperationException("شماره سریال تکراری است.");
            if (product.TrackSerial && serials.Count != request.Quantity)
                throw new InvalidOperationException($"برای این کالا دقیقاً {request.Quantity} شماره سریال لازم است.");
            if (!product.TrackSerial && serials.Count > 0)
                throw new InvalidOperationException("این کالا سریال‌دار نیست.");
            if (product.TrackBatch && string.IsNullOrWhiteSpace(input.BatchNumber))
                throw new InvalidOperationException("شماره بچ برای این کالا الزامی است.");
            if (product.TrackExpiry && !input.ExpiryDate.HasValue)
                throw new InvalidOperationException("تاریخ انقضا برای این کالا الزامی است.");

            var issueTypes = await db.TotallInvDocTypes.Where(t => t.IsActive && !t.IsTransfer && !t.RequiresParty && t.Nature == StockNature.Decrease)
                .ToListAsync();
            var issueType = issueTypes.FirstOrDefault(t => string.Equals(t.Code, "ISSUE", StringComparison.OrdinalIgnoreCase) && !t.RequiresParty)
                ?? issueTypes.FirstOrDefault(t => t.Name.Contains("حواله", StringComparison.OrdinalIgnoreCase)
                    && t.Name.Contains("خروج", StringComparison.OrdinalIgnoreCase));
            if (issueType is null)
                throw new InvalidOperationException("نوع سند فعال «حواله خروج» بدون طرف‌حساب در توتال تعریف نشده است.");
            var warehouses = await db.TotallWarehouses.Where(w => w.IsActive).ToListAsync();
            var warehouse = input.TotallWarehouseId is > 0
                ? warehouses.FirstOrDefault(w => w.Id == input.TotallWarehouseId.Value)
                : warehouses.SingleOrDefault(w => w.IsDefault);
            if (warehouse is null)
                throw new InvalidOperationException("انبار توتال را انتخاب کنید یا یک انبار پیش‌فرض فعال تعیین کنید.");

            var refNumber = $"PART-REQUEST-{request.Id}";
            var existingDoc = await db.TotallInvDocs.FirstOrDefaultAsync(d => d.RefNumber == refNumber);
            if (existingDoc is not null)
                throw new InvalidOperationException($"سند مرجع {refNumber} از قبل وجود دارد؛ برای جلوگیری از کسر دوباره موجودی رسیدگی دستی لازم است.");
            var doc = new InvDoc
            {
                DocTypeId = issueType.Id,
                WarehouseId = warehouse.Id,
                Date = DateTime.UtcNow,
                RefNumber = refNumber,
                Description = $"حواله درخواست قطعه #{request.Id} · {request.WorkOrder?.Reception?.Vehicle?.PlateNumber} · پذیرش {request.WorkOrder?.Reception?.ReceptionNumber}",
                CreatedBy = Trim(user, 80),
                Number = await NextTotallNumberAsync(db, issueType)
            };
            if (product.TrackSerial)
            {
                foreach (var serial in serials)
                    doc.Lines.Add(new InvDocLine
                    {
                        RowNo = doc.Lines.Count + 1, ProductId = product.Id, PartRequestId = request.Id,
                        Quantity = 1, UnitPrice = product.PurchasePrice, BatchNo = input.BatchNumber?.Trim(),
                        SerialNo = serial, ExpiryDate = input.ExpiryDate, Description = $"درخواست قطعه #{request.Id}"
                    });
            }
            else
            {
                doc.Lines.Add(new InvDocLine
                {
                    RowNo = 1, ProductId = product.Id, PartRequestId = request.Id,
                    Quantity = request.Quantity, UnitPrice = product.PurchasePrice, BatchNo = input.BatchNumber?.Trim(),
                    ExpiryDate = input.ExpiryDate, Description = $"درخواست قطعه #{request.Id}"
                });
            }
            doc.TotalQuantity = request.Quantity;
            doc.TotalValue = request.Quantity * product.PurchasePrice;
            db.TotallInvDocs.Add(doc);
            await db.SaveChangesAsync();

            await ConfirmWithinTransactionAsync(doc, user);
            request.UnitPrice = part.SalePrice;
            request.Status = PartRequestStatus.Delivered;
            request.DeliveredAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return doc;
        }
        catch
        {
            await tx.RollbackAsync();
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task ConfirmWithinTransactionAsync(InvDoc doc, string? user)
    {
        if (doc.Status == InvDocStatus.Confirmed) throw new InvalidOperationException("این سند قبلاً قطعی شده است.");
        if (doc.Status == InvDocStatus.Cancelled) throw new InvalidOperationException("سند ابطال‌شده قابل قطعی‌سازی نیست.");
        if (doc.Lines.Count == 0) throw new InvalidOperationException("سند بدون سطر کالا قابل قطعی‌سازی نیست.");
        var type = await db.TotallInvDocTypes.FirstOrDefaultAsync(x => x.Id == doc.DocTypeId)
            ?? throw new InvalidOperationException("نوع سند پیدا نشد.");
        if (!type.IsActive) throw new InvalidOperationException("نوع سند غیرفعال است.");
        if (type.IsTransfer && (doc.CounterWarehouseId is not > 0 || doc.CounterWarehouseId == doc.WarehouseId))
            throw new InvalidOperationException("انبار مقصد انتقال معتبر نیست.");
        if (type.RequiresParty && doc.PartyId is not > 0) throw new InvalidOperationException("طرف حساب برای این نوع سند الزامی است.");
        if (doc.PartyId is > 0 && !await db.TotallParties.AnyAsync(p => p.Id == doc.PartyId && p.IsActive))
            throw new InvalidOperationException("طرف حساب سند فعال نیست یا پیدا نشد.");
        if (doc.Lines.Any(l => l.Quantity <= 0)) throw new InvalidOperationException("مقدار هر سطر باید بیشتر از صفر باشد.");
        if (type.RequiresPrice && doc.Lines.Any(l => l.UnitPrice <= 0)) throw new InvalidOperationException("مبلغ واحد برای همهٔ سطرها الزامی است.");

        await ValidateTrackingAsync(doc, type);
        await ValidateAvailableStockAsync(doc, type);
        doc.Status = InvDocStatus.Confirmed;
        doc.ConfirmedBy = Trim(user, 80);
        doc.ConfirmedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await RebuildManyAsync(await CollectAffectedAsync(doc));
    }

    private static async Task<string> NextTotallNumberAsync(WorkshopDbContext db, InvDocType type)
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

    public async Task<InvDoc> UnconfirmAsync(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var doc = await db.TotallInvDocs.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id)
                ?? throw new InvalidOperationException("سند یافت نشد.");
            if (doc.Status != InvDocStatus.Confirmed) throw new InvalidOperationException("فقط سند قطعی به پیش‌نویس برمی‌گردد.");
            var affected = await CollectAffectedAsync(doc);
            doc.Status = InvDocStatus.Draft;
            doc.ConfirmedBy = null;
            doc.ConfirmedAt = null;
            await db.SaveChangesAsync();
            await RebuildManyAsync(affected);
            await tx.CommitAsync();
            return doc;
        }
        catch
        {
            await tx.RollbackAsync();
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<InvDoc> CancelAsync(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var doc = await db.TotallInvDocs.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id)
                ?? throw new InvalidOperationException("سند یافت نشد.");
            if (doc.Status == InvDocStatus.Cancelled) throw new InvalidOperationException("این سند قبلاً باطل شده است.");
            var affected = doc.Status == InvDocStatus.Confirmed ? await CollectAffectedAsync(doc) : new List<(int ProductId, int WarehouseId)>();
            doc.Status = InvDocStatus.Cancelled;
            doc.ConfirmedBy = null;
            doc.ConfirmedAt = null;
            await db.SaveChangesAsync();
            if (affected.Count > 0) await RebuildManyAsync(affected);
            await tx.CommitAsync();
            return doc;
        }
        catch
        {
            await tx.RollbackAsync();
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task ValidateTrackingAsync(InvDoc doc, InvDocType type)
    {
        var ids = doc.Lines.Select(l => l.ProductId).Distinct().ToArray();
        var products = await db.TotallProducts.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        foreach (var line in doc.Lines)
        {
            if (!products.TryGetValue(line.ProductId, out var product)) throw new InvalidOperationException("یکی از کالاهای سند پیدا نشد.");
            if (product.TrackBatch && string.IsNullOrWhiteSpace(line.BatchNo)) throw new InvalidOperationException($"شماره بچ برای کالای «{product.Name}» الزامی است.");
            if (product.TrackSerial && string.IsNullOrWhiteSpace(line.SerialNo)) throw new InvalidOperationException($"شماره سریال برای کالای «{product.Name}» الزامی است.");
            if (product.TrackSerial && line.Quantity != 1m) throw new InvalidOperationException($"مقدار کالای سریالی «{product.Name}» باید یک باشد؛ هر سریال یک ردیف جداگانه می‌خواهد.");
            if (product.TrackExpiry && !line.ExpiryDate.HasValue) throw new InvalidOperationException($"تاریخ انقضا برای کالای «{product.Name}» الزامی است.");
        }
        var serialLines = doc.Lines.Where(l => !string.IsNullOrWhiteSpace(l.SerialNo)).ToList();
        var repeated = serialLines.GroupBy(l => l.SerialNo!.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (repeated is not null) throw new InvalidOperationException($"شماره سریال «{repeated.Key}» در همین سند تکراری است.");
        var serials = serialLines.Select(l => l.SerialNo!.Trim()).ToArray();
        // Serial numbers are introduced by receipts; outbound/transfer documents naturally refer to the same existing serial.
        if (serials.Length > 0 && type.Nature == StockNature.Increase && !type.IsTransfer)
        {
            var prior = await db.TotallInvDocLines.AsNoTracking().Where(l => l.DocId != doc.Id && l.SerialNo != null
                    && db.TotallInvDocs.Any(d => d.Id == l.DocId && d.Status == InvDocStatus.Confirmed))
                .Select(l => l.SerialNo!).ToListAsync();
            var priorSet = prior.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var duplicate = serials.FirstOrDefault(priorSet.Contains);
            if (duplicate is not null) throw new InvalidOperationException($"شماره سریال «{duplicate}» قبلاً در سند قطعی استفاده شده است.");
        }
    }

    private async Task ValidateAvailableStockAsync(InvDoc doc, InvDocType type)
    {
        if (type.Nature != StockNature.Decrease && !type.IsTransfer) return;
        var settings = await db.TotallWarehousingSettings.AsNoTracking().FirstOrDefaultAsync();
        var warehouse = await db.TotallWarehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == doc.WarehouseId);
        if (settings?.AllowNegativeStock == true || warehouse?.AllowNegative == true) return;
        foreach (var group in doc.Lines.GroupBy(l => l.ProductId))
        {
            var entries = await db.TotallInvLedger.AsNoTracking().Where(e => e.ProductId == group.Key && e.WarehouseId == doc.WarehouseId && e.DocId != doc.Id)
                .Select(e => new { e.QtyIn, e.QtyOut }).ToListAsync();
            var balance = entries.Sum(e => e.QtyIn - e.QtyOut);
            var need = group.Sum(l => l.Quantity);
            if (need > balance)
            {
                var name = await db.TotallProducts.Where(p => p.Id == group.Key).Select(p => p.Name).FirstOrDefaultAsync();
                throw new InvalidOperationException($"موجودی کالای «{name}» در انبار «{warehouse?.Name}» کافی نیست. موجودی: {balance:0.###} — درخواستی: {need:0.###}");
            }
        }
    }

    private async Task<List<(int ProductId, int WarehouseId)>> CollectAffectedAsync(InvDoc doc)
    {
        var pairs = new List<(int ProductId, int WarehouseId)>();
        foreach (var productId in doc.Lines.Select(l => l.ProductId).Distinct())
        {
            pairs.Add((productId, doc.WarehouseId));
            if (doc.CounterWarehouseId is > 0) pairs.Add((productId, doc.CounterWarehouseId.Value));
        }
        return await Task.FromResult(pairs);
    }

    private async Task RebuildManyAsync(IEnumerable<(int ProductId, int WarehouseId)> source)
    {
        var pairs = source.Distinct().OrderBy(p => p.ProductId).ThenBy(p => p.WarehouseId).ToList();
        foreach (var pair in pairs) await RebuildLedgerAsync(pair.ProductId, pair.WarehouseId);
        // A second pass propagates the source's freshly calculated transfer cost to its destination.
        foreach (var pair in pairs) await RebuildLedgerAsync(pair.ProductId, pair.WarehouseId);
        await db.SaveChangesAsync();
        // موجودی نمایشی کاتالوگ تعمیرگاه (انتخابگر ایستگاه) با ماندهٔ تازهٔ دفتر ERP هم‌خوان می‌شود.
        await ErpCatalogSync.SyncProductsAsync(db, pairs.Select(p => p.ProductId).Distinct().ToArray());
    }

    private async Task RebuildLedgerAsync(int productId, int warehouseId)
    {
        var oldEntries = await db.TotallInvLedger.Where(e => e.ProductId == productId && e.WarehouseId == warehouseId).ToListAsync();
        db.TotallInvLedger.RemoveRange(oldEntries);
        var docs = await db.TotallInvDocs.Include(d => d.Lines)
            .Where(d => d.Status == InvDocStatus.Confirmed && (d.WarehouseId == warehouseId || d.CounterWarehouseId == warehouseId)
                && d.Lines.Any(l => l.ProductId == productId))
            .OrderBy(d => d.Date).ThenBy(d => d.Id).ToListAsync();
        var typesIds = docs.Select(d => d.DocTypeId).Distinct().ToArray();
        var types = await db.TotallInvDocTypes.Where(t => typesIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id);
        var product = await db.TotallProducts.FirstOrDefaultAsync(p => p.Id == productId);
        if (product is null) return;
        var method = product.Valuation ?? (product.CategoryId is int categoryId
            ? await db.TotallProductCategories.Where(c => c.Id == categoryId).Select(c => c.Valuation).FirstOrDefaultAsync() ?? await SettingsMethodAsync()
            : await SettingsMethodAsync());
        var fallbackCost = product.PurchasePrice;
        var warehouse = await db.TotallWarehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == warehouseId);
        var settings = await db.TotallWarehousingSettings.AsNoTracking().FirstOrDefaultAsync();
        var allowNegative = warehouse?.AllowNegative == true || settings?.AllowNegativeStock == true;
        var layers = new List<(decimal Qty, decimal Cost)>();
        decimal balanceQty = 0, balanceValue = 0;
        var seq = 0;

        foreach (var doc in docs)
        {
            if (!types.TryGetValue(doc.DocTypeId, out var type)) continue;
            var isSource = doc.WarehouseId == warehouseId;
            var isDestination = doc.CounterWarehouseId == warehouseId;
            foreach (var line in doc.Lines.Where(l => l.ProductId == productId).OrderBy(l => l.RowNo).ThenBy(l => l.Id))
            {
                var entry = new InvLedgerEntry
                {
                    ProductId = productId, WarehouseId = warehouseId, Date = doc.Date, DocId = doc.Id,
                    DocLineId = line.Id, DocTypeId = doc.DocTypeId, Nature = type.Nature,
                    Number = doc.Number, Description = line.Description ?? doc.Description, Seq = ++seq
                };
                var incoming = (type.Nature == StockNature.Increase && isSource) || (type.IsTransfer && isDestination);
                var outgoing = (type.Nature == StockNature.Decrease && isSource) || (type.IsTransfer && isSource);
                if (incoming)
                {
                    var unitCost = type.IsTransfer && isDestination
                        ? (line.OutCost ?? (line.UnitPrice > 0 ? line.UnitPrice : fallbackCost))
                        : (line.UnitPrice > 0 ? line.UnitPrice : (balanceQty > 0 ? balanceValue / balanceQty : fallbackCost));
                    var value = line.Quantity * unitCost;
                    layers.Add((line.Quantity, unitCost)); balanceQty += line.Quantity; balanceValue += value;
                    entry.QtyIn = line.Quantity; entry.UnitCost = unitCost; entry.ValueIn = value; entry.RemainingQty = line.Quantity;
                }
                else if (outgoing)
                {
                    if (!allowNegative && line.Quantity > balanceQty)
                        throw new InvalidOperationException($"بازسازی کاردکس در تاریخ {doc.Date:yyyy-MM-dd} موجودی منفی برای «{product.Name}» در «{warehouse?.Name}» ایجاد می‌کند.");
                    var outValue = ConsumeLayers(layers, line.Quantity, method, balanceQty, balanceValue, fallbackCost);
                    var unitCost = line.Quantity != 0 ? outValue / line.Quantity : 0;
                    balanceQty -= line.Quantity; balanceValue -= outValue;
                    if (balanceQty == 0) balanceValue = 0;
                    entry.QtyOut = line.Quantity; entry.UnitCost = unitCost; entry.ValueOut = outValue;
                    if (isSource) line.OutCost = unitCost;
                }
                else entry.UnitCost = line.UnitPrice;
                entry.BalanceQty = balanceQty; entry.BalanceValue = balanceValue;
                db.TotallInvLedger.Add(entry);
            }
        }
        var stock = await db.TotallInvStocks.FirstOrDefaultAsync(s => s.ProductId == productId && s.WarehouseId == warehouseId);
        if (stock is null) { stock = new InvStock { ProductId = productId, WarehouseId = warehouseId }; db.TotallInvStocks.Add(stock); }
        stock.Quantity = balanceQty; stock.Value = balanceValue; stock.AvgCost = balanceQty != 0 ? balanceValue / balanceQty : 0; stock.UpdatedAt = DateTime.UtcNow;
        // Persist each pass so a second pass removes the first ledger rebuild before re-creating it.
        await db.SaveChangesAsync();
    }

    private async Task<ValuationMethod> SettingsMethodAsync()
    {
        var name = await db.TotallWarehousingSettings.AsNoTracking().Select(s => s.CostingMethod).FirstOrDefaultAsync();
        return name?.ToUpperInvariant() switch { "FIFO" => ValuationMethod.Fifo, "LIFO" => ValuationMethod.Lifo, _ => ValuationMethod.Average };
    }

    private static decimal ConsumeLayers(List<(decimal Qty, decimal Cost)> layers, decimal qty, ValuationMethod method,
        decimal balanceQty, decimal balanceValue, decimal fallbackCost)
    {
        if (qty <= 0) return 0;
        if (method == ValuationMethod.Average)
        {
            var avg = balanceQty > 0 ? balanceValue / balanceQty : layers.Count > 0 ? layers[^1].Cost : fallbackCost;
            if (avg == 0) avg = fallbackCost;
            ConsumeQuantities(layers, qty);
            return qty * avg;
        }
        decimal value = 0, remaining = qty;
        while (remaining > 0 && layers.Count > 0)
        {
            var index = method == ValuationMethod.Fifo ? 0 : layers.Count - 1;
            var layer = layers[index]; var take = Math.Min(layer.Qty, remaining);
            value += take * layer.Cost; remaining -= take;
            if (layer.Qty - take <= 0) layers.RemoveAt(index); else layers[index] = (layer.Qty - take, layer.Cost);
        }
        if (remaining > 0) value += remaining * (balanceQty > 0 ? balanceValue / balanceQty : fallbackCost);
        return value;
    }

    private static void ConsumeQuantities(List<(decimal Qty, decimal Cost)> layers, decimal quantity)
    {
        var remaining = quantity;
        while (remaining > 0 && layers.Count > 0)
        {
            var layer = layers[0];
            if (layer.Qty <= remaining) { remaining -= layer.Qty; layers.RemoveAt(0); }
            else { layers[0] = (layer.Qty - remaining, layer.Cost); remaining = 0; }
        }
    }

    private static string? Trim(string? value, int max) => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(value.Trim().Length, max)];
}
