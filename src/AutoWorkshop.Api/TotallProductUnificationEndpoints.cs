using AutoWorkshop.Domain;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

/// <summary>Read-only preflight. This endpoint never creates mappings or changes stock.</summary>
public static class TotallProductUnificationEndpoints
{
    private sealed record CatalogItem(int Id, string Code, string Name, string? Barcode);

    public static IEndpointRouteBuilder MapTotallProductUnificationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/totall-inventory/unification/dry-run", async (WorkshopDbContext db) =>
        {
            var legacyParts = await db.Parts.AsNoTracking()
                .Select(p => new { p.Id, p.Code, p.Name, p.Barcode, p.StockQuantity })
                .ToListAsync();
            var products = await db.TotallProducts.AsNoTracking()
                .Select(p => new CatalogItem(p.Id, p.Code, p.Name, p.Barcode))
                .ToListAsync();
            var totallStocks = await db.TotallInvStocks.AsNoTracking()
                .Select(s => new { s.ProductId, s.Quantity })
                .ToListAsync();
            var legacyStocks = await db.InventoryStocks.AsNoTracking()
                .Select(s => new { s.PartId, s.Quantity })
                .ToListAsync();

            static string? Key(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();
            var productsByCode = products.Where(p => Key(p.Code) is not null)
                .GroupBy(p => Key(p.Code)!).ToDictionary(g => g.Key, g => g.ToList());
            var productsByBarcode = products.Where(p => Key(p.Barcode) is not null)
                .GroupBy(p => Key(p.Barcode)!).ToDictionary(g => g.Key, g => g.ToList());
            var totalStockByProduct = totallStocks.GroupBy(s => s.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
            var result = new TotallProductUnificationDryRunDto
            {
                LegacyPartCount = legacyParts.Count,
                TotallProductCount = products.Count,
                LegacyStockRowCount = legacyStocks.Count,
                LegacyPartQuantityTotal = legacyParts.Sum(p => (decimal)p.StockQuantity),
                LegacyWarehouseQuantityTotal = legacyStocks.Sum(s => s.Quantity),
                TotallQuantityTotal = totallStocks.Sum(s => s.Quantity),
                OpenPartRequestCount = await db.PartRequests.AsNoTracking().CountAsync(r =>
                    r.Status == PartRequestStatus.Pending || r.Status == PartRequestStatus.Approved),
                PendingPartRequestCount = await db.PartRequests.AsNoTracking().CountAsync(r => r.Status == PartRequestStatus.Pending),
                ApprovedPartRequestCount = await db.PartRequests.AsNoTracking().CountAsync(r => r.Status == PartRequestStatus.Approved)
            };

            var mappedTargets = new HashSet<int>();
            var mappedProducts = new HashSet<int>();
            foreach (var part in legacyParts.OrderBy(p => p.Id))
            {
                var code = Key(part.Code);
                var barcode = Key(part.Barcode);
                var barcodeMatches = barcode is not null && productsByBarcode.TryGetValue(barcode, out var bMatches)
                    ? bMatches : new List<CatalogItem>();
                var codeMatches = code is not null && productsByCode.TryGetValue(code, out var cMatches)
                    ? cMatches : new List<CatalogItem>();

                // Work with IDs after union so barcode and code cannot silently select different products.
                var candidates = new Dictionary<int, (string MatchKey, string MatchStatus)>();
                foreach (var barcodeMatch in barcodeMatches)
                    candidates[barcodeMatch.Id] = ("Barcode", "Exact barcode");
                foreach (var codeMatch in codeMatches)
                    candidates.TryAdd(codeMatch.Id, ("Code", "Exact code"));

                if (candidates.Count == 0)
                {
                    result.UnmatchedLegacyPartCount++;
                    result.ReviewRows.Add(new TotallProductUnificationRowDto
                    {
                        LegacyPartId = part.Id, LegacyCode = part.Code, LegacyName = part.Name,
                        MatchStatus = "No exact code/barcode match", LegacyQuantity = part.StockQuantity,
                        TotallQuantity = 0
                    });
                    continue;
                }
                if (candidates.Count > 1)
                {
                    result.AmbiguousLegacyPartCount++;
                    foreach (var candidate in candidates.Keys)
                    {
                        var product = products.First(p => p.Id == candidate);
                        result.ReviewRows.Add(new TotallProductUnificationRowDto
                        {
                            LegacyPartId = part.Id, LegacyCode = part.Code, LegacyName = part.Name,
                            TotallProductId = product.Id, TotallCode = product.Code, TotallName = product.Name,
                            MatchStatus = "Ambiguous: barcode/code point to different products",
                            MatchKey = candidates[candidate].MatchKey, LegacyQuantity = part.StockQuantity,
                            TotallQuantity = totalStockByProduct.GetValueOrDefault(product.Id)
                        });
                    }
                    continue;
                }

                var (productId, match) = candidates.Single();
                var productMatch = products.First(p => p.Id == productId);
                if (!mappedTargets.Add(productId))
                {
                    result.DuplicateTargetCount++;
                    result.ReviewRows.Add(new TotallProductUnificationRowDto
                    {
                        LegacyPartId = part.Id, LegacyCode = part.Code, LegacyName = part.Name,
                        TotallProductId = productMatch.Id, TotallCode = productMatch.Code, TotallName = productMatch.Name,
                        MatchStatus = "Multiple legacy parts target the same Totall product",
                        MatchKey = match.MatchKey, LegacyQuantity = part.StockQuantity,
                        TotallQuantity = totalStockByProduct.GetValueOrDefault(productId)
                    });
                    continue;
                }

                mappedProducts.Add(productId);
                if (match.MatchKey == "Barcode") result.ExactBarcodeMatchCount++;
                else result.ExactCodeMatchCount++;
                var totallQuantity = totalStockByProduct.GetValueOrDefault(productId);
                if (part.StockQuantity != totallQuantity)
                {
                    result.MatchedQuantityDiscrepancyCount++;
                    result.ReviewRows.Add(new TotallProductUnificationRowDto
                    {
                        LegacyPartId = part.Id, LegacyCode = part.Code, LegacyName = part.Name,
                        TotallProductId = productMatch.Id, TotallCode = productMatch.Code, TotallName = productMatch.Name,
                        MatchStatus = "Matched but aggregate quantities differ; inspect warehouse-level balances",
                        MatchKey = match.MatchKey, LegacyQuantity = part.StockQuantity, TotallQuantity = totallQuantity
                    });
                }
            }
            result.UnmatchedTotallProductCount = products.Count - mappedProducts.Count;

            // The report is intentionally capped; summary counters above include all rows.
            result.ReviewRows = result.ReviewRows.Take(250).ToList();
            return Results.Ok(result);
        })
        .WithTags("Totall Inventory · unification")
        .WithSummary("Read-only preflight for AutoPro-to-Totall catalog and stock mapping")
        .WithDescription("No writes or migrations are performed. Requires the same warehouse role enforced for Totall endpoints.");

        return app;
    }
}
