namespace AutoWorkshop.Domain;

public class InventoryDocumentInput
{
    public int DocumentTypeId { get; set; }
    public DateTime DocumentDate { get; set; } = DateTime.UtcNow;
    public int? SourceWarehouseId { get; set; }
    public int? DestinationWarehouseId { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
    public List<InventoryDocumentLineInput> Lines { get; set; } = new();
}

public class InventoryDocumentLineInput
{
    public int PartId { get; set; }
    public int? PartRequestId { get; set; }
    /// <summary>برای تعدیل مقدار علامت‌دار است؛ برای بقیه اسناد باید مثبت باشد.</summary>
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal? SalePriceSnapshot { get; set; }
    public string? BatchNumber { get; set; }
    public string? SerialNumber { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? Note { get; set; }
}

public class InventoryDocumentDto
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public InventoryDocumentKind Kind { get; set; }
    public InventoryDocumentStatus Status { get; set; }
    public DateTime DocumentDate { get; set; }
    public int? SourceWarehouseId { get; set; }
    public string? SourceWarehouseName { get; set; }
    public int? DestinationWarehouseId { get; set; }
    public string? DestinationWarehouseName { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
    public int? ReversalOfDocumentId { get; set; }
    public int? ReversedByDocumentId { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string? PostedBy { get; set; }
    public DateTime? PostedAt { get; set; }
    public List<InventoryDocumentLineDto> Lines { get; set; } = new();
}

public class InventoryDocumentLineDto
{
    public int Id { get; set; }
    public int PartId { get; set; }
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public int? PartRequestId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal? SalePriceSnapshot { get; set; }
    public string? BatchNumber { get; set; }
    public string? SerialNumber { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? Note { get; set; }
}

public class PartRequestDeliveryInput
{
    public int? TotallWarehouseId { get; set; }
    public string? BatchNumber { get; set; }
    public List<string> SerialNumbers { get; set; } = new();
    public DateTime? ExpiryDate { get; set; }
}

public sealed class PartRequestTotallIssueResultDto
{
    public int PartRequestId { get; set; }
    public int DocumentId { get; set; }
    public string DocumentNumber { get; set; } = "";
    public DateTime DeliveredAt { get; set; }
}

public class InventoryDocumentReversalInput
{
    public string Reason { get; set; } = "";
}

public class InventoryOpeningValuationInput
{
    public decimal UnitCost { get; set; }
}

public class InventoryStockDto
{
    public int Id { get; set; }
    public int PartId { get; set; }
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal InventoryValue { get; set; }
    public decimal AverageUnitCost { get; set; }
    public bool IsOpeningValueReviewed { get; set; }
    public DateTime UpdatedAt { get; set; }
}
