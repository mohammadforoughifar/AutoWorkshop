namespace AutoWorkshop.Domain;

public class InventoryCutoverReadinessDto
{
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public string DatabaseProvider { get; set; } = "Unknown";
    public bool IsSqlServer { get; set; }
    public bool DatabaseReachable { get; set; }
    public int AppliedMigrationCount { get; set; }
    public int PendingMigrationCount { get; set; }
    public int PartCount { get; set; }
    public int StockRowCount { get; set; }
    public int LedgerEntryCount { get; set; }
    public int PositiveUnreviewedStockCount { get; set; }
    public int NegativeLegacyPartCount { get; set; }
    public int DraftDocumentCount { get; set; }
    public bool PostingEnabled { get; set; }
    public bool CutoverCompletedFlag { get; set; }
    public bool FeatureFlagsConsistent { get; set; }
    public bool TechnicalPreflightPassed { get; set; }
    public bool ManualOperationalApprovalRequired { get; set; } = true;
    public bool DataChanged { get; set; }
    public List<InventoryCutoverCheckDto> Checks { get; set; } = new();
}

public class InventoryCutoverCheckDto
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public bool Passed { get; set; }
    public string Detail { get; set; } = "";
}
