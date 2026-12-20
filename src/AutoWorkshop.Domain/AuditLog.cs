namespace AutoWorkshop.Domain;

/// <summary>ثبت رویداد: چه کسی، کِی، چه کاری روی چه چیزی انجام داد.</summary>
public class AuditLog
{
    public long Id { get; set; }
    public string Username { get; set; } = "";   // نام کاربری انجام‌دهنده (یا «مستقیم/API»)
    public string? FullName { get; set; }
    public string? Role { get; set; }
    public string Action { get; set; } = "";      // عنوان فارسی عملیات
    public string EntityType { get; set; } = "";  // مثلا Reception, WorkOrder, PartRequest
    public string? EntityId { get; set; }
    public string Description { get; set; } = "";
    public bool Success { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class AuditLogDto
{
    public long Id { get; set; }
    public string Username { get; set; } = "";
    public string? FullName { get; set; }
    public string? Role { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    public string Description { get; set; } = "";
    public bool Success { get; set; }
    public DateTime CreatedAt { get; set; }
}
