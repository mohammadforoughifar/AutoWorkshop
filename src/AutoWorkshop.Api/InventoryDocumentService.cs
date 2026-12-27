using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AutoWorkshop.Api;

public static class InventoryDocumentService
{
    public static async Task<(InventoryDocument? Document, string? Error)> CreateAsync(
        WorkshopDbContext db, InventoryDocumentInput input, string actor)
    {
        var type = await db.InventoryDocumentTypes.FirstOrDefaultAsync(x => x.Id == input.DocumentTypeId && x.IsActive);
        if (type is null) return (null, "نوع سند معتبر یا فعال نیست.");
        var error = await ValidateHeaderAsync(db, type, input.SourceWarehouseId, input.DestinationWarehouseId, input.Lines);
        if (error is not null) return (null, error);

        var document = new InventoryDocument
        {
            Number = $"WH-{DateTime.UtcNow:yyMMdd}-{Guid.NewGuid():N}"[..40],
            DocumentTypeId = type.Id, Kind = type.Kind, Status = InventoryDocumentStatus.Draft,
            DocumentDate = input.DocumentDate == default ? DateTime.UtcNow : input.DocumentDate,
            SourceWarehouseId = input.SourceWarehouseId, DestinationWarehouseId = input.DestinationWarehouseId,
            Reference = Clean(input.Reference, 120), Note = Clean(input.Note, 1000),
            CreatedBy = string.IsNullOrWhiteSpace(actor) ? "API" : actor[..Math.Min(actor.Length, 120)],
            Lines = input.Lines.Select(x => new InventoryDocumentLine
            {
                PartId = x.PartId, PartRequestId = x.PartRequestId, Quantity = x.Quantity, UnitCost = x.UnitCost,
                SalePriceSnapshot = x.SalePriceSnapshot, BatchNumber = Clean(x.BatchNumber, 50),
                SerialNumber = Clean(x.SerialNumber, 80), ExpiryDate = x.ExpiryDate, Note = Clean(x.Note, 500)
            }).ToList()
        };
        db.InventoryDocuments.Add(document);
        await db.SaveChangesAsync();
        return (document, null);
    }

