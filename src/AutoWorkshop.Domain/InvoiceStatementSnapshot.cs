namespace AutoWorkshop.Domain;

/// <summary>
/// عکس لحظه‌ای فاکتور هنگام صدور: صورت‌کار ایستگاه‌محور و اعداد مالی همان لحظه قفل می‌شوند
/// تا بازچاپ سند بعد از تغییر اجرت/برگشتی قطعه، عدد دیگری نشان ندهد.
/// تغییر بعدی در کار انجام‌شده فقط با «فاکتور اصلاحی» (نسخهٔ جدید) ممکن است.
/// </summary>
public class InvoiceStatementSnapshot
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    /// <summary>شمارهٔ نسخهٔ سند؛ نسخهٔ اول ۱ است و فاکتور اصلاحی نسخهٔ بعدی را می‌سازد.</summary>
    public int Version { get; set; } = 1;
    /// <summary>اگر این نسخه اصلاح نسخهٔ قبلی باشد، شناسهٔ فاکتور قبلی.</summary>
    public int? SupersedesInvoiceId { get; set; }
    public string TrackingCode { get; set; } = "";
    public decimal SubTotal { get; set; }
    public decimal Discount { get; set; }
    public decimal NetTotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public int StationCount { get; set; }
    public int PartCount { get; set; }
    /// <summary>کل <see cref="InvoiceStatementDto"/> به‌صورت JSON (برای بازچاپ دقیق همان سند).</summary>
    public string PayloadJson { get; set; } = "";
    /// <summary>اثر انگشت SHA-256 از PayloadJson برای تشخیص دست‌کاری در دیتابیس.</summary>
    public string PayloadHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }

    public Invoice? Invoice { get; set; }
}
