namespace AutoWorkshop.Domain;

/// <summary> challenge کوتاه‌مدت OTP برای ورود مشتری به Portal.</summary>
public class CustomerPortalOtp
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string? OtpCodeHash { get; set; }
    public string? OtpSalt { get; set; }
    public DateTime? OtpExpiresAt { get; set; }
    public DateTime? OtpSentAt { get; set; }
    public DateTime? OtpWindowStartedAt { get; set; }
    public int OtpSendCount { get; set; }
    public int OtpAttempts { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>جلسهٔ مشتری؛ فقط Hash توکن تصادفی در دیتابیس نگه‌داری می‌شود.</summary>
public class CustomerPortalSession
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

public enum AppointmentStatus
{
    Pending = 0,
    Confirmed = 1,
    Cancelled = 2,
    Completed = 3
}

/// <summary>نوبت مشتری؛ StartAt/EndAt به UTC ذخیره می‌شوند.</summary>
public class ServiceAppointment
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Title { get; set; } = "نوبت سرویس";
    public string? Note { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public static class CustomerPortalDefaults
{
    public const string CookieName = "customer_portal_session";
    public const string LoginMobileCookieName = "customer_portal_login_mobile";
    public const string DebugOtpCookieName = "customer_portal_debug_otp";
    public const string SessionHeaderName = "X-Customer-Portal-Session";
}