    public static async Task<(InventoryDocument? Document, string? Error)> CreateReversalDraftAsync(
        WorkshopDbContext db, int id, string reason, string actor)
    {
        if (string.IsNullOrWhiteSpace(reason)) return (null, "علت سند معکوس الزامی است.");
        reason = reason.Trim();
        if (reason.Length > 500) return (null, "علت سند معکوس حداکثر ۵۰۰ نویسه است.");

        var ownsTransaction = db.Database.CurrentTransaction is null;
        var transaction = ownsTransaction ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable) : null;
        try
        {
            var original = await db.InventoryDocuments.Include(d => d.Lines).FirstOrDefaultAsync(d => d.Id == id);
            if (original is null) return (null, "سند پیدا نشد.");
            if (original.Status != InventoryDocumentStatus.Posted) return (null, "فقط سند قطعی قابل معکوس‌سازی است.");
            if (original.Kind == InventoryDocumentKind.Opening) return (null, "سند افتتاحیه با این مسیر معکوس نمی‌شود؛ اصلاح افتتاحیه باید با تطبیق جداگانه انجام شود.");
            if (original.ReversalOfDocumentId.HasValue) return (null, "سند معکوس را نمی‌توان دوباره معکوس کرد.");
            if (original.Lines.Any(l => l.PartRequestId.HasValue))
                return (null, "این سند به درخواست قطعهٔ تعمیرگاه متصل است؛ معکوس‌سازی عمومی مجاز نیست تا وضعیت درخواست/مصرف نیز هماهنگ شود.");
            if (await db.InventoryDocuments.AnyAsync(d => d.ReversalOfDocumentId == id && d.Status != InventoryDocumentStatus.Voided))
                return (null, "برای این سند قبلاً سند معکوسِ باز یا قطعی ثبت شده است.");

            var inverseKind = original.Kind switch
            {
                InventoryDocumentKind.Receipt or InventoryDocumentKind.Return => InventoryDocumentKind.Issue,
                InventoryDocumentKind.Issue => InventoryDocumentKind.Receipt,
                InventoryDocumentKind.Transfer => InventoryDocumentKind.Transfer,
                InventoryDocumentKind.Adjustment => InventoryDocumentKind.Adjustment,
                _ => (InventoryDocumentKind?)null
            };
            if (!inverseKind.HasValue) return (null, "برای ماهیت این سند، نوع معکوس تعریف نشده است.");
            var inverseType = await db.InventoryDocumentTypes.Where(t => t.IsActive && t.Kind == inverseKind.Value)
                .OrderByDescending(t => t.IsSystem).ThenBy(t => t.SortOrder).ThenBy(t => t.Id).FirstOrDefaultAsync();
            if (inverseType is null) return (null, "نوع سند معکوس فعال پیدا نشد.");

            var sourceWarehouseId = original.Kind switch
            {
                InventoryDocumentKind.Receipt or InventoryDocumentKind.Return => original.DestinationWarehouseId,
                InventoryDocumentKind.Transfer => original.DestinationWarehouseId,
                _ => null
            };
            var destinationWarehouseId = original.Kind switch
            {
                InventoryDocumentKind.Issue => original.SourceWarehouseId,
                InventoryDocumentKind.Transfer => original.SourceWarehouseId,
                InventoryDocumentKind.Adjustment => original.DestinationWarehouseId,
                _ => null
            };
            if (((original.Kind is InventoryDocumentKind.Receipt or InventoryDocumentKind.Return or InventoryDocumentKind.Transfer)
                    && !original.DestinationWarehouseId.HasValue)
                || ((original.Kind is InventoryDocumentKind.Issue or InventoryDocumentKind.Transfer)
                    && !original.SourceWarehouseId.HasValue)
                || (original.Kind == InventoryDocumentKind.Adjustment && !original.DestinationWarehouseId.HasValue))
                return (null, "انبار سند اصلی ناقص است؛ معکوس‌سازی متوقف شد.");

            var input = new InventoryDocumentInput
            {
                DocumentTypeId = inverseType.Id, DocumentDate = DateTime.UtcNow,
                SourceWarehouseId = sourceWarehouseId, DestinationWarehouseId = destinationWarehouseId,
                Reference = $"REV-{original.Number}",
                Note = $"معکوس کامل سند {original.Number}؛ علت: {reason}",
                Lines = original.Lines.OrderBy(l => l.Id).Select(l => new InventoryDocumentLineInput
                {
                    PartId = l.PartId,
                    Quantity = original.Kind == InventoryDocumentKind.Adjustment ? -l.Quantity : Math.Abs(l.Quantity),
                    UnitCost = l.UnitCost,
                    SalePriceSnapshot = l.SalePriceSnapshot,
                    BatchNumber = l.BatchNumber, SerialNumber = l.SerialNumber, ExpiryDate = l.ExpiryDate,
                    Note = $"معکوس سطر سند {original.Number}"
                }).ToList()
            };
            var (reversal, createError) = await CreateAsync(db, input, actor);
            if (createError is not null) return (null, createError);
            reversal!.ReversalOfDocumentId = original.Id;
            await db.SaveChangesAsync();
            if (ownsTransaction) await transaction!.CommitAsync();
            return (reversal, null);
        }
        catch
        {
            if (ownsTransaction && transaction is not null) await transaction.RollbackAsync();
            throw;
        }
        finally
        {
            if (transaction is not null) await transaction.DisposeAsync();
        }
    }

    public static async Task<string?> ReplaceDraftAsync(WorkshopDbContext db, int id, InventoryDocumentInput input)
    {
        var document = await db.InventoryDocuments.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id);
        if (document is null) return "سند پیدا نشد.";
        if (document.Status != InventoryDocumentStatus.Draft) return "فقط سند پیش‌نویس قابل ویرایش است.";
        if (document.ReversalOfDocumentId.HasValue) return "پیش‌نویس معکوس قابل ویرایش نیست؛ در صورت اشتباه آن را باطل و دوباره ایجاد کنید.";
        var type = await db.InventoryDocumentTypes.FirstOrDefaultAsync(x => x.Id == input.DocumentTypeId && x.IsActive);
        if (type is null) return "نوع سند معتبر یا فعال نیست.";
        var error = await ValidateHeaderAsync(db, type, input.SourceWarehouseId, input.DestinationWarehouseId, input.Lines);
        if (error is not null) return error;

        document.DocumentTypeId = type.Id; document.Kind = type.Kind;
        document.DocumentDate = input.DocumentDate == default ? document.DocumentDate : input.DocumentDate;
        document.SourceWarehouseId = input.SourceWarehouseId; document.DestinationWarehouseId = input.DestinationWarehouseId;
        document.Reference = Clean(input.Reference, 120); document.Note = Clean(input.Note, 1000);
        db.InventoryDocumentLines.RemoveRange(document.Lines);
        document.Lines = input.Lines.Select(x => new InventoryDocumentLine
        {
            DocumentId = document.Id, PartId = x.PartId, PartRequestId = x.PartRequestId, Quantity = x.Quantity, UnitCost = x.UnitCost,
            SalePriceSnapshot = x.SalePriceSnapshot, BatchNumber = Clean(x.BatchNumber, 50),
            SerialNumber = Clean(x.SerialNumber, 80), ExpiryDate = x.ExpiryDate, Note = Clean(x.Note, 500)
        }).ToList();
        await db.SaveChangesAsync();
        return null;
    }

    public static async Task<string?> PostAsync(WorkshopDbContext db, int id, string actor)
    {
        // Serializable posting is also composable inside a larger workshop workflow transaction.
        var ownsTransaction = db.Database.CurrentTransaction is null;
        var transaction = ownsTransaction ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable) : null;
        try
        {
            var document = await db.InventoryDocuments.Include(x => x.DocumentType).Include(x => x.Lines)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (document is null) return "سند پیدا نشد.";
            if (document.Status != InventoryDocumentStatus.Draft) return "فقط سند پیش‌نویس قابل قطعی‌سازی است.";
            if (document.Lines.Count == 0) return "سند بدون سطر قابل قطعی‌سازی نیست.";
            if (await db.InventoryStocks.AnyAsync(s => s.Quantity > 0 && !s.IsOpeningValueReviewed))
                return "ارزش افتتاحیهٔ یک یا چند مانده هنوز تأیید نشده است؛ ابتدا ارزش هر ماندهٔ قدیمی را ثبت و بازبینی کنید.";
            var type = document.DocumentType!;
            var headerError = await ValidateHeaderAsync(db, type, document.SourceWarehouseId, document.DestinationWarehouseId,
                document.Lines.Select(l => new InventoryDocumentLineInput
                {
                    PartId = l.PartId, PartRequestId = l.PartRequestId, Quantity = l.Quantity, UnitCost = l.UnitCost,
                    SalePriceSnapshot = l.SalePriceSnapshot, BatchNumber = l.BatchNumber,
                    SerialNumber = l.SerialNumber, ExpiryDate = l.ExpiryDate, Note = l.Note
                }).ToList());
            if (headerError is not null) return headerError;

            var parts = await db.Parts.Where(p => document.Lines.Select(l => l.PartId).Contains(p.Id)).ToDictionaryAsync(p => p.Id);
            if (parts.Count != document.Lines.Select(l => l.PartId).Distinct().Count()) return "یکی از کالاهای سند وجود ندارد.";
            var aggregateDeltas = new Dictionary<int, decimal>();
            foreach (var line in document.Lines)
            {
                var part = parts[line.PartId];
                await db.Entry(part).ReloadAsync(); // tracked entities may predate the serializable lock in a calling workflow
                if (!part.IsActive) return $"کالای «{part.Name}» غیرفعال است.";
                var serialError = await ValidateSerialMovementAsync(db, document, line, part);
                if (serialError is not null) return serialError;
                // The legacy workshop quantity and InventoryTransaction are integer-valued.
                // Keep them losslessly synchronized during this staged cutover.
                if (line.Quantity != decimal.Truncate(line.Quantity)) return "تا مهاجرت کامل فرم‌ها، مقدار قطعی سند باید عدد صحیح باشد.";
                var qty = Math.Abs(line.Quantity);
                var delta = document.Kind switch
                {
                    InventoryDocumentKind.Receipt or InventoryDocumentKind.Opening or InventoryDocumentKind.Return => qty,
                    InventoryDocumentKind.Issue => -qty,
                    InventoryDocumentKind.Transfer => 0m,
                    InventoryDocumentKind.Adjustment => line.Quantity,
                    _ => decimal.MinValue
                };
                if (delta == decimal.MinValue) return "ماهیت سند پشتیبانی نمی‌شود.";
                aggregateDeltas[line.PartId] = aggregateDeltas.GetValueOrDefault(line.PartId) + delta;
                switch (document.Kind)
                {
                    case InventoryDocumentKind.Receipt:
                    case InventoryDocumentKind.Opening:
                    case InventoryDocumentKind.Return:
                        await ApplyInAsync(db, document, line, line.PartId, document.DestinationWarehouseId!.Value, qty, line.UnitCost);
                        break;
                    case InventoryDocumentKind.Issue:
                        await ApplyOutAsync(db, document, line, line.PartId, document.SourceWarehouseId!.Value, qty);
                        break;
                    case InventoryDocumentKind.Transfer:
                    {
                        var cost = await ApplyOutAsync(db, document, line, line.PartId, document.SourceWarehouseId!.Value, qty);
                        await ApplyInAsync(db, document, line, line.PartId, document.DestinationWarehouseId!.Value, qty, cost);
                        break;
                    }
                    case InventoryDocumentKind.Adjustment when line.Quantity > 0:
                        await ApplyInAsync(db, document, line, line.PartId, document.DestinationWarehouseId!.Value, qty, line.UnitCost);
                        break;
                    case InventoryDocumentKind.Adjustment:
                        await ApplyOutAsync(db, document, line, line.PartId, document.DestinationWarehouseId!.Value, qty);
                        break;
                }
            }
            foreach (var (partId, delta) in aggregateDeltas)
            {
                var part = parts[partId];
                var balance = part.StockQuantity + decimal.ToInt32(delta);
                if (balance < 0) return "ماندهٔ تجمیعی کالا در سیستم تعمیرگاه منفی می‌شود.";
                part.StockQuantity = balance;
                if (delta != 0)
                    db.InventoryTransactions.Add(new InventoryTransaction
                    {
                        PartId = partId, QuantityChange = decimal.ToInt32(delta), BalanceAfter = balance,
                        TransactionType = document.Kind switch
                        {
                            InventoryDocumentKind.Opening => "Initial",
                            InventoryDocumentKind.Receipt => "Receipt",
                            InventoryDocumentKind.Issue when document.Lines.Any(l => l.PartId == partId && l.PartRequestId.HasValue) => "IssueToStation",
                            InventoryDocumentKind.Issue => "Issue",
                            InventoryDocumentKind.Return when document.Lines.Any(l => l.PartId == partId && l.PartRequestId.HasValue) => "Return",
                            InventoryDocumentKind.Return => "Receipt",
                            InventoryDocumentKind.Adjustment => "Adjustment",
                            _ => "Transfer"
                        },
                        PartRequestId = document.Lines.FirstOrDefault(l => l.PartId == partId)?.PartRequestId,
                        Note = $"سند {document.Number}"
                    });
            }
            document.Status = InventoryDocumentStatus.Posted;
            document.PostedAt = DateTime.UtcNow;
            document.PostedBy = string.IsNullOrWhiteSpace(actor) ? "API" : actor[..Math.Min(actor.Length, 120)];
            await db.SaveChangesAsync();
            if (ownsTransaction) await transaction!.CommitAsync();
            return null;
        }
        catch
        {
            if (ownsTransaction && transaction is not null) await transaction.RollbackAsync();
            throw;
        }
        finally
        {
            if (transaction is not null) await transaction.DisposeAsync();
        }
    }

    public static async Task InitializeNewPartStockAsync(WorkshopDbContext db, int partId)
    {
        if (await db.InventoryStocks.AnyAsync(s => s.PartId == partId)) return;
        var part = await db.Parts.FirstAsync(p => p.Id == partId);
        var warehouse = await db.Warehouses.FirstAsync(w => w.IsDefault);
        var quantity = part.StockQuantity;
        var value = decimal.Round(quantity * part.PurchasePrice, 4, MidpointRounding.AwayFromZero);
        var stock = new InventoryStock { PartId = partId, WarehouseId = warehouse.Id, Quantity = quantity, InventoryValue = value, IsOpeningValueReviewed = true };
        db.InventoryStocks.Add(stock);
        if (quantity > 0)
        {
            var now = DateTime.UtcNow;
            var document = new InventoryDocument
            {
                Number = $"OPEN-{DateTime.UtcNow:yyMMdd}-{Guid.NewGuid():N}"[..40], DocumentTypeId = 1,
                Kind = InventoryDocumentKind.Opening, Status = InventoryDocumentStatus.Posted,
                DocumentDate = now, DestinationWarehouseId = warehouse.Id, Reference = "NEW-PART-STOCK",
                Note = "موجودی اولیهٔ کالای تازه‌تعریف‌شده", CreatedBy = "System", CreatedAt = now,
                PostedBy = "System", PostedAt = now
            };
            var line = new InventoryDocumentLine { PartId = partId, Quantity = quantity, UnitCost = part.PurchasePrice, Note = "موجودی اولیه" };
            document.Lines.Add(line);
            db.InventoryDocuments.Add(document);
            db.InventoryLedgerEntries.Add(new InventoryLedgerEntry
            {
                Document = document, DocumentLine = line, PartId = partId, WarehouseId = warehouse.Id,
                QuantityChange = quantity, UnitCost = part.PurchasePrice, ValueChange = value,
                BalanceQuantityAfter = quantity, BalanceValueAfter = value, CreatedAt = now
            });
        }
        await db.SaveChangesAsync();
    }

    private static async Task<string?> ValidateSerialMovementAsync(WorkshopDbContext db, InventoryDocument document,
        InventoryDocumentLine line, Part part)
    {
        if (!part.TrackSerial) return null;
        var serial = line.SerialNumber?.Trim();
        if (string.IsNullOrWhiteSpace(serial)) return "شماره سریال برای این کالا الزامی است.";
        var outgoing = document.Kind is InventoryDocumentKind.Issue or InventoryDocumentKind.Transfer
            || document.Kind == InventoryDocumentKind.Adjustment && line.Quantity < 0;
        var warehouseId = document.Kind switch
        {
            InventoryDocumentKind.Issue or InventoryDocumentKind.Transfer => document.SourceWarehouseId,
            InventoryDocumentKind.Adjustment => document.DestinationWarehouseId,
            _ => document.DestinationWarehouseId
        };
        if (!warehouseId.HasValue) return "انبار لازم برای کنترل سریال مشخص نشده است.";

        var history = await db.InventoryLedgerEntries.AsNoTracking()
            .Where(e => e.PartId == line.PartId && e.DocumentLine != null && e.DocumentLine.SerialNumber != null)
            .Select(e => new { e.WarehouseId, e.QuantityChange, SerialNumber = e.DocumentLine!.SerialNumber })
            .ToListAsync();
        var serialHistory = history.Where(e => string.Equals(e.SerialNumber?.Trim(), serial, StringComparison.OrdinalIgnoreCase)).ToList();
        var byWarehouse = serialHistory.GroupBy(e => e.WarehouseId).ToDictionary(g => g.Key, g => g.Sum(e => e.QuantityChange));
        if (outgoing)
        {
            if (byWarehouse.GetValueOrDefault(warehouseId.Value) < 1)
                return $"سریال «{serial}» در انبار مبدأ موجود نیست.";
            if (byWarehouse.Any(pair => pair.Key != warehouseId.Value && pair.Value > 0))
                return $"سریال «{serial}» در بیش از یک انبار فعال است؛ ابتدا مغایرت را رفع کنید.";
        }
        else if (byWarehouse.Any(pair => pair.Value > 0))
        {
            return $"سریال «{serial}» هم‌اکنون در موجودی یک انبار ثبت است.";
        }
        return null;
    }

    public static async Task<string?> VoidDraftAsync(WorkshopDbContext db, int id)
    {
        var document = await db.InventoryDocuments.FirstOrDefaultAsync(x => x.Id == id);
        if (document is null) return "سند پیدا نشد.";
        if (document.Status != InventoryDocumentStatus.Draft) return "سند قطعی‌شده حذف/ابطال نمی‌شود؛ اصلاح باید با سند معکوس انجام شود.";
        document.Status = InventoryDocumentStatus.Voided;
        await db.SaveChangesAsync();
        return null;
    }

    private static async Task<string?> ValidateHeaderAsync(WorkshopDbContext db, InventoryDocumentType type,
        int? sourceId, int? destinationId, IReadOnlyCollection<InventoryDocumentLineInput> lines)
    {
        if (lines.Count == 0) return "سند باید دست‌کم یک سطر داشته باشد.";
        if (type.RequiresSourceWarehouse && (!sourceId.HasValue || !await db.Warehouses.AnyAsync(w => w.Id == sourceId && w.IsActive)))
            return "انبار مبدأ معتبر یا فعال نیست.";
        if (type.RequiresDestinationWarehouse && (!destinationId.HasValue || !await db.Warehouses.AnyAsync(w => w.Id == destinationId && w.IsActive)))
            return "انبار مقصد معتبر یا فعال نیست.";
        if (!type.RequiresSourceWarehouse && sourceId.HasValue || !type.RequiresDestinationWarehouse && destinationId.HasValue)
            return "این نوع سند نباید انبار مبدأ/مقصد اضافه داشته باشد.";
        if (type.Kind == InventoryDocumentKind.Transfer && sourceId == destinationId) return "انبار مبدأ و مقصد انتقال باید متفاوت باشند.";
        foreach (var line in lines)
        {
            if (line.PartId <= 0 || line.Quantity == 0 || Math.Abs(line.Quantity) > 1_000_000_000m)
                return "کالا و مقدار سند معتبر نیست.";
            if (type.Kind != InventoryDocumentKind.Adjustment && line.Quantity < 0)
                return "مقدار سندهای غیرتعدیلی باید مثبت باشد.";
            if (decimal.Round(line.Quantity, 3) != line.Quantity) return "دقت مقدار حداکثر سه رقم اعشار است.";
            if (line.UnitCost < 0 || line.SalePriceSnapshot < 0) return "بها/قیمت نمی‌تواند منفی باشد.";
            if (line.UnitCost != decimal.Round(line.UnitCost, 4)) return "دقت بها حداکثر چهار رقم اعشار است.";
            if ((line.BatchNumber?.Trim().Length ?? 0) > 50 || (line.SerialNumber?.Trim().Length ?? 0) > 80)
                return "طول شماره بچ یا سریال از حد مجاز بیشتر است.";
            var tracking = await db.Parts.AsNoTracking().Where(p => p.Id == line.PartId)
                .Select(p => new { p.TrackBatch, p.TrackSerial, p.TrackExpiry }).FirstOrDefaultAsync();
            if (tracking is not null)
            {
                if (tracking.TrackBatch && string.IsNullOrWhiteSpace(line.BatchNumber)) return "برای این کالا شماره بچ در هر سطر سند الزامی است.";
                if (tracking.TrackSerial && string.IsNullOrWhiteSpace(line.SerialNumber)) return "برای این کالا شماره سریال در هر سطر سند الزامی است.";
                if (tracking.TrackSerial && Math.Abs(line.Quantity) != 1) return "برای کالای سریال‌دار، هر سطر سند باید دقیقاً یک عدد باشد.";
                if (tracking.TrackExpiry && !line.ExpiryDate.HasValue) return "برای این کالا تاریخ انقضا در هر سطر سند الزامی است.";
            }
            if (line.PartRequestId.HasValue)
            {
                if (type.Kind is not (InventoryDocumentKind.Issue or InventoryDocumentKind.Return)) return "پیوند درخواست قطعه فقط برای حواله/برگشت مجاز است.";
                if (!await db.PartRequests.AnyAsync(r => r.Id == line.PartRequestId && r.PartId == line.PartId)) return "پیوند درخواست قطعه با کالا سازگار نیست.";
            }
        }
        var duplicateSerial = lines.Where(l => !string.IsNullOrWhiteSpace(l.SerialNumber))
            .GroupBy(l => (l.PartId, Serial: l.SerialNumber!.Trim().ToUpperInvariant()))
            .Any(g => g.Count() > 1);
        if (duplicateSerial) return "شماره سریال در دو سطر یک سند تکرار شده است.";
        var partIds = lines.Select(l => l.PartId).Distinct().ToArray();
        if (await db.Parts.CountAsync(p => partIds.Contains(p.Id)) != partIds.Length) return "یکی از کالاهای سند پیدا نشد.";
        return null;
    }

    private static async Task<decimal> ApplyOutAsync(WorkshopDbContext db, InventoryDocument doc,
        InventoryDocumentLine line, int partId, int warehouseId, decimal quantity)
    {
        var stock = await GetOrCreateStockAsync(db, partId, warehouseId);
        var warehouse = await db.Warehouses.FirstAsync(w => w.Id == warehouseId);
        if (stock.Quantity < quantity)
            throw new InventoryPostingException($"موجودی کافی نیست (موجود: {stock.Quantity}, درخواست: {quantity}). خروج مازاد بر موجودی در این فاز مجاز نیست، حتی اگر انبار برای موجودی منفی علامت‌گذاری شده باشد.");

        decimal value;
        if (warehouse.CostingMethod == InventoryCostingMethod.WeightedAverage)
        {
            var cost = stock.Quantity == 0 ? 0 : decimal.Round(stock.InventoryValue / stock.Quantity, 4, MidpointRounding.AwayFromZero);
            value = decimal.Round(quantity * cost, 4, MidpointRounding.AwayFromZero);
        }
        else
        {
            var layers = await RebuildCostLayersAsync(db, partId, warehouseId, warehouse.CostingMethod);
            value = ConsumeLayers(layers, warehouse.CostingMethod, quantity);
        }

        var unitCost = quantity == 0 ? 0 : decimal.Round(value / quantity, 4, MidpointRounding.AwayFromZero);
        line.UnitCost = unitCost;
        stock.Quantity -= quantity;
        stock.InventoryValue = decimal.Round(stock.InventoryValue - value, 4, MidpointRounding.AwayFromZero);
        if (stock.Quantity == 0) stock.InventoryValue = 0;
        stock.UpdatedAt = DateTime.UtcNow;
        db.InventoryLedgerEntries.Add(new InventoryLedgerEntry
        {
            Document = doc, DocumentLine = line, PartId = partId, WarehouseId = warehouseId,
            QuantityChange = -quantity, UnitCost = unitCost, ValueChange = -value,
            BalanceQuantityAfter = stock.Quantity, BalanceValueAfter = stock.InventoryValue
        });
        return unitCost;
    }

    private sealed class CostLayer(decimal quantity, decimal unitCost)
    {
        public decimal Quantity { get; set; } = quantity;
        public decimal UnitCost { get; } = unitCost;
    }

    private static async Task<List<CostLayer>> RebuildCostLayersAsync(WorkshopDbContext db, int partId,
        int warehouseId, InventoryCostingMethod method)
    {
        // Reconstruct remaining lots from the durable ledger. Also include lines already
        // staged in this posting transaction (e.g. duplicate part lines in one document).
        var persisted = await db.InventoryLedgerEntries.AsNoTracking().Include(e => e.Document)
            .Where(e => e.PartId == partId && e.WarehouseId == warehouseId).ToListAsync();
        var staged = db.ChangeTracker.Entries<InventoryLedgerEntry>()
            .Where(e => e.State == EntityState.Added && e.Entity.PartId == partId && e.Entity.WarehouseId == warehouseId)
            .Select(e => e.Entity);
        var layers = new List<CostLayer>();
        foreach (var entry in persisted.Concat(staged)
            .OrderBy(e => e.Document?.DocumentDate ?? DateTime.MinValue)
            .ThenBy(e => e.DocumentId).ThenBy(e => e.Id))
        {
            if (entry.QuantityChange > 0)
                layers.Add(new CostLayer(entry.QuantityChange, entry.UnitCost));
            else if (entry.QuantityChange < 0)
                ConsumeLayers(layers, method, -entry.QuantityChange);
        }
        return layers;
    }

    private static decimal ConsumeLayers(List<CostLayer> layers, InventoryCostingMethod method, decimal quantity)
    {
        var remaining = quantity;
        var value = 0m;
        while (remaining > 0)
        {
            var index = method == InventoryCostingMethod.Lifo ? layers.Count - 1 : 0;
            if (index < 0 || layers[index].Quantity <= 0)
                throw new InventoryPostingException("لایه‌های بهایابی با موجودی دفتر هم‌خوان نیستند؛ قطعی‌سازی متوقف شد تا کاردکس بازبینی شود.");
            var layer = layers[index];
            var used = Math.Min(remaining, layer.Quantity);
            value += used * layer.UnitCost;
            layer.Quantity -= used;
            remaining -= used;
            if (layer.Quantity == 0) layers.RemoveAt(index);
        }
        return decimal.Round(value, 4, MidpointRounding.AwayFromZero);
    }

    private static async Task ApplyInAsync(WorkshopDbContext db, InventoryDocument doc,
        InventoryDocumentLine line, int partId, int warehouseId, decimal quantity, decimal unitCost)
    {
        var stock = await GetOrCreateStockAsync(db, partId, warehouseId);
        var wasEmpty = stock.Quantity == 0;
        var value = decimal.Round(quantity * unitCost, 4, MidpointRounding.AwayFromZero);
        stock.Quantity += quantity; stock.InventoryValue += value; stock.UpdatedAt = DateTime.UtcNow;
        if (wasEmpty) stock.IsOpeningValueReviewed = true;
        db.InventoryLedgerEntries.Add(new InventoryLedgerEntry
        {
            Document = doc, DocumentLine = line, PartId = partId, WarehouseId = warehouseId,
            QuantityChange = quantity, UnitCost = unitCost, ValueChange = value,
            BalanceQuantityAfter = stock.Quantity, BalanceValueAfter = stock.InventoryValue
        });
    }

    private static async Task<InventoryStock> GetOrCreateStockAsync(WorkshopDbContext db, int partId, int warehouseId)
    {
        var stock = await db.InventoryStocks.FirstOrDefaultAsync(s => s.PartId == partId && s.WarehouseId == warehouseId);
        if (stock is not null) return stock;
        var warehouse = await db.Warehouses.FirstAsync(w => w.Id == warehouseId);
        var legacyQuantity = await db.Parts.Where(p => p.Id == partId).Select(p => p.StockQuantity).FirstAsync();
        if (warehouse.IsDefault && legacyQuantity != 0)
            throw new InventoryPostingException("ماندهٔ افتتاحیهٔ انبار پیش‌فرض ثبت نشده است؛ ابتدا مهاجرت و تطبیق موجودی را کامل کنید.");
        stock = new InventoryStock { PartId = partId, WarehouseId = warehouseId, Quantity = 0, InventoryValue = 0 };
        db.InventoryStocks.Add(stock);
        await db.SaveChangesAsync();
        return stock;
    }

    private static string? Clean(string? value, int max) => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(value.Trim().Length, max)];
}

public sealed class InventoryPostingException(string message) : Exception(message);
