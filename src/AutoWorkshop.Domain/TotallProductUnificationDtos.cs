namespace AutoWorkshop.Domain.TotallInventory;

/// <summary>Read-only preflight for linking legacy AutoPro Parts to the canonical Totall catalog.</summary>
public sealed class TotallProductUnificationDryRunDto
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public int LegacyPartCount { get; set; }
    public int TotallProductCount { get; set; }
    public int ExactBarcodeMatchCount { get; set; }
    public int ExactCodeMatchCount { get; set; }
    public int UnmatchedLegacyPartCount { get; set; }
    public int AmbiguousLegacyPartCount { get; set; }
    public int DuplicateTargetCount { get; set; }
    public int UnmatchedTotallProductCount { get; set; }
    public int LegacyStockRowCount { get; set; }
    public decimal LegacyPartQuantityTotal { get; set; }
    public decimal LegacyWarehouseQuantityTotal { get; set; }
    public decimal TotallQuantityTotal { get; set; }
    public int MatchedQuantityDiscrepancyCount { get; set; }
    public int OpenPartRequestCount { get; set; }
    public int PendingPartRequestCount { get; set; }
    public int ApprovedPartRequestCount { get; set; }
    public bool HasBlockingCatalogIssues => UnmatchedLegacyPartCount > 0 || AmbiguousLegacyPartCount > 0 || DuplicateTargetCount > 0;
    public bool HasStockDifferences => MatchedQuantityDiscrepancyCount > 0;
    public List<TotallProductUnificationRowDto> ReviewRows { get; set; } = new();
}

public sealed class TotallProductUnificationRowDto
{
    public int? LegacyPartId { get; set; }
    public string? LegacyCode { get; set; }
    public string? LegacyName { get; set; }
    public int? TotallProductId { get; set; }
    public string? TotallCode { get; set; }
    public string? TotallName { get; set; }
    public string MatchStatus { get; set; } = "";
    public string? MatchKey { get; set; }
    public decimal LegacyQuantity { get; set; }
    public decimal TotallQuantity { get; set; }
}

/// <summary>نتیجهٔ انتقال/همگام‌سازی کالاهای ERP به کاتالوگ قطعات تعمیرگاه.</summary>
public class ErpCatalogSyncResultDto
{
    public int Scanned { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Linked { get; set; }
    public int Skipped { get; set; }
    public List<string> Warnings { get; set; } = new();
}
