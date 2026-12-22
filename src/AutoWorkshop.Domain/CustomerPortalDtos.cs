namespace AutoWorkshop.Domain;

public class PortalOtpRequest
{
    public string Mobile { get; set; } = "";
}

public class PortalOtpVerifyRequest
{
    public string Mobile { get; set; } = "";
    public string Code { get; set; } = "";
}

public class SendPortalOtpResult
{
    public string MaskedMobile { get; set; } = "";
    /// <summary>پذیرش درخواست OTP؛ برای جلوگیری از حدس‌زدن شماره‌های ثبت‌شده همیشه true برمی‌گردد.</summary>
    public bool Sent { get; set; }
    // فقط در Development برای تست؛ در Production همیشه null است.
    public string? DebugCode { get; set; }
}

public class PortalCustomerDto
{
    public string FullName { get; set; } = "";
    public string MaskedMobile { get; set; } = "";
}

public class PortalSessionDto
{
    public int CustomerId { get; set; }
    public string FullName { get; set; } = "";
    public string MaskedMobile { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
}

public class VerifyPortalOtpResult
{
    public string SessionToken { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public PortalCustomerDto Customer { get; set; } = new();
}

public class PortalVehicleDto
{
    public int Id { get; set; }
    public string PlateNumber { get; set; } = "";
    public string? Vin { get; set; }
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public int? ProductionYear { get; set; }
    public string? Color { get; set; }
    public int? LastMileageKm { get; set; }
    public int ReceptionCount { get; set; }
    /// <summary>فقط مالک جاری می‌تواند برای همین خودرو نوبت آنلاین ثبت کند.</summary>
    public bool CanBook { get; set; }
}

public class PortalServiceDto
{
    public string ServiceTitle { get; set; } = "";
    public string? Description { get; set; }
    public int DurationMinutes { get; set; }
    public DateTime PerformedAt { get; set; }
}

public class PortalWorkOrderDto
{
    public int Id { get; set; }
    public string WorkStationName { get; set; } = "";
    public string? TechnicianName { get; set; }
    public WorkOrderStatus Status { get; set; }
    public WorkOrderChecklistQcStatus ChecklistQcStatus { get; set; }
    public bool HasStationChecklist { get; set; }
    public DateTime? ChecklistQcReviewedAt { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<PortalServiceDto> Services { get; set; } = new();
    public List<PortalConsumedPartDto> ConsumedParts { get; set; } = new();
    public List<PortalChecklistItemDto> ApprovedChecklist { get; set; } = new();
}

public class PortalConsumedPartDto
{
    public string PartName { get; set; } = "";
    public int Quantity { get; set; }
}

/// <summary>فقط نام و نتیجهٔ نهاییِ موارد قابل نمایش به مشتری؛ یادداشت داخلی/مردودی‌های قبلی منتشر نمی‌شود.</summary>
public class PortalChecklistItemDto
{
    public string Title { get; set; } = "";
    public WorkChecklistResult Result { get; set; }
}

public class PortalDamageDto
{
    public string BodyPart { get; set; } = "";
    public DamageType DamageType { get; set; }
    public DamageSeverity Severity { get; set; }
    public string? Description { get; set; }
}

public class PortalQcDto
{
    public QcResult Result { get; set; }
    public DateTime InspectedAt { get; set; }
}

public class PortalReceptionDto
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public DateTime EntryAt { get; set; }
    public DateTime? ExitAt { get; set; }
    public ReceptionStatus Status { get; set; }
    public int MileageKm { get; set; }
    public string CustomerDescription { get; set; } = "";
    public List<string> AccompanyingItems { get; set; } = new();
    public List<PortalWorkOrderDto> WorkOrders { get; set; } = new();
    public List<PortalDamageDto> DamageMarkers { get; set; } = new();
    public List<PortalQcDto> QualityControls { get; set; } = new();
}

public class PortalEstimateLineDto
{
    public string Category { get; set; } = "";
    public string Title { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => Quantity * UnitPrice;
}

public class PortalEstimateDto
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public int Revision { get; set; }
    public string Title { get; set; } = "";
    public string? Note { get; set; }
    public EstimateStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public string? RespondedName { get; set; }
    public decimal SubTotal { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public List<PortalEstimateLineDto> Lines { get; set; } = new();
}

public class PortalInvoiceLineDto
{
    public InvoiceLineType LineType { get; set; }
    public string Title { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => Quantity * UnitPrice;
}

public class PortalInvoiceDto
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string InvoiceNumber { get; set; } = "";
    public DateTime IssuedAt { get; set; }
    public bool IsPaid { get; set; }
    public decimal SubTotal { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public List<PortalInvoiceLineDto> Lines { get; set; } = new();
}

public class PortalAppointmentDto
{
    public int Id { get; set; }
    public string CustomerName { get; set; } = "";
    public int VehicleId { get; set; }
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Title { get; set; } = "";
    public string? Note { get; set; }
    public AppointmentStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool CanCancel { get; set; }
}

public class PortalSlotDto
{
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
}

public class PortalOverviewDto
{
    public PortalCustomerDto Customer { get; set; } = new();
    public DateTime ServerTimeUtc { get; set; }
    public List<PortalVehicleDto> Vehicles { get; set; } = new();
    public List<PortalReceptionDto> Receptions { get; set; } = new();
    public List<PortalEstimateDto> Estimates { get; set; } = new();
    public List<PortalInvoiceDto> Invoices { get; set; } = new();
    public List<PortalAppointmentDto> Appointments { get; set; } = new();
    public List<PortalSlotDto> AvailableSlots { get; set; } = new();
}

public class CreatePortalAppointmentRequest
{
    public int VehicleId { get; set; }
    public DateTime StartAt { get; set; }
    public string Title { get; set; } = "نوبت سرویس";
    public string? Note { get; set; }
}

public class SetAppointmentStatusRequest
{
    public AppointmentStatus Status { get; set; }
}
