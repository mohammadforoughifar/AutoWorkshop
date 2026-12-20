namespace AutoWorkshop.Domain;

public enum WorkshopJobStatus
{
    Active = 0,
    Deferred = 1
}

public enum WorkshopJobLineType
{
    Labor = 0,
    Part = 1
}

/// <summary>
/// یک «کار» برای گروه‌بندی اجرت و قطعات یک پذیرش. ردیف‌ها snapshot هستند؛
/// ثبت آن‌ها موجودی انبار یا درخواست قطعه را خودکار تغییر نمی‌دهد.
/// </summary>
public class WorkshopJob
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public Reception? Reception { get; set; }
    public int? WorkOrderId { get; set; }
    public WorkOrder? WorkOrder { get; set; }
    public int? RepairEstimateId { get; set; }
    public RepairEstimate? RepairEstimate { get; set; }
    public string Title { get; set; } = "";
    public string? Note { get; set; }
    public WorkshopJobStatus Status { get; set; } = WorkshopJobStatus.Active;
    public string? DeferredReason { get; set; }
    public int? SourceJobId { get; set; }
    public WorkshopJob? SourceJob { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeferredAt { get; set; }
    public DateTime? TransferredAt { get; set; }
    public List<WorkshopJobLine> Lines { get; set; } = new();
}

/// <summary>
/// قیمت/هزینهٔ برنامه‌ریزی‌شده و واقعی هر ردیف به‌صورت عددی ذخیره می‌شود.
/// ActualQuantity صفر یعنی هنوز مصرف/انجام واقعی برای این ردیف ثبت نشده است.
/// </summary>
public class WorkshopJobLine
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public WorkshopJob? Job { get; set; }
    public int? SourceEstimateLineId { get; set; }
    public int? SourceServiceId { get; set; }
    public int? SourcePartRequestId { get; set; }
    public int? SourceDviServiceId { get; set; }
    public int? PartId { get; set; }
    public WorkshopJobLineType LineType { get; set; } = WorkshopJobLineType.Labor;
    public string Category { get; set; } = "اجرت";
    public string Title { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal UnitCostPrice { get; set; }
    public int ActualQuantity { get; set; }
    public decimal ActualUnitPrice { get; set; }
    public decimal ActualUnitCostPrice { get; set; }
    public bool IsPriceLocked { get; set; }
    public bool IsTransferredSnapshot { get; set; }
}
