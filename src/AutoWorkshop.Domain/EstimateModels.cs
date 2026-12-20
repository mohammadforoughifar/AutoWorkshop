namespace AutoWorkshop.Domain;

/// <summary>پیش‌فاکتور مستقل از فاکتور نهایی؛ تأیید مشتری قبل از آغاز کار.</summary>
public class RepairEstimate
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public Reception? Reception { get; set; }
    public int Revision { get; set; } = 1;
    public bool IsCurrent { get; set; } = true;
    public string Title { get; set; } = "برآورد هزینه تعمیر";
    public string? Note { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxPercent { get; set; }
    public EstimateStatus Status { get; set; } = EstimateStatus.Draft;
    public string? PublicTokenHash { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SentAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? ReminderAttemptedAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public string? RespondedName { get; set; }
    public string? RespondedMobile { get; set; }
    public string? ResponseNote { get; set; }
    public string? SignaturePngBase64 { get; set; }
    public string? SignatureSha256 { get; set; }
    public string? SignatureConsent { get; set; }
    public string? SignatureIp { get; set; }
    public string? SignatureUserAgent { get; set; }
    // امضای حضوری روی برگ چاپی؛ جدا از امضای الکترونیکی آنلاین نگهداری می‌شود.
    public string? InPersonSignatureImageBase64 { get; set; }
    public string? InPersonSignatureContentType { get; set; }
    public string? InPersonSignatureSha256 { get; set; }
    public string? InPersonSignatureFileName { get; set; }
    public DateTime? InPersonSignatureAttachedAt { get; set; }
    // OTP: فقط Hash و Salt ذخیره می‌شوند؛ هیچ‌وقت کد خام در دیتابیس نمی‌ماند.
    public string? OtpCodeHash { get; set; }
    public string? OtpSalt { get; set; }
    public DateTime? OtpSentAt { get; set; }
    public DateTime? OtpExpiresAt { get; set; }
    public DateTime? OtpWindowStartedAt { get; set; }
    public int OtpSendCount { get; set; }
    public int OtpAttempts { get; set; }
    public DateTime? OtpVerifiedAt { get; set; }
    public string? OtpProofHash { get; set; }
    public DateTime? OtpProofExpiresAt { get; set; }
    public List<RepairEstimateLine> Lines { get; set; } = new();
    public decimal SubTotal => Lines.Sum(x => x.Quantity * x.UnitPrice);
    public decimal TaxAmount => Math.Round(Math.Max(0, SubTotal - Discount) * TaxPercent / 100m, 0);
    public decimal GrandTotal => SubTotal - Discount + TaxAmount;
}

public class RepairEstimateLine
{
    public int Id { get; set; }
    public int RepairEstimateId { get; set; }
    public RepairEstimate? RepairEstimate { get; set; }
    public int? PartId { get; set; }
    // پیوند اختیاری به بند DVI؛ هنگام ساخت نسخهٔ جدید برآورد حفظ می‌شود.
    public int? DviInspectionItemId { get; set; }
    public string Category { get; set; } = "اجرت";
    public string Title { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
}
