namespace AutoWorkshop.Domain;

/// <summary>روش ارزش‌گذاری خروج؛ مقدار فعلی صرفاً تنظیم تعریف است و تا فاز اسناد در عملیات دخیل نیست.</summary>
public enum InventoryCostingMethod
{
    WeightedAverage = 0,
    Fifo = 1,
    Lifo = 2
}

/// <summary>ماهیت سندهای تعریف‌شدهٔ انبار؛ Posting در فاز بعد پیاده‌سازی می‌شود.</summary>
public enum InventoryDocumentKind
{
    Opening = 0,
    Receipt = 1,
    Issue = 2,
    Transfer = 3,
    Adjustment = 4,
    Return = 5
}

public enum InventoryDocumentStatus { Draft = 0, Posted = 1, Voided = 2 }

public class InventoryDocument
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public int DocumentTypeId { get; set; }
    public InventoryDocumentType? DocumentType { get; set; }
    public InventoryDocumentKind Kind { get; set; }
    public InventoryDocumentStatus Status { get; set; } = InventoryDocumentStatus.Draft;
    public DateTime DocumentDate { get; set; } = DateTime.UtcNow;
    public int? SourceWarehouseId { get; set; }
    public Warehouse? SourceWarehouse { get; set; }
    public int? DestinationWarehouseId { get; set; }
    public Warehouse? DestinationWarehouse { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
    /// <summary>پیوند سند معکوس‌کننده؛ سند اصلی immutable می‌ماند.</summary>
    public int? ReversalOfDocumentId { get; set; }
    public InventoryDocument? ReversalOfDocument { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? PostedBy { get; set; }
    public DateTime? PostedAt { get; set; }
    public List<InventoryDocumentLine> Lines { get; set; } = new();
}

public class InventoryDocumentLine
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public InventoryDocument? Document { get; set; }
    public int PartId { get; set; }
    public Part? Part { get; set; }
    public int? PartRequestId { get; set; }
    public PartRequest? PartRequest { get; set; }
    /// <summary>برای تعدیل signed است؛ در سایر انواع سند مقدار مثبت است.</summary>
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal? SalePriceSnapshot { get; set; }
    public string? BatchNumber { get; set; }
    public string? SerialNumber { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? Note { get; set; }
}

public class InventoryStock
{
    public int Id { get; set; }
    public int PartId { get; set; }
    public Part? Part { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public decimal Quantity { get; set; }
    public decimal InventoryValue { get; set; }
    public bool IsOpeningValueReviewed { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public decimal AverageUnitCost => Quantity == 0 ? 0 : InventoryValue / Quantity;
}

public class InventoryLedgerEntry
{
    public long Id { get; set; }
    public int DocumentId { get; set; }
    public InventoryDocument? Document { get; set; }
    public int? DocumentLineId { get; set; }
    public InventoryDocumentLine? DocumentLine { get; set; }
    public int PartId { get; set; }
    public int WarehouseId { get; set; }
    public decimal QuantityChange { get; set; }
    public decimal UnitCost { get; set; }
    public decimal ValueChange { get; set; }
    public decimal BalanceQuantityAfter { get; set; }
    public decimal BalanceValueAfter { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Warehouse
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public bool AllowNegativeStock { get; set; }
    public InventoryCostingMethod CostingMethod { get; set; } = InventoryCostingMethod.WeightedAverage;
    public bool IsDefault { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class PartCategory
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int? ParentId { get; set; }
    public PartCategory? Parent { get; set; }
    public List<PartCategory> Children { get; set; } = new();
    public int MinStockLevel { get; set; }
    public int? MaxStockLevel { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public List<Part> Parts { get; set; } = new();
}

public class InventoryDocumentType
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public InventoryDocumentKind Kind { get; set; }
    public bool RequiresSourceWarehouse { get; set; }
    public bool RequiresDestinationWarehouse { get; set; }
    public bool IsSystem { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

public class InventoryWarehouseDto
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public bool AllowNegativeStock { get; set; }
    public InventoryCostingMethod CostingMethod { get; set; }
    public bool IsDefault { get; set; }
}

public class InventoryCategoryDto
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int? ParentId { get; set; }
    public string? ParentName { get; set; }
    public int MinStockLevel { get; set; }
    public int? MaxStockLevel { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public int Depth { get; set; }
    public string FullPath { get; set; } = "";
    public List<InventoryCategoryDto> Children { get; set; } = new();
}

public class InventoryCategoryMoveInput
{
    public int? NewParentId { get; set; }
    public int SortOrder { get; set; }
}

public class InventoryDocumentTypeDto
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public InventoryDocumentKind Kind { get; set; }
    public bool RequiresSourceWarehouse { get; set; }
    public bool RequiresDestinationWarehouse { get; set; }
    public bool IsSystem { get; set; }
    public int SortOrder { get; set; }
}

public class WarehouseInput
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool AllowNegativeStock { get; set; }
    public InventoryCostingMethod CostingMethod { get; set; } = InventoryCostingMethod.WeightedAverage;
}

public class PartCategoryInput
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int? ParentId { get; set; }
    public int MinStockLevel { get; set; }
    public int? MaxStockLevel { get; set; }
    public int SortOrder { get; set; }
}
