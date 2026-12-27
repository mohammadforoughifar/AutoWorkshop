namespace AutoWorkshop.Domain;

public class InventoryReconciliationReportDto
{
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public bool DataReconciled { get; set; }
    public int PartCount { get; set; }
    public int StockRowCount { get; set; }
    public int LedgerEntryCount { get; set; }
    public int DraftDocumentCount { get; set; }
    public int PostedDocumentCount { get; set; }
    public int LegacyDeliveredRequestsWithoutNewIssueDocument { get; set; }
    public decimal LegacyQuantityTotal { get; set; }
    public decimal InventoryStockQuantityTotal { get; set; }
    public decimal LedgerQuantityTotal { get; set; }
    public decimal InventoryValueTotal { get; set; }
    public List<string> BlockingIssues { get; set; } = new();
    public List<InventoryReconciliationRowDto> Differences { get; set; } = new();
}

public class InventoryReconciliationRowDto
{
    public int PartId { get; set; }
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public decimal LegacyPartQuantity { get; set; }
    public decimal StockQuantity { get; set; }
    public decimal LedgerQuantity { get; set; }
    public decimal StockValue { get; set; }
    public decimal LedgerValue { get; set; }
    public bool OpeningValueReviewed { get; set; }
    public List<string> Differences { get; set; } = new();
}
