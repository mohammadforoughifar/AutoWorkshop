namespace AutoWorkshop.Domain;

public class WorkshopJobLineDto
{
    public int Id { get; set; }
    public int? SourceEstimateLineId { get; set; }
    public int? SourceServiceId { get; set; }
    public int? SourcePartRequestId { get; set; }
    public int? SourceDviServiceId { get; set; }
    public int? PartId { get; set; }
    public WorkshopJobLineType LineType { get; set; }
    public string Category { get; set; } = "";
    public string Title { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitCostPrice { get; set; }
    public int ActualQuantity { get; set; }
    public decimal ActualUnitPrice { get; set; }
    public decimal ActualUnitCostPrice { get; set; }
    public bool IsPriceLocked { get; set; }
    public bool IsTransferredSnapshot { get; set; }

    public decimal LineRevenue => Quantity * UnitPrice;
    public decimal LineCost => Quantity * UnitCostPrice;
    public decimal PlannedGrossProfit => LineRevenue - LineCost;
    public decimal ActualRevenue => ActualQuantity * ActualUnitPrice;
    public decimal ActualCost => ActualQuantity * ActualUnitCostPrice;
    public decimal ActualGrossProfit => ActualRevenue - ActualCost;
}

public class WorkshopJobDto
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public int? WorkOrderId { get; set; }
    public int? RepairEstimateId { get; set; }
    public int? SourceJobId { get; set; }
    public string Title { get; set; } = "";
    public string? Note { get; set; }
    public WorkshopJobStatus Status { get; set; }
    public string? DeferredReason { get; set; }
    public List<WorkshopJobLineDto> Lines { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime? DeferredAt { get; set; }
    public DateTime? TransferredAt { get; set; }

    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public string? WorkStationName { get; set; }
    public int? EstimateRevision { get; set; }

    // مبالغ برنامه‌ریزی‌شده؛ از ردیف‌های ذخیره‌شده محاسبه می‌شوند.
    public decimal LaborRevenue => Lines.Where(l => l.LineType == WorkshopJobLineType.Labor).Sum(l => l.LineRevenue);
    public decimal PartsRevenue => Lines.Where(l => l.LineType == WorkshopJobLineType.Part).Sum(l => l.LineRevenue);
    public decimal LaborCost => Lines.Where(l => l.LineType == WorkshopJobLineType.Labor).Sum(l => l.LineCost);
    public decimal PartsCost => Lines.Where(l => l.LineType == WorkshopJobLineType.Part).Sum(l => l.LineCost);
    public decimal Revenue => LaborRevenue + PartsRevenue;
    public decimal GrossProfit => Revenue - LaborCost - PartsCost;
    public decimal PlannedRevenue => Revenue;
    public decimal PlannedLaborCost => LaborCost;
    public decimal PlannedPartsCost => PartsCost;
    public decimal PlannedGrossProfit => GrossProfit;

    // مبالغ واقعی؛ فقط تعداد/قیمت/هزینهٔ واقعی ثبت‌شده در ردیف‌ها حساب می‌شود.
    public decimal ActualLaborRevenue => Lines.Where(l => l.LineType == WorkshopJobLineType.Labor).Sum(l => l.ActualRevenue);
    public decimal ActualPartsRevenue => Lines.Where(l => l.LineType == WorkshopJobLineType.Part).Sum(l => l.ActualRevenue);
    public decimal ActualRevenue => ActualLaborRevenue + ActualPartsRevenue;
    public decimal ActualLaborCost => Lines.Where(l => l.LineType == WorkshopJobLineType.Labor).Sum(l => l.ActualCost);
    public decimal ActualPartsCost => Lines.Where(l => l.LineType == WorkshopJobLineType.Part).Sum(l => l.ActualCost);
    public decimal ActualGrossProfit => ActualRevenue - ActualLaborCost - ActualPartsCost;

    public int ServiceCount => Lines.Count(l => l.LineType == WorkshopJobLineType.Labor);
    public int PartRequestCount => Lines.Count(l => l.LineType == WorkshopJobLineType.Part);
    public bool IsTransferred => TransferredAt is not null;
}

public class WorkshopJobSummaryDto
{
    public int Total { get; set; }
    public int Active { get; set; }
    public int Deferred { get; set; }
    public decimal PlannedRevenue { get; set; }
    public decimal PlannedGrossProfit { get; set; }
    public decimal ActualRevenue { get; set; }
    public decimal ActualGrossProfit { get; set; }
}

public class WorkshopJobLineInput
{
    // در به‌روزرسانی، شناسه ردیف موجود است؛ هنگام ساخت کار مقدار آن صفر/نادیده گرفته می‌شود.
    public int Id { get; set; }
    public WorkshopJobLineType LineType { get; set; } = WorkshopJobLineType.Labor;
    public int? PartId { get; set; }
    public string Category { get; set; } = "";
    public string Title { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal UnitCostPrice { get; set; }
    public int ActualQuantity { get; set; }
    public decimal? ActualUnitPrice { get; set; }
    public decimal? ActualUnitCostPrice { get; set; }
}

public class CreateWorkshopJobRequest
{
    public int ReceptionId { get; set; }
    public string Title { get; set; } = "";
    public string? Note { get; set; }
    public int? WorkOrderId { get; set; }
    public int? RepairEstimateId { get; set; }
    public List<int> EstimateLineIds { get; set; } = new();
    public List<int> ServiceIds { get; set; } = new();
    public List<int> PartRequestIds { get; set; } = new();
    public List<WorkshopJobLineInput> ManualLines { get; set; } = new();
}

public class UpdateWorkshopJobRequest
{
    public string? Title { get; set; }
    public string? Note { get; set; }
    public List<WorkshopJobLineInput> Lines { get; set; } = new();
    public List<int> RemoveLineIds { get; set; } = new();
    public List<WorkshopJobLineInput> NewLines { get; set; } = new();
}

public class DeferWorkshopJobRequest
{
    public string? Reason { get; set; }
}

public class TransferWorkshopJobRequest
{
    // اگر مقصد داده نشود، یک snapshot فعال جدید برای همین پذیرش ساخته می‌شود.
    public int? TargetWorkOrderId { get; set; }
    public int? TargetEstimateId { get; set; }
    public string? Note { get; set; }
}

public class TransferWorkshopJobResult
{
    public WorkshopJobDto Job { get; set; } = new();
    public int SourceJobId { get; set; }
}
