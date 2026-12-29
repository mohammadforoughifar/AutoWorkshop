namespace AutoWorkshop.Domain;

public class Customer
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string? NationalCode { get; set; }
    public string? Address { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<VehicleOwnership> Ownerships { get; set; } = new();
}

public class Vehicle
{
    public int Id { get; set; }
    public string PlateNumber { get; set; } = "";   // پلاک (قابل جست‌وجو)
    public string? Vin { get; set; }                 // شماره شاسی (قابل جست‌وجو)
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public int? ProductionYear { get; set; }
    public string? Color { get; set; }
    public string? EngineNumber { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<VehicleOwnership> Ownerships { get; set; } = new();
    public List<Reception> Receptions { get; set; } = new();
}

/// <summary>هر ردیف = یک دوره مالکیت. مالک جاری: ToDate تهی است.</summary>
public class VehicleOwnership
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateTime FromDate { get; set; } = DateTime.UtcNow;
    public DateTime? ToDate { get; set; }            // null = مالک جاری
    public string? TransferNote { get; set; }
    public bool IsCurrent => ToDate is null;
}

public class Reception
{
    public int Id { get; set; }
    public string ReceptionNumber { get; set; } = ""; // مثلا R-1403-0001
    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
    public int ReceivedByCustomerId { get; set; }     // مراجعه‌کننده هنگام پذیرش
    public Customer? ReceivedByCustomer { get; set; }
    public DateTime EntryAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExitAt { get; set; }
    public int MileageKm { get; set; }                // کیلومتر هنگام ورود
    public int FuelLevelPercent { get; set; }         // ۰ تا ۱۰۰
    public string CustomerDescription { get; set; } = ""; // شرح مشتری
    public string AccompanyingItems { get; set; } = "";   // اقلام همراه (JSON یا جداشده با کاما)
    public ReceptionStatus Status { get; set; } = ReceptionStatus.Received;
    public ReceptionType Type { get; set; } = ReceptionType.Standard;
    public int? RelatedReceptionId { get; set; }
    public Reception? RelatedReception { get; set; }
    public List<Reception> FollowUpReceptions { get; set; } = new();
    public ComebackReason? ComebackReason { get; set; }
    public string? ComebackDescription { get; set; }
    public List<DamageMarker> DamageMarkers { get; set; } = new();
    public List<VehicleIssue> Issues { get; set; } = new();
    public List<WorkOrder> WorkOrders { get; set; } = new();
    public List<QualityControl> QualityControls { get; set; } = new();
    public Invoice? Invoice { get; set; }
}

/// <summary>علامت آسیب روی مدل سه‌بعدی — مختصات روی بدنه + نرمال سطح + قطعه/نما.</summary>
public class DamageMarker
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public Reception? Reception { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public double NormalX { get; set; }
    public double NormalY { get; set; }
    public double NormalZ { get; set; }
    public string BodyPart { get; set; } = "";        // مثلا: در جلو چپ / کاپوت
    public string ViewName { get; set; } = "";        // نمای ثبت‌کننده (چپ/راست/جلو/عقب/بالا)
    public DamageType DamageType { get; set; }
    public DamageSeverity Severity { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<DamagePhoto> Photos { get; set; } = new();
}

/// <summary>عکس پیوست یک نقطه آسیب (از دوربین گوشی یا گالری هنگام پذیرش گرفته می‌شود).</summary>
public class DamagePhoto
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public Reception? Reception { get; set; }
    public int? DamageMarkerId { get; set; }
    public DamageMarker? DamageMarker { get; set; }
    public string StoredFileName { get; set; } = "";   // نام فایل روی سرور
    public string? OriginalFileName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string Url => "/uploads/damages/" + StoredFileName;
}

