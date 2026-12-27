namespace AutoWorkshop.Domain;

public class InventoryStockReportDto
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public decimal TotalQuantity { get; set; }
    public decimal TotalValue { get; set; }
    public List<InventoryStockReportRowDto> Items { get; set; } = new();
}

public class InventoryStockReportRowDto
{
    public int PartId { get; set; }
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public string? Category { get; set; }
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal InventoryValue { get; set; }
    public decimal AverageUnitCost { get; set; }
    public InventoryCostingMethod CostingMethod { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal? MaxStock { get; set; }
    public bool IsLowStock { get; set; }
    public bool IsAboveMaxStock { get; set; }
    public bool IsOpeningValueReviewed { get; set; }
}

public class InventoryKardexReportDto
{
    public int PartId { get; set; }
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public decimal OpeningQuantity { get; set; }
    public decimal OpeningValue { get; set; }
    public decimal PeriodQuantityChange { get; set; }
    public decimal PeriodValueChange { get; set; }
    public decimal ClosingQuantity { get; set; }
    public decimal ClosingValue { get; set; }
    public List<InventoryKardexRowDto> Entries { get; set; } = new();
}

public class InventoryKardexRowDto
{
    public long LedgerEntryId { get; set; }
    public int DocumentId { get; set; }
    public string DocumentNumber { get; set; } = "";
    public InventoryDocumentKind DocumentKind { get; set; }
    public DateTime DocumentDate { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
    public decimal QuantityChange { get; set; }
    public decimal UnitCost { get; set; }
    public decimal ValueChange { get; set; }
    public string? BatchNumber { get; set; }
    public string? SerialNumber { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public decimal BalanceQuantity { get; set; }
    public decimal BalanceValue { get; set; }
}
