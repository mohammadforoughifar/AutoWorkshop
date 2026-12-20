namespace AutoWorkshop.Domain;

public class EstimateLineInput
{
    public int? PartId { get; set; }
    public string Category { get; set; } = "اجرت";
    public string Title { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
}

public class SaveEstimateRequest
{
    public string Title { get; set; } = "برآورد هزینه تعمیر";
    public string? Note { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxPercent { get; set; }
    public List<EstimateLineInput> Lines { get; set; } = new();
}

public class EstimateLineDto
{
    public int Id { get; set; }
    public int? PartId { get; set; }
    public int? DviInspectionItemId { get; set; }
    public string Category { get; set; } = "";
    public string Title { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => Quantity * UnitPrice;
}

public class RepairEstimateDto
{
    public int Id { get; set; }
    public int ReceptionId { get; set; }
    public int Revision { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public string OwnerMobile { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Note { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxPercent { get; set; }
    public EstimateStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public string? RespondedName { get; set; }
    public string? RespondedMobile { get; set; }
    public string? ResponseNote { get; set; }
    public string? SignatureDataUrl { get; set; }
    public string? SignatureSha256 { get; set; }
    public string? SignatureConsent { get; set; }
    public string? SignatureIp { get; set; }
    public string? SignatureUserAgent { get; set; }
    public string? InPersonSignatureDataUrl { get; set; }
    public string? InPersonSignatureSha256 { get; set; }
    public string? InPersonSignatureFileName { get; set; }
    public DateTime? InPersonSignatureAttachedAt { get; set; }
    public List<EstimateLineDto> Lines { get; set; } = new();
    public decimal SubTotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal GrandTotal { get; set; }
}

public class PublicEstimateDto
{
    public int Revision { get; set; }
    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public string MaskedMobile { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Note { get; set; }
    public EstimateStatus Status { get; set; }
    public DateTime SentAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public string? RespondedName { get; set; }
    public string? ResponseNote { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxPercent { get; set; }
    public List<EstimateLineDto> Lines { get; set; } = new();
    public decimal SubTotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal GrandTotal { get; set; }
}

public class PublicEstimateGateDto
{
    public EstimateStatus Status { get; set; }
    public string MaskedMobile { get; set; } = "";
    public DateTime? ExpiresAt { get; set; }
    public bool CanRespond { get; set; }
}

public class SendEstimateOtpResult
{
    public string MaskedMobile { get; set; } = "";
    // فقط در Development برای تست؛ در Production همیشه null است.
    public string? DebugCode { get; set; }
}

public class VerifyEstimateOtpRequest { public string Code { get; set; } = ""; }

public class VerifyEstimateOtpResult
{
    public string VerificationToken { get; set; } = "";
    public string VerifiedMobile { get; set; } = "";
    public PublicEstimateDto? Estimate { get; set; }
}

public class EstimateInPersonSignatureRequest
{
    public string SignatureDataUrl { get; set; } = "";
    public string? FileName { get; set; }
}

public class EstimateCustomerResponse
{
    public string VerificationToken { get; set; } = "";
    public bool Approved { get; set; }
    public string FullName { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string? Note { get; set; }
    public string? SignatureDataUrl { get; set; }
    public bool ConsentAccepted { get; set; }
}

public class SendEstimateResult
{
    public string Token { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public bool SmsSent { get; set; }
    public bool SmsSimulated { get; set; }
    public string? SmsMessage { get; set; }
}

public class SmsGatewaySettingsDto
{
    public bool Enabled { get; set; }
    public bool ApiKeyConfigured { get; set; }
    public string SenderNumber { get; set; } = "";
    public string VerifyTemplate { get; set; } = "";
    public int EstimateReminderHours { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class SaveSmsGatewaySettingsRequest
{
    public bool Enabled { get; set; }
    public string SenderNumber { get; set; } = "";
    public string VerifyTemplate { get; set; } = "";
    public int EstimateReminderHours { get; set; } = 24;
}

public class SmsTestRequest { public string Mobile { get; set; } = ""; }

public class SmsDeliveryLogDto
{
    public long Id { get; set; }
    public int? ReceptionId { get; set; }
    public int? EstimateId { get; set; }
    public string MessageType { get; set; } = "";
    public string MaskedPhone { get; set; } = "";
    public bool Success { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime AttemptedAt { get; set; }
}
