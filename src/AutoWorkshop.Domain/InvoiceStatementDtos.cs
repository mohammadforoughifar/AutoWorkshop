namespace AutoWorkshop.Domain;

/// <summary>
/// مدل آمادهٔ چاپ فاکتور مشتری: صورت‌کار به تفکیک ایستگاه + قطعات حواله‌شده و مصرف‌شده.
/// </summary>
public class InvoiceStatementDto
{
    public int InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public string TrackingCode { get; set; } = "";
    public DateTime IssuedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? EntryAt { get; set; }

    public string ReceptionNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string VehicleTitle { get; set; } = "";
    public string VehicleColor { get; set; } = "";
    public string Vin { get; set; } = "";
    public int? MileageIn { get; set; }
    public int? MileageOut { get; set; }

    public string OwnerName { get; set; } = "";
    public string OwnerMobile { get; set; } = "";
    public string? OwnerNationalCode { get; set; }
    public string? OwnerAddress { get; set; }

    public WorkshopIdentityDto Workshop { get; set; } = new();

    public List<InvoiceStationDto> Stations { get; set; } = new();
    /// <summary>ایستگاه‌هایی که تأیید نشده‌اند و در این فاکتور محاسبه نشده‌اند.</summary>
    public List<InvoicePendingStationDto> PendingStations { get; set; } = new();

    public decimal LaborTotal { get; set; }
    public decimal PartsTotal { get; set; }
    public decimal SubTotal { get; set; }
    public decimal Discount { get; set; }
    public decimal NetTotal { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal Balance { get; set; }
    public bool IsPaid { get; set; }
    public string AmountInWords { get; set; } = "";

    /// <summary>سند قفل شده است یا نه (فاکتور قدیمی که پیش از قفل‌سازی صادر شده، زنده محاسبه می‌شود).</summary>
    public bool IsLocked { get; set; }
    public DateTime? LockedAt { get; set; }
    /// <summary>شمارهٔ نسخهٔ سند چاپی؛ فاکتور اصلاحی نسخهٔ بالاتر دارد.</summary>
    public int Version { get; set; } = 1;
    public string? LockedBy { get; set; }

    public int StationCount => Stations.Count;
    public int PartCount => Stations.Sum(s => s.Parts.Count);
    public int IssueDocCount => Stations.SelectMany(s => s.Parts)
        .Where(p => !string.IsNullOrWhiteSpace(p.IssueDocNumber))
        .Select(p => p.IssueDocNumber).Distinct().Count();
    public bool HasQcApproval { get; set; }
    public string? QcInspector { get; set; }
    public DateTime? QcInspectedAt { get; set; }
}

public class WorkshopIdentityDto
{
    public string Name { get; set; } = "اتوپرو";
    public string Tagline { get; set; } = "تعمیرگاه تخصصی خودرو";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string EconomicCode { get; set; } = "";
    public string GuildId { get; set; } = "";
    public string TaxFileNumber { get; set; } = "";
    public string WarrantyText { get; set; } = "";
    public string PortalBaseUrl { get; set; } = "";
}

public class InvoiceStationDto
{
    public int WorkOrderId { get; set; }
    public string Name { get; set; } = "";
    public string? TechnicianName { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int DurationMinutes { get; set; }
    public bool QcApproved { get; set; }

    public List<InvoiceStationLineDto> Labor { get; set; } = new();
    public List<InvoiceStationLineDto> Parts { get; set; } = new();

    public decimal LaborTotal => Labor.Sum(l => l.LineTotal);
    public decimal PartsTotal => Parts.Sum(l => l.LineTotal);
    public decimal Total => LaborTotal + PartsTotal;
}

public class InvoiceStationLineDto
{
    public string Title { get; set; } = "";
    public string? Code { get; set; }
    public string Unit { get; set; } = "عدد";
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => Quantity * UnitPrice;
    public string? Note { get; set; }

    // ویژهٔ قطعات
    public decimal IssuedQuantity { get; set; }
    public decimal ConsumedQuantity { get; set; }
    public decimal ReturnedQuantity { get; set; }
    public string? IssueDocNumber { get; set; }
    public DateTime? IssueDocDate { get; set; }
}

public class InvoicePendingStationDto
{
    public string Name { get; set; } = "";
    public string Status { get; set; } = "";
}
