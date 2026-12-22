namespace AutoWorkshop.Domain;

public class WorkStationChecklistTemplateItem
{
    public string Section { get; set; } = "عمومی";
    public string Title { get; set; } = "";
    public bool IsRequired { get; set; } = true;
}

public class WorkStationChecklistTemplateRequest
{
    public List<WorkStationChecklistTemplateItem> Items { get; set; } = new();
}

public class WorkOrderChecklistItemDto
{
    public int Id { get; set; }
    public string Section { get; set; } = "عمومی";
    public string Title { get; set; } = "";
    public bool IsRequired { get; set; } = true;
    public int SortOrder { get; set; }
    public WorkChecklistResult Result { get; set; } = WorkChecklistResult.NotChecked;
    public string? Notes { get; set; }
    public string? CheckedBy { get; set; }
    public DateTime? CheckedAt { get; set; }
    public List<string> Photos { get; set; } = new();
}

public class WorkOrderChecklistItemInput
{
    public int Id { get; set; }
    public WorkChecklistResult Result { get; set; }
    public string? Notes { get; set; }
}

public class UpdateWorkOrderChecklistRequest
{
    public string? TechnicianName { get; set; }
    public int? TechnicianId { get; set; }
    public List<WorkOrderChecklistItemInput> Items { get; set; } = new();
}

public class ReviewWorkOrderChecklistRequest
{
    public bool Approved { get; set; }
    public string InspectorName { get; set; } = "";
    public string? Notes { get; set; }
}

public class DviInspectionDto
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string InspectorName { get; set; } = "";
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<DviInspectionItemDto> Items { get; set; } = new();
}

public class DviInspectionItemDto
{
    public int Id { get; set; }
    public int InspectionId { get; set; }
    public string Section { get; set; } = "";
    public string Title { get; set; } = "";
    public DviResult Result { get; set; }
    public string? Notes { get; set; }
    public int SortOrder { get; set; }
    public int? DamageMarkerId { get; set; }
    public string? DamageMarkerTitle { get; set; }
    public List<DamagePhotoDto> Photos { get; set; } = new();
    public DviDisposition Disposition { get; set; }
    public string? DispositionNote { get; set; }
    public int? EstimateLineId { get; set; }
    public List<DviServiceDto> Services { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class DviServiceDto
{
    public int Id { get; set; }
    public int InspectionItemId { get; set; }
    public int ReceptionId { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public DviServiceStatus Status { get; set; }
    public string? Reason { get; set; }
    public int? EstimateLineId { get; set; }
    public int? WorkshopJobId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class DviInspectionSummaryDto
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string InspectorName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int ItemCount { get; set; }
    public int FailedCount { get; set; }
    public int DeferredCount { get; set; }
    public int RejectedCount { get; set; }
}

public class DviVehicleDto
{
    public List<DviInspectionSummaryDto> Inspections { get; set; } = new();
    public List<DviServiceDto> Services { get; set; } = new();
}

public class CreateDviInspectionRequest
{
    public string InspectorName { get; set; } = "";
    public string? Notes { get; set; }
    public List<DviInspectionItemInput> Items { get; set; } = new();
}

public class UpdateDviInspectionRequest
{
    public string InspectorName { get; set; } = "";
    public string? Notes { get; set; }
    public List<DviInspectionItemInput> Items { get; set; } = new();
}

public class DviInspectionItemInput
{
    public int Id { get; set; }
    public string Section { get; set; } = "";
    public string Title { get; set; } = "";
    public DviResult Result { get; set; } = DviResult.NotChecked;
    public string? Notes { get; set; }
    public int SortOrder { get; set; }
    public int? DamageMarkerId { get; set; }
}

public class UpdateDviItemRequest
{
    public DviResult Result { get; set; } = DviResult.NotChecked;
    public string? Notes { get; set; }
    public int? DamageMarkerId { get; set; }
}

public class DviDispositionRequest
{
    public DviDisposition Disposition { get; set; } = DviDisposition.None;
    public string? Reason { get; set; }
    public string? Title { get; set; }
    public string Category { get; set; } = "سایر";
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
}

public class DviEstimateLineRequest
{
    public int? PartId { get; set; }
    public string Category { get; set; } = "اجرت";
    public string Title { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
}

public class DviServiceJobRequest
{
    public string? Note { get; set; }
}