/// <summary>ایراد — اعلام مشتری و تشخیص تعمیرگاه عمدا جدا نگه داشته می‌شوند.</summary>
public class VehicleIssue
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public Reception? Reception { get; set; }
    public IssueSource Source { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public IssueStatus Status { get; set; } = IssueStatus.Pending;
    public int? WorkStationId { get; set; }
    public WorkStation? WorkStation { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class WorkStation
{
    public int Id { get; set; }
    public string Name { get; set; } = "";            // مکانیکی، برق، جلوبندی، صافکاری...
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    // Station post-work checklist template (stored in the legacy DviChecklistJson column).
    public string WorkChecklistTemplateJson { get; set; } = "[]";
    public List<WorkOrder> WorkOrders { get; set; } = new();
    public List<Technician> Technicians { get; set; } = new();
}

/// <summary>قلم قابل تعریف برای «اقلام همراه خودرو» — از صفحه تنظیمات مدیریت می‌شود.</summary>
public class AccompanyingItemDef
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>تکنسین ایستگاه — با عکس، ایستگاه محل خدمت و نام کاربری ورودش.</summary>
public class Technician
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string? Mobile { get; set; }
    public string? PhotoFileName { get; set; }
    public int WorkStationId { get; set; }
    public WorkStation? WorkStation { get; set; }
    /// <summary>نام کاربری ورود همین تکنسین؛ برای اینکه فقط ایستگاه خودش را ببیند.</summary>
    public string? Username { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>ارجاع یک پذیرش به یک ایستگاه + خدمات انجام‌شده روی آن.</summary>
public class WorkOrder
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public Reception? Reception { get; set; }
    public int WorkStationId { get; set; }
    public WorkStation? WorkStation { get; set; }
    public WorkOrderStatus Status { get; set; } = WorkOrderStatus.Waiting;
    public DateTime? ReceivedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int? TechnicianId { get; set; }
    public Technician? Technician { get; set; }
    public string? TechnicianName { get; set; }
    /// <summary>Immutable station-template snapshot plus technician's post-work results.</summary>
    public string StationChecklistJson { get; set; } = "[]";
    public bool StationChecklistInitialized { get; set; }
    public WorkOrderChecklistQcStatus ChecklistQcStatus { get; set; } = WorkOrderChecklistQcStatus.Pending;
    public string? ChecklistQcReviewedBy { get; set; }
    public DateTime? ChecklistQcReviewedAt { get; set; }
    public string? ChecklistQcReviewNote { get; set; }
    public List<ServiceRecord> Services { get; set; } = new();
    public List<PartRequest> PartRequests { get; set; } = new();
}

public class ServiceRecord
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public WorkOrder? WorkOrder { get; set; }
    public string ServiceTitle { get; set; } = "";
    public string? Description { get; set; }
    public decimal LaborCost { get; set; }
    public int DurationMinutes { get; set; }
    public DateTime PerformedAt { get; set; } = DateTime.UtcNow;
}

public class Part
{
    public int Id { get; set; }
    public string Code { get; set; } = "";          // کد کالا / بارکد
    public string Name { get; set; } = "";
    public string? Category { get; set; }            // دسته: ترمز، موتور، برقی، مصرفی...
    public string? Brand { get; set; }               // برند/سازنده قطعه
    public string? FitsFor { get; set; }             // مناسب برای کدام خودروها
    public string? Location { get; set; }            // محل در انبار: قفسه/ردیف (نگاشت نزدیک به ShelfCode)
    public string? Unit { get; set; } = "عدد";
    public string? EnName { get; set; }
    public string? SecondUnit { get; set; }
    public decimal? UnitFactor { get; set; }
    public string? Model { get; set; }
    public string? PartNumber { get; set; }
    public string? Barcode { get; set; }
    public decimal PurchasePrice { get; set; }       // قیمت خرید
    public decimal SalePrice { get; set; }           // قیمت فروش (مبنای فاکتور)
    public int MinStockLevel { get; set; } = 5;      // حداقل موجودی قدیمی تعمیرگاه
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
    public bool IsActive { get; set; } = true;
    public int StockQuantity { get; set; }
    /// <summary>
    /// پیوند پایدار به کالای ERP توتال. کالاهایی که در «تعریف کالا» ثبت می‌شوند
    /// به این جدول بازتاب داده می‌شوند تا همهٔ انتخابگرهای کالا (ایستگاه، Job، فاکتور، انبار)
    /// همان کاتالوگ ERP را ببینند. تهی یعنی قطعهٔ دستیِ قدیمی.
    /// </summary>
    public int? TotallProductId { get; set; }
    /// <summary>پیوند ساختاری به گروه؛ Category رشته‌ای برای سازگاری API/دادهٔ قدیمی حفظ شده است.</summary>
    public int? CategoryId { get; set; }
    public PartCategory? PartCategory { get; set; }
    public List<InventoryTransaction> Transactions { get; set; } = new();
}

public class PartRequest
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public WorkOrder? WorkOrder { get; set; }
    public int PartId { get; set; }
    public Part? Part { get; set; }
    public int Quantity { get; set; }
    public PartRequestPriority Priority { get; set; } = PartRequestPriority.Normal;
    public string? RequestNote { get; set; }   // توضیح تکنسین برای انبار
    /// <summary>نام و نام خانوادگی درخواست‌دهنده (تکنسین همان ایستگاه) در لحظهٔ ثبت درخواست.</summary>
    public string? RequestedByName { get; set; }
    public PartRequestStatus Status { get; set; } = PartRequestStatus.Pending;
    public string? WarehouseNote { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DecidedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public int ConsumedQuantity { get; set; }
    public int ReturnedQuantity { get; set; }
    public decimal UnitPrice { get; set; } // قیمت هنگام تحویل (برای فاکتور ثابت می‌ماند)
}

/// <summary>گردش انبار: تحویل به ایستگاه = خروجی منفی، برگشت = مثبت.</summary>
public class InventoryTransaction
{
    public int Id { get; set; }
    public int PartId { get; set; }
    public Part? Part { get; set; }
    public int QuantityChange { get; set; }
    public int BalanceAfter { get; set; }
    public string TransactionType { get; set; } = ""; // Initial, IssueToStation, Return, Adjustment
    public int? PartRequestId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? Note { get; set; }
}

public class QualityControl
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public Reception? Reception { get; set; }
    public string InspectorName { get; set; } = "";
    public QcResult Result { get; set; } = QcResult.Pending;
    public string ChecklistJson { get; set; } = "{}";
    public string? Notes { get; set; }
    public DateTime InspectedAt { get; set; } = DateTime.UtcNow;
}

public class Invoice
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public int ReceptionId { get; set; }
    public Reception? Reception { get; set; }
    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
    public decimal Discount { get; set; }
    public decimal TaxPercent { get; set; }
    public bool IsPaid { get; set; }
    public List<InvoiceLine> Lines { get; set; } = new();
    public decimal SubTotal => Lines.Sum(l => l.LineTotal);
    public decimal GrandTotal => SubTotal - Discount + (SubTotal - Discount) * TaxPercent / 100m;
}

public class InvoiceLine
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public InvoiceLineType LineType { get; set; }
    public string Title { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => Quantity * UnitPrice;
    public int? ServiceRecordId { get; set; }
    public int? PartRequestId { get; set; }
}
