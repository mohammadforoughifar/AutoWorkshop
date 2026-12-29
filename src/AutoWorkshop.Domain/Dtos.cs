namespace AutoWorkshop.Domain;

// ---------- ورودی‌ها ----------
public class DamagePhotoInput
{
    public string Url { get; set; } = "";
    public string? OriginalFileName { get; set; }
}

public class DamagePhotoDto
{
    public int Id { get; set; }
    public string Url { get; set; } = "";
    public string? OriginalFileName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class DamageMarkerInput
{
    public int Id { get; set; } // در ویرایش پرونده موجود استفاده می‌شود
    public double X { get; set; } public double Y { get; set; } public double Z { get; set; }
    public double NormalX { get; set; } public double NormalY { get; set; } public double NormalZ { get; set; }
    public string BodyPart { get; set; } = "";
    public string ViewName { get; set; } = "";
    public DamageType DamageType { get; set; }
    public DamageSeverity Severity { get; set; }
    public string? Description { get; set; }
    public List<DamagePhotoInput> Photos { get; set; } = new();
}

public class IssueInput
{
    public IssueSource Source { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
}

public class CreateReceptionRequest
{
    // خودرو (اگر پلاک قبلا باشد، همان خودرو استفاده و سوابقش ادامه پیدا می‌کند)
    public string PlateNumber { get; set; } = "";
    public string? Vin { get; set; }
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public int? ProductionYear { get; set; }
    public string? Color { get; set; }
    // مالک/مراجعه‌کننده فعلی
    public string OwnerFullName { get; set; } = "";
    public string OwnerMobile { get; set; } = "";
    public string? OwnerNationalCode { get; set; }
    // پذیرش
    public int MileageKm { get; set; }
    public ReceptionType Type { get; set; } = ReceptionType.Standard;
    public int? RelatedReceptionId { get; set; }
    public ComebackReason? ComebackReason { get; set; }
    public string? ComebackDescription { get; set; }
    public int FuelLevelPercent { get; set; } = 50;
    public string CustomerDescription { get; set; } = "";
    public List<string> AccompanyingItems { get; set; } = new();
    public List<DamageMarkerInput> DamageMarkers { get; set; } = new();
    public List<IssueInput> Issues { get; set; } = new();
}

// ---------- خروجی‌ها ----------
public class OwnerDto
{
    public int CustomerId { get; set; }
    public string FullName { get; set; } = "";
    public string Mobile { get; set; } = "";
    public DateTime FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public bool IsCurrent { get; set; }
    public string? TransferNote { get; set; }
}

public class VehicleSummaryDto
{
    public int Id { get; set; }
    public string PlateNumber { get; set; } = "";
    public string? Vin { get; set; }
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public int? ProductionYear { get; set; }
    public string? Color { get; set; }
    public string? CurrentOwnerName { get; set; }
    public string? CurrentOwnerMobile { get; set; }
    public int ReceptionCount { get; set; }
    public DateTime? LastEntryAt { get; set; }
}

public class VehicleDetailDto : VehicleSummaryDto
{
    public List<OwnerDto> Owners { get; set; } = new();
    public List<ReceptionSummaryDto> Receptions { get; set; } = new();
    public List<VehicleShortageSummary> Shortages { get; set; } = new();
}

public class MarkerDto : DamageMarkerInput
{
    public DateTime CreatedAt { get; set; }
    public List<DamagePhotoDto> PhotoDetails { get; set; } = new();
}

public class IssueDto : IssueInput
{
    public int Id { get; set; }
    public IssueStatus Status { get; set; }
}

public class ReceptionSummaryDto
{
    public int Id { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public int VehicleId { get; set; }
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public DateTime EntryAt { get; set; }
    public ReceptionStatus Status { get; set; }
    public int MileageKm { get; set; }
    public int MarkerCount { get; set; }
    public ReceptionType Type { get; set; }
    public int? RelatedReceptionId { get; set; }
    public string? RelatedReceptionNumber { get; set; }
    public ComebackReason? ComebackReason { get; set; }
    public string? ComebackDescription { get; set; }
}

public class ReceptionDetailDto : ReceptionSummaryDto
{
    public DateTime? ExitAt { get; set; }
    public string? Vin { get; set; }
    public string? Color { get; set; }
    public string OwnerMobile { get; set; } = "";
    public int FuelLevelPercent { get; set; }
    public string CustomerDescription { get; set; } = "";
    public List<string> AccompanyingItems { get; set; } = new();
    public List<MarkerDto> DamageMarkers { get; set; } = new();
    public List<IssueDto> Issues { get; set; } = new();
}

// ---------- ایستگاه‌های کاری (گام ۲) ----------
public class WorkStationDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public int WaitingCount { get; set; }
    public int InProgressCount { get; set; }
    public int DoneCount { get; set; }
}

public class ServiceDto
{
    public int Id { get; set; }
    public string ServiceTitle { get; set; } = "";
    public string? Description { get; set; }
    public decimal LaborCost { get; set; }
    public int DurationMinutes { get; set; }
    public DateTime PerformedAt { get; set; }
}

public class WorkOrderDto
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public ReceptionStatus ReceptionStatus { get; set; }
    public int WorkStationId { get; set; }
    public string WorkStationName { get; set; } = "";
    public int? TechnicianId { get; set; }
    public WorkOrderStatus Status { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? TechnicianName { get; set; }
    public WorkOrderChecklistQcStatus ChecklistQcStatus { get; set; }
    public string? ChecklistQcReviewedBy { get; set; }
    public DateTime? ChecklistQcReviewedAt { get; set; }
    public string? ChecklistQcReviewNote { get; set; }
    public List<WorkOrderChecklistItemDto> StationChecklist { get; set; } = new();
    public List<ServiceDto> Services { get; set; } = new();
    public List<PartRequestDto> PartRequests { get; set; } = new();
    public decimal TotalLaborCost => Services.Sum(s => s.LaborCost);
    public int TotalDurationMinutes => Services.Sum(s => s.DurationMinutes);
}

public class AssignWorkOrderRequest
{
    public int WorkStationId { get; set; }
    public string? TechnicianName { get; set; }
    public int? TechnicianId { get; set; }
}

public class AddServiceRequest
{
    public string ServiceTitle { get; set; } = "";
    public string? Description { get; set; }
    public decimal LaborCost { get; set; }
    public int DurationMinutes { get; set; }
}

public class ChangeWorkOrderStatusRequest
{
    public WorkOrderStatus Status { get; set; }
    public string? TechnicianName { get; set; }
    public int? TechnicianId { get; set; }
}

public class VehicleShortageSummary
{
    public int Id { get; set; }
    public string PartName { get; set; } = "";
    public int MissingQuantity { get; set; }
    public ShortageDecision Decision { get; set; }
    public ShortageStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string ReceptionNumber { get; set; } = "";
}

// ---------- انبار و درخواست قطعه (گام ۳) ----------
public class PartDto
{
    public int Id { get; set; }
    /// <summary>شناسهٔ کالای ERP که این قطعه بازتاب آن است (تهی = قطعهٔ دستی).</summary>
    public int? TotallProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Category { get; set; }
    public string? Brand { get; set; }
    public string? FitsFor { get; set; }
    public string? Location { get; set; }
    public string? Unit { get; set; }
    public string? EnName { get; set; }
    public string? SecondUnit { get; set; }
    public decimal? UnitFactor { get; set; }
    public string? Model { get; set; }
    public string? PartNumber { get; set; }
    public string? Barcode { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public int MinStockLevel { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal MaxStock { get; set; }
    public decimal MinOrderQty { get; set; }
    public bool TrackBatch { get; set; }
    public bool TrackSerial { get; set; }
    public bool TrackExpiry { get; set; }
    public int? ShelfLifeDays { get; set; }
    public decimal? Weight { get; set; }
    public decimal? Length { get; set; }
    public decimal? Width { get; set; }
    public decimal? Height { get; set; }
    public string? Description { get; set; }
    public string? Note { get; set; }
    public bool IsActive { get; set; }
    public int StockQuantity { get; set; }
    public int? CategoryId { get; set; }
    public bool IsLowStock => StockQuantity <= (ReorderPoint > 0 ? ReorderPoint : MinStockLevel);
}

public class PartInput
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Category { get; set; }
    public string? Brand { get; set; }
    public string? FitsFor { get; set; }
    public string? Location { get; set; }
    public string? Unit { get; set; } = "عدد";
    public string? EnName { get; set; }
    public string? SecondUnit { get; set; }
    public decimal? UnitFactor { get; set; }
    public string? Model { get; set; }
    public string? PartNumber { get; set; }
    public string? Barcode { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public int MinStockLevel { get; set; } = 5;
    public decimal? ReorderPoint { get; set; }
    public decimal MaxStock { get; set; }
    public decimal MinOrderQty { get; set; }
    public bool TrackBatch { get; set; }
    public bool TrackSerial { get; set; }
    public bool TrackExpiry { get; set; }
    public int? ShelfLifeDays { get; set; }
    public decimal? Weight { get; set; }
    public decimal? Length { get; set; }
    public decimal? Width { get; set; }
    public decimal? Height { get; set; }
    public string? Description { get; set; }
    public string? Note { get; set; }
    public int StockQuantity { get; set; }
    public int? CategoryId { get; set; }
    /// <summary>Null means an older client did not submit attribute data; empty means explicitly clear values.</summary>
    public List<InventoryProductAttributeValueInput>? Attributes { get; set; }
}

public class PartRequestDetailDto : PartRequestDto
{
    public string OwnerName { get; set; } = "";
    public string OwnerMobile { get; set; } = "";
    public string? TechnicianName { get; set; }
    public WorkOrderStatus WorkOrderStatus { get; set; }
    public ReceptionStatus ReceptionStatus { get; set; }
    public string? CustomerDescription { get; set; }
    public int CurrentPartStock { get; set; }
    public List<ServiceDto> Services { get; set; } = new();
}

public class StockAdjustmentRequest
{
    public int QuantityChange { get; set; }
    public string? Note { get; set; }
}

public class InventoryTransactionDto
{
    public int Id { get; set; }
    public int QuantityChange { get; set; }
    public int BalanceAfter { get; set; }
    public string TransactionType { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string? Note { get; set; }
}

public class PartRequestDto
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public int ReceptionId { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string WorkStationName { get; set; } = "";
    public int WorkStationId { get; set; }
    /// <summary>نام درخواست‌دهنده (همان ایستگاهی که درخواست را فرستاده است).</summary>
    public string? RequestedByName { get; set; }
    public int PartId { get; set; }
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public int Quantity { get; set; }
    public PartRequestPriority Priority { get; set; }
    public string? RequestNote { get; set; }
    public PartRequestStatus Status { get; set; }
    public string? WarehouseNote { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public int ConsumedQuantity { get; set; }
    public int ReturnedQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public int? TotallIssueDocumentId { get; set; }
    public string? TotallIssueDocumentNumber { get; set; }
    public int AvailableToConsume => Quantity - ConsumedQuantity - ReturnedQuantity;
}

/// <summary>شمارش سراسری درخواست‌های قطعه؛ مستقل از فیلترهای صفحه انبار.</summary>
public class PartRequestSummaryDto
{
    public int Total { get; set; }
    public int Pending { get; set; }
    public int Approved { get; set; }
}

public class CreatePartRequestInput
{
    public int PartId { get; set; }
    public int Quantity { get; set; } = 1;
    public PartRequestPriority Priority { get; set; } = PartRequestPriority.Normal;
    public string? RequestNote { get; set; }
}

/// <summary>انتخاب کالای جانشین برای یک درخواست قطعه (وقتی قطعهٔ اصلی موجود نیست).</summary>
public class SubstitutePartRequestInput
{
    /// <summary>شناسهٔ کالای ERP توتال که به‌جای قطعهٔ درخواستی تحویل می‌شود.</summary>
    public int ProductId { get; set; }
}

public class WarehouseDecisionRequest
{
    public bool Approve { get; set; }
    public string? Note { get; set; }
}

public class QuantityRequest
{
    public int Quantity { get; set; } = 1;
    public string? BatchNumber { get; set; }
    public List<string> SerialNumbers { get; set; } = new();
    public DateTime? ExpiryDate { get; set; }
}

// ---------- کنترل کیفیت و فاکتور (گام ۴) ----------
public class QcDto
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public string InspectorName { get; set; } = "";
    public QcResult Result { get; set; }
    public Dictionary<string, bool> Checklist { get; set; } = new();
    public string? Notes { get; set; }
    public DateTime InspectedAt { get; set; }
}

public class SubmitQcRequest
{
    public string InspectorName { get; set; } = "";
    public bool Approved { get; set; }
    public Dictionary<string, bool> Checklist { get; set; } = new();
    public string? Notes { get; set; }
}

public class InvoiceLineDto
{
    public int Id { get; set; }
    public InvoiceLineType LineType { get; set; }
    public string Title { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public class InvoiceDto
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public int ReceptionId { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public string OwnerMobile { get; set; } = "";
    public DateTime IssuedAt { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxPercent { get; set; }
    public bool IsPaid { get; set; }
    public ReceptionStatus ReceptionStatus { get; set; }
    public List<InvoiceLineDto> Lines { get; set; } = new();
    public decimal SubTotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal GrandTotal { get; set; }
}

public class CreateInvoiceRequest
{
    public decimal Discount { get; set; }
    public decimal TaxPercent { get; set; } = 9;
}

// ---------- کاربران و ورود (فاز ۲) ----------
public class UserDto
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public class LoginRequest
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}

public class CreateUserRequest
{
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public UserRole Role { get; set; }
    public string Password { get; set; } = "";
}

public class SetActiveRequest { public bool IsActive { get; set; } }
public class ResetPasswordRequest { public string NewPassword { get; set; } = ""; }

// ---------- تعاریف داینامیک، تکنسین و کسری قطعه ----------
public class NamedDefDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
}
public class NamedDefInput { public string Name { get; set; } = ""; }

public class WorkStationInput
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
}

public class TechnicianDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string? Mobile { get; set; }
    public string? PhotoFileName { get; set; }
    public int WorkStationId { get; set; }
    public string WorkStationName { get; set; } = "";
    public string? Username { get; set; }
    public bool IsActive { get; set; }
}

public class TechnicianInput
{
    public string FullName { get; set; } = "";
    public string? Mobile { get; set; }
    public string? PhotoFileName { get; set; }
    public int WorkStationId { get; set; }
    public string? Username { get; set; }
}

public class ShortageDto
{
    public int Id { get; set; }
    public int PartRequestId { get; set; }
    public int ReceptionId { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public string OwnerMobile { get; set; } = "";
    public string WorkStationName { get; set; } = "";
    public int PartId { get; set; }
    public string PartName { get; set; } = "";
    public string PartCode { get; set; } = "";
    public int MissingQuantity { get; set; }
    public int CurrentStock { get; set; }
    public ShortageDecision Decision { get; set; }
    public string? DecisionNote { get; set; }
    public ShortageStatus Status { get; set; }
    public string? SupplierName { get; set; }
    public DateTime? ExpectedArrivalDate { get; set; }
    public int PurchasedQuantity { get; set; }
    public int ReceivedQuantity { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ArrivedAt { get; set; }
    public DateTime? CustomerNotifiedAt { get; set; }
    public string? SmsPhone { get; set; }
    public string? SmsText { get; set; }
    public DateTime? PurchaseOrderedAt { get; set; }
    public DateTime? DeclinedAt { get; set; }
    public string? DeclineNote { get; set; }
    public int WaitingDays => Math.Max(0, (int)(DateTime.UtcNow - CreatedAt).TotalDays);
    public bool IsOverdue => ExpectedArrivalDate is not null && ExpectedArrivalDate < DateTime.UtcNow
        && Status is ShortageStatus.WaitingPurchase;
}

public class CreateShortageInput { public int? MissingQuantity { get; set; } }
public class ShortageDecisionInput
{
    public ShortageDecision Decision { get; set; }
    public string? Note { get; set; }
}
public class ShortageOrderInput
{
    public string? SupplierName { get; set; }
    public DateTime? ExpectedArrivalDate { get; set; }
    public int Quantity { get; set; }
}
public class ShortageReceiveInput { public int Quantity { get; set; } }
/// <summary>انصراف مشتری از خرید/تعمیر قطعهٔ کسری</summary>
public class ShortageDeclineInput { public string? Note { get; set; } }

public class NotificationDto
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string ForRole { get; set; } = "";
    public string? RelatedType { get; set; }
    public int? RelatedId { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}

// ---------- گزارش‌ها (فاز ۲ - گام ۲) ----------
public class StationReportDto
{
    public string StationName { get; set; } = "";
    public int WorkOrders { get; set; }
    public int DoneWorkOrders { get; set; }
    public int Services { get; set; }
    public decimal TotalLabor { get; set; }
    public int TotalMinutes { get; set; }
}

public class PartConsumptionDto
{
    public string PartName { get; set; } = "";
    public string PartCode { get; set; } = "";
    public int Consumed { get; set; }
    public decimal Amount { get; set; }
    public int CurrentStock { get; set; }
}

public class LowStockDto
{
    public string PartName { get; set; } = "";
    public string PartCode { get; set; } = "";
    public int Stock { get; set; }
}

public class ReportDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public int ReceptionsInRange { get; set; }
    public int DeliveredInRange { get; set; }
    public Dictionary<string, int> ReceptionsByStatus { get; set; } = new();
    public int InvoiceCount { get; set; }
    public decimal InvoiceSubTotal { get; set; }
    public decimal InvoiceDiscount { get; set; }
    public decimal InvoiceTax { get; set; }
    public decimal InvoiceGrandTotal { get; set; }
    public int PaidInvoices { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal UnpaidAmount { get; set; }
    public decimal ServicesLaborTotal { get; set; }
    public decimal PartsConsumedAmount { get; set; }
    public List<StationReportDto> Stations { get; set; } = new();
    public List<PartConsumptionDto> TopParts { get; set; } = new();
    public List<LowStockDto> LowStock { get; set; } = new();
    public int PartRequestsTotal { get; set; }
    public Dictionary<string, int> PartRequestsByStatus { get; set; } = new();
    public decimal InventoryValue { get; set; }
}

public class DashboardDto
{
    public int TotalVehicles { get; set; }
    public int ActiveReceptions { get; set; }
    public int InQualityControl { get; set; }
    public int ReadyForDelivery { get; set; }
    public List<ReceptionSummaryDto> Recent { get; set; } = new();
    public Dictionary<string, List<ReceptionSummaryDto>> Board { get; set; } = new();
}
