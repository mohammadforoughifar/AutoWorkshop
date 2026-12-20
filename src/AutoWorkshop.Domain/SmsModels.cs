namespace AutoWorkshop.Domain;

/// <summary>مقادیر غیرمحرمانهٔ درگاه؛ API Key فقط از متغیر محیطی سرور خوانده می‌شود.</summary>
public class SmsGatewaySettings
{
    public int Id { get; set; } = 1;
    public bool Enabled { get; set; }
    public string SenderNumber { get; set; } = "";
    public string VerifyTemplate { get; set; } = "";
    public int EstimateReminderHours { get; set; } = 24;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class SmsDeliveryLog
{
    public long Id { get; set; }
    public int? ReceptionId { get; set; }
    public int? EstimateId { get; set; }
    public string MessageType { get; set; } = "";
    public string MaskedPhone { get; set; } = "";
    public bool Success { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;
}
