namespace AutoWorkshop.Domain;

/// <summary>چرخه حیات خودرو در تعمیرگاه — QC دروازه‌ی «آماده تحویل» است.</summary>
public enum ReceptionType
{
    Standard = 0, // پذیرش عادی یا ایراد جدید
    Comeback = 1  // بازگشت مرتبط با پذیرش قبلی
}

public enum ComebackReason
{
    SameIssue = 0,       // تکرار همان ایراد بعد از تعمیر
    NotResolved = 1,     // ایراد قبلی کامل برطرف نشده
    RelatedIssue = 2,    // ایراد مرتبط با تعمیر قبلی
    Other = 3
}

public enum ReceptionStatus
{
    Received = 0,        // پذیرش شده
    InProgress = 1,      // در حال تعمیر (ایستگاه‌ها)
    QualityControl = 2,  // کنترل کیفیت
    ReadyForDelivery = 3,// آماده تحویل (فقط بعد از تأیید QC)
    Delivered = 4,       // تحویل داده شده
    Cancelled = 5,
    WaitingForPart = 6,  // در انتظار قطعه (خودرو در مجموعه مانده)
    ReleasedPendingPart = 7 // ترخیص موقت به علت کسری قطعه (منتظر تماس بعد از رسیدن قطعه)
}

public enum IssueSource { CustomerReported = 0, WorkshopDiagnosed = 1 }
public enum IssueStatus { Pending = 0, InProgress = 1, Done = 2, Rejected = 3 }

public enum DamageType { Scratch = 0, Dent = 1, PaintDamage = 2, Crack = 3, Broken = 4, Rust = 5, Other = 6 }
public enum DamageSeverity { Low = 0, Medium = 1, High = 2, Critical = 3 }

public enum WorkOrderStatus { Waiting = 0, Received = 1, InProgress = 2, Done = 3, Returned = 4 }
public enum WorkOrderChecklistQcStatus { Pending = 0, Approved = 1, Rejected = 2 }

public enum PartRequestStatus { Pending = 0, Approved = 1, Rejected = 2, Delivered = 3, Cancelled = 4 }
public enum PartRequestPriority { Normal = 0, Urgent = 1, Critical = 2 }

public enum QcResult { Pending = 0, Approved = 1, Rejected = 2 }

public enum InvoiceLineType { Service = 0, Part = 1 }

public enum EstimateStatus { Draft = 0, Sent = 1, Approved = 2, Rejected = 3, Expired = 4 }

/// <summary>نقش‌های کاربری فاز ۲ — هر نقش فقط صفحات و عملیات خودش را می‌بیند.</summary>
public enum UserRole
{
    Admin = 0,          // مدیر سیستم: همه‌چیز + مدیریت کاربران
    Receptionist = 1,   // پذیرش: پذیرش، پرونده، فاکتور و تحویل
    Technician = 2,     // تکنسین: ایستگاه‌های کاری
    WarehouseKeeper = 3,// انباردار: انبار و درخواست قطعات
    QcInspector = 4,    // کارشناس کنترل کیفیت
    Purchasing = 5      // بازرگانی: خرید و پیگیری تأمین قطعات کسری
}
