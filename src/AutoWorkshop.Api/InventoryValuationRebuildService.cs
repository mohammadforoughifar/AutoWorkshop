using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Data;

namespace AutoWorkshop.Api;

public static class InventoryValuationRebuildService
{
    private readonly record struct StockKey(int PartId, int WarehouseId);
    private readonly record struct LedgerKey(int DocumentLineId, int WarehouseId);

    private sealed class State
    {
        public decimal Quantity { get; set; }
        public decimal Value { get; set; }
        public List<Layer> Layers { get; } = new();
    }

    private sealed class Layer(decimal quantity, decimal unitCost)
    {
        public decimal Quantity { get; set; } = quantity;
        public decimal UnitCost { get; } = unitCost;
    }

    private sealed record ExpectedEntry(
        InventoryDocumentLine Line, InventoryDocument Document, int PartId, int WarehouseId,
        decimal QuantityChange, decimal UnitCost, decimal ValueChange, decimal BalanceQuantity, decimal BalanceValue);

    public static async Task<InventoryValuationRebuildResultDto> RebuildAsync(
        WorkshopDbContext db, bool apply)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        var transaction = ownsTransaction ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable) : null;
        try
        {
            var result = new InventoryValuationRebuildResultDto { Applied = false };
            var documentsQuery = db.InventoryDocuments
                .Where(d => d.Status == InventoryDocumentStatus.Posted)
                .Include(d => d.Lines).ThenInclude(l => l.Part)
                .OrderBy(d => d.DocumentDate).ThenBy(d => d.Id);
            var documents = apply ? await documentsQuery.ToListAsync() : await documentsQuery.AsNoTracking().ToListAsync();
            var warehouses = await db.Warehouses.AsNoTracking().ToDictionaryAsync(w => w.Id);
            var stocks = apply
                ? await db.InventoryStocks.ToListAsync()
                : await db.InventoryStocks.AsNoTracking().ToListAsync();
            var ledger = apply
                ? await db.InventoryLedgerEntries.ToListAsync()
                : await db.InventoryLedgerEntries.AsNoTracking().ToListAsync();

            result.PostedDocumentCount = documents.Count;
            result.LedgerEntryCount = ledger.Count;
            result.CurrentInventoryValue = stocks.Sum(s => s.InventoryValue);
            var expected = new List<ExpectedEntry>();
            var states = new Dictionary<StockKey, State>();
            var methods = warehouses.ToDictionary(p => p.Key, p => p.Value.CostingMethod);

            State GetState(int partId, int warehouseId)
            {
                var key = new StockKey(partId, warehouseId);
                if (!states.TryGetValue(key, out var state)) states[key] = state = new State();
                return state;
            }

            void AddMovement(InventoryDocumentLine line, InventoryDocument document, int warehouseId, decimal quantity, decimal unitCost)
            {
                if (quantity <= 0) throw new InventoryPostingException("بازسازی با مقدار ورودی نامعتبر متوقف شد.");
                var state = GetState(line.PartId, warehouseId);
                var value = decimal.Round(quantity * unitCost, 4, MidpointRounding.AwayFromZero);
                state.Quantity += quantity;
                state.Value = decimal.Round(state.Value + value, 4, MidpointRounding.AwayFromZero);
                if (methods[warehouseId] is InventoryCostingMethod.Fifo or InventoryCostingMethod.Lifo)
                    state.Layers.Add(new Layer(quantity, unitCost));
                expected.Add(new ExpectedEntry(line, document, line.PartId, warehouseId, quantity, unitCost,
                    value, state.Quantity, state.Value));
            }

            decimal RemoveMovement(InventoryDocumentLine line, InventoryDocument document, int warehouseId, decimal quantity)
            {
                if (quantity <= 0) throw new InventoryPostingException("بازسازی با مقدار خروج نامعتبر متوقف شد.");
                var state = GetState(line.PartId, warehouseId);
                if (state.Quantity < quantity)
                    throw new InventoryPostingException($"بازسازی بر اساس تاریخ سند به موجودی منفی می‌رسد: {line.Part?.Code} / انبار {warehouseId}.");

                decimal value;
                var method = methods[warehouseId];
                if (method == InventoryCostingMethod.WeightedAverage)
                {
                    var cost = state.Quantity == 0 ? 0 : decimal.Round(state.Value / state.Quantity, 4, MidpointRounding.AwayFromZero);
                    value = decimal.Round(quantity * cost, 4, MidpointRounding.AwayFromZero);
                }
                else
                {
                    value = Consume(state.Layers, method, quantity);
                }

                var unitCost = decimal.Round(value / quantity, 4, MidpointRounding.AwayFromZero);
                state.Quantity -= quantity;
                state.Value = decimal.Round(state.Value - value, 4, MidpointRounding.AwayFromZero);
                if (state.Quantity == 0) state.Value = 0;
                expected.Add(new ExpectedEntry(line, document, line.PartId, warehouseId, -quantity, unitCost,
                    -value, state.Quantity, state.Value));
                return unitCost;
            }

            foreach (var document in documents)
            {
                if (document.Lines.Count == 0)
                    result.BlockingIssues.Add($"سند قطعی {document.Number} سطر ندارد.");
                foreach (var line in document.Lines.OrderBy(l => l.Id))
                {
                    if ((document.Kind == InventoryDocumentKind.Adjustment && line.Quantity == 0)
                        || (document.Kind != InventoryDocumentKind.Adjustment && line.Quantity <= 0)
                        || line.UnitCost < 0)
                    {
                        result.BlockingIssues.Add($"مقدار یا بهای سطر {line.Id} در سند {document.Number} معتبر نیست.");
                        continue;
                    }
                    switch (document.Kind)
                    {
                        case InventoryDocumentKind.Opening:
                        case InventoryDocumentKind.Receipt:
                        case InventoryDocumentKind.Return:
                            if (!document.DestinationWarehouseId.HasValue || !warehouses.ContainsKey(document.DestinationWarehouseId.Value))
                                result.BlockingIssues.Add($"انبار مقصد سند {document.Number} معتبر نیست.");
                            else AddMovement(line, document, document.DestinationWarehouseId.Value, Math.Abs(line.Quantity), line.UnitCost);
                            break;
                        case InventoryDocumentKind.Issue:
                            if (!document.SourceWarehouseId.HasValue || !warehouses.ContainsKey(document.SourceWarehouseId.Value))
                                result.BlockingIssues.Add($"انبار مبدأ سند {document.Number} معتبر نیست.");
                            else _ = RemoveMovement(line, document, document.SourceWarehouseId.Value, Math.Abs(line.Quantity));
                            break;
                        case InventoryDocumentKind.Transfer:
                            if (!document.SourceWarehouseId.HasValue || !document.DestinationWarehouseId.HasValue
                                || !warehouses.ContainsKey(document.SourceWarehouseId.Value) || !warehouses.ContainsKey(document.DestinationWarehouseId.Value))
                            {
                                result.BlockingIssues.Add($"انبارهای سند انتقال {document.Number} معتبر نیستند.");
                                break;
                            }
                            var transferCost = RemoveMovement(line, document, document.SourceWarehouseId.Value, Math.Abs(line.Quantity));
                            AddMovement(line, document, document.DestinationWarehouseId.Value, Math.Abs(line.Quantity), transferCost);
                            break;
                        case InventoryDocumentKind.Adjustment:
                            if (!document.DestinationWarehouseId.HasValue || !warehouses.ContainsKey(document.DestinationWarehouseId.Value))
                            {
                                result.BlockingIssues.Add($"انبار تعدیل سند {document.Number} معتبر نیست.");
                                break;
                            }
                            if (line.Quantity > 0) AddMovement(line, document, document.DestinationWarehouseId.Value, line.Quantity, line.UnitCost);
                            else _ = RemoveMovement(line, document, document.DestinationWarehouseId.Value, Math.Abs(line.Quantity));
                            break;
                        default:
                            result.BlockingIssues.Add($"ماهیت سند {document.Number} قابل بازسازی نیست.");
                            break;
                    }
                }
            }

            if (result.BlockingIssues.Count > 0) return result;

            var expectedByKey = new Dictionary<LedgerKey, ExpectedEntry>();
            foreach (var item in expected)
            {
                var key = new LedgerKey(item.Line.Id, item.WarehouseId);
                if (!expectedByKey.TryAdd(key, item))
                    result.BlockingIssues.Add($"چند گردش برای سطر {item.Line.Id} و انبار {item.WarehouseId} ساخته شد؛ بازسازی مبهم است.");
            }
            var ledgerByKey = new Dictionary<LedgerKey, InventoryLedgerEntry>();
            foreach (var entry in ledger)
            {
                if (!entry.DocumentLineId.HasValue)
                {
                    result.BlockingIssues.Add($"ردیف دفتر {entry.Id} به سطر سند متصل نیست.");
                    continue;
                }
                var key = new LedgerKey(entry.DocumentLineId.Value, entry.WarehouseId);
                if (!ledgerByKey.TryAdd(key, entry)) result.BlockingIssues.Add($"ردیف دفتر تکراری برای سطر {entry.DocumentLineId} و انبار {entry.WarehouseId}.");
                if (!expectedByKey.ContainsKey(key)) result.BlockingIssues.Add($"ردیف دفتر {entry.Id} با سند قطعی متناظر نیست.");
            }
            foreach (var key in expectedByKey.Keys)
                if (!ledgerByKey.ContainsKey(key)) result.BlockingIssues.Add($"گردش دفتر سطر {key.DocumentLineId} و انبار {key.WarehouseId} پیدا نشد.");

            var stocksByKey = stocks.ToDictionary(s => new StockKey(s.PartId, s.WarehouseId));
            var legacyQuantities = await db.Parts.AsNoTracking().Select(p => new { p.Id, p.StockQuantity }).ToListAsync();
            var quantitiesByPart = stocks.GroupBy(s => s.PartId).ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity));
            foreach (var part in legacyQuantities)
                if (quantitiesByPart.GetValueOrDefault(part.Id) != part.StockQuantity)
                    result.BlockingIssues.Add($"جمع موجودی چندانباره با موجودی legacy کالا {part.Id} برابر نیست؛ rebuild ارزشی اعمال نشد.");
            foreach (var stock in stocks)
            {
                var state = states.GetValueOrDefault(new StockKey(stock.PartId, stock.WarehouseId)) ?? new State();
                if (state.Quantity != stock.Quantity)
                    result.BlockingIssues.Add($"مقدار بازسازی‌شده با ماندهٔ کالا {stock.PartId} در انبار {stock.WarehouseId} برابر نیست؛ این ابزار فقط ارزش را بازسازی می‌کند.");
                if (stock.Quantity == 0 && stock.InventoryValue != 0)
                    result.BlockingIssues.Add($"ماندهٔ صفر با ارزش غیرصفر برای کالا {stock.PartId} در انبار {stock.WarehouseId} وجود دارد.");
                if (stock.Quantity > 0 && !stock.IsOpeningValueReviewed)
                    result.BlockingIssues.Add($"ارزش افتتاحیهٔ کالا {stock.PartId} در انبار {stock.WarehouseId} هنوز بازبینی نشده است.");
            }
            foreach (var (key, state) in states)
            {
                if (!stocksByKey.ContainsKey(key))
                    result.BlockingIssues.Add($"ردیف موجودی کالا {key.PartId} در انبار {key.WarehouseId} وجود ندارد.");
                result.RebuiltInventoryValue += state.Value;
            }
            if (result.BlockingIssues.Count > 0) return result;

            var changedLines = new HashSet<int>();
            foreach (var (key, expectedEntry) in expectedByKey)
            {
                var current = ledgerByKey[key];
                if (current.UnitCost != expectedEntry.UnitCost || current.ValueChange != expectedEntry.ValueChange
                    || current.BalanceQuantityAfter != expectedEntry.BalanceQuantity || current.BalanceValueAfter != expectedEntry.BalanceValue)
                {
                    result.ChangedLedgerEntryCount++;
                    var part = expectedEntry.Line.Part;
                    if (result.SampleChanges.Count < 100)
                        result.SampleChanges.Add(new InventoryValuationRebuildChangeDto
                        {
                            PartCode = part?.Code ?? "", PartName = part?.Name ?? "",
                            WarehouseName = warehouses[expectedEntry.WarehouseId].Name,
                            DocumentNumber = expectedEntry.Document.Number,
                            OldUnitCost = current.UnitCost, NewUnitCost = expectedEntry.UnitCost,
                            OldValueChange = current.ValueChange, NewValueChange = expectedEntry.ValueChange
                        });
                }
                current.UnitCost = expectedEntry.UnitCost;
                current.QuantityChange = expectedEntry.QuantityChange;
                current.ValueChange = expectedEntry.ValueChange;
                current.BalanceQuantityAfter = expectedEntry.BalanceQuantity;
                current.BalanceValueAfter = expectedEntry.BalanceValue;
                if (expectedEntry.Line.UnitCost != expectedEntry.UnitCost)
                {
                    expectedEntry.Line.UnitCost = expectedEntry.UnitCost;
                    changedLines.Add(expectedEntry.Line.Id);
                }
            }
            result.ChangedDocumentLineCount = changedLines.Count;

            foreach (var stock in stocks)
            {
                var state = states.GetValueOrDefault(new StockKey(stock.PartId, stock.WarehouseId));
                var rebuiltValue = state?.Value ?? 0;
                if (stock.InventoryValue != rebuiltValue)
                {
                    result.ChangedStockCount++;
                    stock.InventoryValue = rebuiltValue;
                    stock.UpdatedAt = DateTime.UtcNow;
                }
            }

            result.CanApply = true;
            if (apply)
            {
                await db.SaveChangesAsync();
                if (ownsTransaction) await transaction!.CommitAsync();
                result.Applied = true;
            }
            return result;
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

    private static decimal Consume(List<Layer> layers, InventoryCostingMethod method, decimal quantity)
    {
        var remaining = quantity;
        var value = 0m;
        while (remaining > 0)
        {
            var index = method == InventoryCostingMethod.Lifo ? layers.Count - 1 : 0;
            if (index < 0 || layers[index].Quantity <= 0)
                throw new InventoryPostingException("لایه‌های ورودی برای بازسازی FIFO/LIFO کافی نیستند.");
            var layer = layers[index];
            var used = Math.Min(remaining, layer.Quantity);
            value += used * layer.UnitCost;
            layer.Quantity -= used;
            remaining -= used;
            if (layer.Quantity == 0) layers.RemoveAt(index);
        }
        return decimal.Round(value, 4, MidpointRounding.AwayFromZero);
    }
}
