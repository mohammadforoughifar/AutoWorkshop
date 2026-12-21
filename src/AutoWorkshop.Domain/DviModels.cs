namespace AutoWorkshop.Domain;

public enum DviResult
{
    NotChecked = 0,
    Pass = 1,
    Fail = 2
}

/// <summary>نتیجهٔ چک‌لیست پایان کار ایستگاه؛ مستقل از بازرسی DVI پذیرش است.</summary>
public enum WorkChecklistResult
{
    NotChecked = 0,
    Pass = 1,
    Fail = 2,
    NotApplicable = 3
}

public enum DviDisposition
{
    None = 0,
    Included = 1,
    Rejected = 2,
    Deferred = 3
}

public enum DviServiceStatus
{
    Rejected = 0,
    Deferred = 1
}

/// <summary>یک بازرسی DVI برای یک پذیرش؛ بازرسی‌های قبلی برای تاریخچه حفظ می‌شوند.</summary>
public class DviInspection
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public Reception? Reception { get; set; }
    public string InspectorName { get; set; } = "";
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<DviInspectionItem> Items { get; set; } = new();
}

/// <summary>یک بند چک‌لیست؛ یافته می‌تواند به مارکر سه‌بعدی و عکس‌های موجود متصل شود.</summary>
public class DviInspectionItem
{
    public int Id { get; set; }
    public int InspectionId { get; set; }
    public DviInspection? Inspection { get; set; }
    public string Section { get; set; } = "";
    public string Title { get; set; } = "";
    public DviResult Result { get; set; } = DviResult.NotChecked;
    public string? Notes { get; set; }
    public int SortOrder { get; set; }
    public int? DamageMarkerId { get; set; }
    public DamageMarker? DamageMarker { get; set; }
    public DviDisposition Disposition { get; set; } = DviDisposition.None;
    public string? DispositionNote { get; set; }
    // شناسه ردیف برآورد به‌صورت scalar نگه داشته می‌شود تا چرخهٔ FK با نسخه‌های برآورد نسازد.
    public int? EstimateLineId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public List<DviService> Services { get; set; } = new();
}

/// <summary>خدمت ردشده یا موکول‌شده از یافتهٔ DVI؛ مستقل از فاکتور و موجودی انبار است.</summary>
public class DviService
{
    public int Id { get; set; }
    public int InspectionItemId { get; set; }
    public DviInspectionItem? InspectionItem { get; set; }
    public string Title { get; set; } = "";
    public string Category { get; set; } = "سایر";
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public DviServiceStatus Status { get; set; }
    public string? Reason { get; set; }
    public int? EstimateLineId { get; set; }
    public int? WorkshopJobId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
