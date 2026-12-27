namespace AutoWorkshop.Domain;

public class InventoryValuationRebuildInput
{
    public bool Apply { get; set; }
}

public class InventoryValuationRebuildResultDto
{
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public bool Applied { get; set; }
    public bool CanApply { get; set; }
    public int PostedDocumentCount { get; set; }
    public int LedgerEntryCount { get; set; }
    public int ChangedLedgerEntryCount { get; set; }
    public int ChangedDocumentLineCount { get; set; }
    public int ChangedStockCount { get; set; }
    public decimal CurrentInventoryValue { get; set; }
    public decimal RebuiltInventoryValue { get; set; }
    public List<string> BlockingIssues { get; set; } = new();
    public List<InventoryValuationRebuildChangeDto> SampleChanges { get; set; } = new();
}

public class InventoryValuationRebuildChangeDto
{
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public string WarehouseName { get; set; } = "";
    public string DocumentNumber { get; set; } = "";
    public decimal OldUnitCost { get; set; }
    public decimal NewUnitCost { get; set; }
    public decimal OldValueChange { get; set; }
    public decimal NewValueChange { get; set; }
}
