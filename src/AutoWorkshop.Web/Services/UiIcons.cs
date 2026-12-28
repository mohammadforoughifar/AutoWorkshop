namespace AutoWorkshop.Web.Services;

/// <summary>
/// آیکن‌های متنی پروژه در یک جا.
/// قبلاً در صفحه‌هایی مثل «ایستگاه‌های کاری» از گلیف‌های نویسه‌ای مثل ▦ / ⌕ / ▣ استفاده می‌شد که
/// نه ایموجی هستند و نه در فونت پروژه گلیف دارند؛ نتیجه‌اش یک مربّع تورفته یا علامت نامفهوم بود
/// و برای همهٔ ایستگاه‌ها هم یکسان نمایش داده می‌شد. اینجا برای هر ایستگاه بر اساس نامش
/// یک ایموجی استاندارد (با Presentation Emoji) انتخاب می‌شود.
/// </summary>
public static class UiIcons
{
    public const string Search = "🔍";
    public const string Part = "📦";
    public const string Clipboard = "📋";
    public const string Calendar = "📅";
    public const string StationFallback = "🧰";

    /// <summary>آیکن ایستگاه بر اساس کلیدواژه‌های نام آن (مکانیکی، برق، صافکاری، …).</summary>
    public static string Station(string? name)
    {
        var text = Normalize(name);
        if (text.Length == 0) return StationFallback;

        if (Contains(text, "مکانیک")) return "🔧";
        if (Contains(text, "برق", "الکترون", "الکتریک", "باتری")) return "⚡";
        if (Contains(text, "جلوبند", "تعلیق", "فرمان", "تنظیم موتور")) return "⚙️";
        if (Contains(text, "صافکار", "نقاش", "رنگ", "بدنه")) return "🎨";
        if (Contains(text, "سرویس", "روغن", "دوره")) return "🛠️";
        if (Contains(text, "گیربکس", "دنده", "کلاچ")) return "🔩";
        if (Contains(text, "کارواش", "شست", "واتر")) return "💧";
        if (Contains(text, "کنترل کیفیت", "کنترل", "بازرسی", "تست")) return Search;
        if (Contains(text, "پذیرش", "دفتر", "اداری")) return Clipboard;
        if (Contains(text, "موتور")) return "🚗";
        return StationFallback;
    }

    /// <summary>برچسب متنی آیکن برای screen reader (آیکن‌ها تزئینی هستند).</summary>
    public static string StationLabel(string? name) => Normalize(name) switch
    {
        "" => "ایستگاه",
        _ => "ایستگاه " + (name ?? "").Trim()
    };

    private static string Normalize(string? value) => (value ?? string.Empty)
        .Replace('ي', 'ی')   // ي عربی → ی فارسی
        .Replace('ك', 'ک')   // ك عربی → ک فارسی
        .Replace('\u200c', ' ')       // نیم‌فاصله
        .Trim()
        .ToLowerInvariant();

    private static bool Contains(string text, params string[] keywords)
        => keywords.Any(keyword => text.Contains(keyword, StringComparison.Ordinal));
}
