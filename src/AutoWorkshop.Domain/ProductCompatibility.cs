using System.ComponentModel.DataAnnotations;

namespace AutoWorkshop.Domain.TotallInventory;

/// <summary>
/// سازگاری کالا با مدل خودرو. کلید خودرو از کاتالوگ <see cref="CarModels"/> می‌آید
/// (مثلاً pride، shahin، samand) تا «بوش چرخ» یک کالا با چند خودروی سازگار باشد.
/// </summary>
public sealed class ProductVehicleFit
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    [MaxLength(60)] public string CarKey { get; set; } = "";
    [MaxLength(200)] public string? Note { get; set; }
}

/// <summary>
/// پیوند جانشینی/معادلی بین دو کالا. یک ردیف برای هر جفت ذخیره می‌شود
/// (ProductId همیشه کوچک‌تر از SubstituteProductId) و از هر دو طرف خوانده می‌شود.
/// </summary>
public sealed class ProductSubstituteLink
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int SubstituteProductId { get; set; }
    /// <summary>هم‌ارز کامل (بدون قید نصب) = true؛ فقط سازگار/قابل‌جانشینی با بازبینی = false.</summary>
    public bool IsEquivalent { get; set; }
    [MaxLength(300)] public string? Note { get; set; }
}

public sealed class ProductSubstituteInput
{
    public int SubstituteProductId { get; set; }
    public bool IsEquivalent { get; set; } = true;
    public string? Note { get; set; }
}

/// <summary>یک جانشین در پاسخ API، از دید کالای مبنا.</summary>
public sealed class ProductSubstituteDto
{
    public int ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Brand { get; set; }
    public string Unit { get; set; } = "عدد";
    public decimal Stock { get; set; }
    public bool IsEquivalent { get; set; }
    public string? Note { get; set; }
}

/// <summary>
/// پیشنهاد قابل‌جایگزینی برای کالایی که موجودی کافی ندارد.
/// Reason: «جانشین تعریف‌شده»، «سازگار با همان خودرو»، «همان بارکد/پارت‌نامبر».
/// </summary>
public sealed class ProductAlternativeDto
{
    public int ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Brand { get; set; }
    public string Unit { get; set; } = "عدد";
    public decimal Stock { get; set; }
    public string Reason { get; set; } = "";
    public string? Note { get; set; }
    public bool IsEquivalent { get; set; }
    public List<string> SharedVehicles { get; set; } = new();
}

public sealed class ProductAlternativesResult
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public decimal ProductStock { get; set; }
    public List<ProductAlternativeDto> Items { get; set; } = new();
}
