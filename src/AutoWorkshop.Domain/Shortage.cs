namespace AutoWorkshop.Domain;

/// <summary>تصمیم مشتری در پروندهٔ کسری. CustomerDeclined = مشتری از تعمیر/خرید منصرف شد.</summary>
public enum ShortageDecision { PendingCustomer = 0, StayInWorkshop = 1, ReleaseTemporary = 2, CustomerDeclined = 3 }

public enum ShortageStatus
{
    AwaitingCustomerDecision = 0, // منتظر پرسیدن از مشتری
    WaitingPurchase = 1,          // سفارش خرید ثبت شده / در انتظار رسیدن
    PartArrived = 2,              // قطعه رسیده و آماده ادامه
    CustomerNotified = 3,         // به مشتری اطلاع داده شد (مسیر ترخیص)
    Resolved = 4,                 // تمام شد (تعمیر ادامه/تکمیل یا پرونده بسته شد)
    Cancelled = 5,
    CustomerDeclined = 6          // مشتری منصرف شد: خرید لغو و از فهرست بازرگانی خارج می‌شود
}

/// <summary>
/// پرونده کسری قطعه: وقتی انبار کالا ندارد ساخته می‌شود.
/// تصمیم مشتری (ماندن خودرو یا ترخیص موقت) + خرید + رسید + هشدار را یکجا نگه می‌دارد.
/// </summary>
public class PartShortageCase
{
    public int Id { get; set; }
    public int PartRequestId { get; set; }
    public PartRequest? PartRequest { get; set; }
    public int ReceptionId { get; set; }
    public Reception? Reception { get; set; }
    public int WorkOrderId { get; set; }
    public int PartId { get; set; }
    public Part? Part { get; set; }
    public int MissingQuantity { get; set; }
    public ShortageDecision Decision { get; set; } = ShortageDecision.PendingCustomer;
    public string? DecisionNote { get; set; }
    public DateTime? CustomerContactedAt { get; set; }
    public ShortageStatus Status { get; set; } = ShortageStatus.AwaitingCustomerDecision;
    public string? SupplierName { get; set; }
    public DateTime? PurchaseOrderedAt { get; set; }
    public DateTime? ExpectedArrivalDate { get; set; }
    public int PurchasedQuantity { get; set; }
    public int ReceivedQuantity { get; set; }
    public DateTime? ArrivedAt { get; set; }
    public DateTime? CustomerNotifiedAt { get; set; }
    public string? SmsPhone { get; set; }
    public string? SmsText { get; set; }        // متن پیامک آماده (ارسال واقعی بعدا با پنل پیامک)
    public DateTime? DeclinedAt { get; set; }      // زمان انصراف مشتری
    public string? DeclineNote { get; set; }        // علت انصراف (اختیاری)
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
}

/// <summary>هشدار داخل برنامه برای نقش‌ها (انبار/ایستگاه/پذیرش/مدیر).</summary>
public class AppNotification
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string ForRole { get; set; } = "";       // UserRole name یا All
    public string? RelatedType { get; set; }        // Shortage, PartRequest...
    public int? RelatedId { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
