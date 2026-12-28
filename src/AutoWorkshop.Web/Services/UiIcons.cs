namespace AutoWorkshop.Web.Services;

/// <summary>
/// نام آیکن‌های مشترک پروژه در یک جا (به‌جای گلیف/ایموجی).
/// مقادیر، «نام آیکن» برای کامپوننت &lt;Icon&gt; / &lt;IconChip&gt; هستند و مسیر SVG آن‌ها در
/// <see cref="IconPaths"/> نگهداری می‌شود. دلیل: گلیف‌های نویسه‌ای مثل ▦ / ⌕ / ▣ در فونت پروژه
/// گلیف ندارند و به‌صورت مربّع نامفهوم دیده می‌شدند و ایموجی هم در هر سیستم شکل دیگری داشت.
/// </summary>
public static class UiIcons
{
    public const string Search = "search";
    public const string Part = "box";
    public const string Clipboard = "clipboard";
    public const string Calendar = "calendar";
    public const string StationFallback = "wrench";

    /// <summary>نام آیکن ایستگاه بر اساس کلیدواژه‌های نام آن (مکانیکی، برق، صافکاری، …).</summary>
    public static string Station(string? name)
    {
        var text = Normalize(name);
        if (text.Length == 0) return StationFallback;

        if (Contains(text, "مکانیک")) return "wrench";
        if (Contains(text, "برق", "الکترون", "الکتریک", "باتری")) return "bolt";
        if (Contains(text, "جلوبند", "تعلیق", "فرمان", "تنظیم موتور")) return "gear";
        if (Contains(text, "صافکار", "نقاش", "رنگ", "بدنه")) return "palette";
        if (Contains(text, "سرویس", "روغن", "دوره")) return "wrench";
        if (Contains(text, "گیربکس", "دنده", "کلاچ")) return "gear";
        if (Contains(text, "کارواش", "شست", "واتر")) return "drop";
        if (Contains(text, "کنترل کیفیت", "کنترل", "بازرسی", "تست")) return "check-circle";
        if (Contains(text, "پذیرش", "دفتر", "اداری")) return "clipboard";
        if (Contains(text, "موتور")) return "car";
        return StationFallback;
    }

    /// <summary>رنگ چیپ آیکن ایستگاه، از پالت تم (teal/blue/amber/violet/red/green/slate).</summary>
    public static string StationTone(string? name)
    {
        var text = Normalize(name);
        if (text.Length == 0) return "slate";

        if (Contains(text, "مکانیک")) return "violet";
        if (Contains(text, "برق", "الکترون", "الکتریک", "باتری")) return "amber";
        if (Contains(text, "جلوبند", "تعلیق", "فرمان", "تنظیم موتور")) return "teal";
        if (Contains(text, "صافکار", "نقاش", "رنگ", "بدنه")) return "red";
        if (Contains(text, "سرویس", "روغن", "دوره")) return "teal";
        if (Contains(text, "گیربکس", "دنده", "کلاچ")) return "slate";
        if (Contains(text, "کارواش", "شست", "واتر")) return "blue";
        if (Contains(text, "کنترل کیفیت", "کنترل", "بازرسی", "تست")) return "green";
        if (Contains(text, "پذیرش", "دفتر", "اداری")) return "blue";
        if (Contains(text, "موتور")) return "violet";
        return "slate";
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
