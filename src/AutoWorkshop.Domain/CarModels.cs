namespace AutoWorkshop.Domain;

/// <summary>
/// کاتالوگ خودروهایی که برایشان پروفایل بدنه سه‌بعدی و عکس واقعی داریم.
/// Key باید دقیقا با پروفایل‌های فایل wwwroot/js/car3d.js یکی باشد.
/// فهرست منابع عکس‌ها: docs/car-image-sources.md
/// </summary>
public record CarModelProfile(string Key, string Brand, string Model, string BodyType, string[] Photos);

public static class CarModels
{
    public static readonly IReadOnlyList<CarModelProfile> All = new List<CarModelProfile>
    {
        new("respect",      "بهمن موتور",  "ریسپکت",    "سدان",               new[] { "/images/cars/respect-1.webp", "/images/cars/respect-2.jpg" }),
        new("dignity",      "بهمن موتور",  "دیگنیتی",   "شاسی‌بلند (کراس‌اوور)", new[] { "/images/cars/dignity-1.jpg", "/images/cars/dignity-2.jpg" }),
        new("l90", "رنو", "L90 / تندر ۹۰", "سدان", Array.Empty<string>()),
        new("haval-h6", "هاوال", "H6", "شاسی‌بلند (کراس‌اوور)", Array.Empty<string>()),
        new("chery-tiggo-8-pro", "چری", "Tiggo 8 Pro", "شاسی‌بلند", Array.Empty<string>()),
        new("chery-tiggo-7-pro", "چری", "Tiggo 7 Pro", "شاسی‌بلند", Array.Empty<string>()),
        new("byd-song-plus", "BYD", "Song Plus", "شاسی‌بلند", Array.Empty<string>()),
        new("geely-coolray", "جیلی", "Coolray", "شاسی‌بلند", Array.Empty<string>()),
        new("peugeot-405",  "پژو",         "405",        "سدان",               new[] { "/images/cars/peugeot-405-1.jpg" }),
        new("peugeot-405-glx", "پژو", "405 GLX", "سدان", new[] { "/images/cars/peugeot-405-1.jpg" }),
        new("peugeot-pars", "پژو", "پارس", "سدان", Array.Empty<string>()),
        new("peugeot-206",  "پژو",         "206",        "هاچ‌بک",              new[] { "/images/cars/peugeot-206-1.jpg", "/images/cars/peugeot-206-2.jpg" }),
        new("peugeot-207",  "پژو",         "207",        "هاچ‌بک",              new[] { "/images/cars/peugeot-207-1.webp", "/images/cars/peugeot-207-2.jpg" }),
        new("samand",       "ایران‌خودرو", "سمند",      "سدان",               new[] { "/images/cars/samand-1.jpg", "/images/cars/samand-2.jpg" }),
        new("dena",         "ایران‌خودرو", "دنا",       "سدان",               new[] { "/images/cars/dena-1.jpg" }),
        new("tiba", "سایپا", "تیبا", "سدان", Array.Empty<string>()),
        new("tara",         "ایران‌خودرو", "تارا",      "سدان",               new[] { "/images/cars/tara-1.jpg", "/images/cars/tara-2.jpg" }),
        new("pride",        "سایپا",       "پراید",     "سدان",               new[] { "/images/cars/pride-1.jpg", "/images/cars/pride-2.jpg" }),
        new("pride-131", "سایپا", "Pride 131", "سدان", Array.Empty<string>()),
        new("shahin", "سایپا", "شاهین", "سدان", Array.Empty<string>()),
        new("pride-pickup", "سایپا",       "پراید وانت", "وانت",               new[] { "/images/cars/pride-pickup-1.webp", "/images/cars/pride-pickup-2.webp" }),
        new("default",      "",            "سایر خودروها", "سدان (عمومی)",      Array.Empty<string>())
    };

    public static CarModelProfile ByKey(string? key)
        => All.FirstOrDefault(p => p.Key == key) ?? All[^1];

    /// <summary>پیدا کردن پروفایل از روی برند/مدل آزاد (مثلا مدل ذخیره‌شده قدیمی «207»).</summary>
    public static string FindKey(string? brand, string? model)
    {
        var text = $"{brand} {model}".Trim();
        if (string.IsNullOrWhiteSpace(text)) return "default";
        text = text.Replace('۰', '0').Replace('۱', '1').Replace('۲', '2').Replace('۳', '3')
            .Replace('۴', '4').Replace('۵', '5').Replace('۶', '6').Replace('۷', '7')
            .Replace('۸', '8').Replace('۹', '9').Replace('٠', '0').Replace('١', '1')
            .Replace('٢', '2').Replace('٣', '3').Replace('٤', '4').Replace('٥', '5')
            .Replace('٦', '6').Replace('٧', '7').Replace('٨', '8').Replace('٩', '9');
        // ترتیب مهم است: «پراید وانت» قبل از «پراید» بررسی می‌شود
        if (text.Contains("وانت") && text.Contains("پراید")) return "pride-pickup";
        if (text.Contains("ریسپکت") || text.Contains("Respect", StringComparison.OrdinalIgnoreCase)) return "respect";
        if (text.Contains("دیگنیتی") || text.Contains("Dignity", StringComparison.OrdinalIgnoreCase)) return "dignity";
        if (text.Contains("405") && text.Contains("glx", StringComparison.OrdinalIgnoreCase)) return "peugeot-405-glx";
        if (text.Contains("405")) return "peugeot-405";
        if (text.Contains("207")) return "peugeot-207";
        if (text.Contains("206")) return "peugeot-206";
        if (text.Contains("l90", StringComparison.OrdinalIgnoreCase) || text.Contains("logan", StringComparison.OrdinalIgnoreCase) || text.Contains("تندر 90") || text.Contains("تندر۹۰")) return "l90";
        if (text.Contains("پارس") || text.Contains("peugeot pars", StringComparison.OrdinalIgnoreCase) || text.Contains("peugeot persia", StringComparison.OrdinalIgnoreCase)) return "peugeot-pars";
        if (text.Contains("تیبا") || text.Contains("tiba", StringComparison.OrdinalIgnoreCase)) return "tiba";
        if (text.Contains("haval h6", StringComparison.OrdinalIgnoreCase) || text.Contains("هاوال h6", StringComparison.OrdinalIgnoreCase)) return "haval-h6";
        if (text.Contains("tiggo 8", StringComparison.OrdinalIgnoreCase) || text.Contains("تیگو 8")) return "chery-tiggo-8-pro";
        if (text.Contains("tiggo 7", StringComparison.OrdinalIgnoreCase) || text.Contains("تیگو 7")) return "chery-tiggo-7-pro";
        if (text.Contains("song plus", StringComparison.OrdinalIgnoreCase) || text.Contains("سانگ پلاس")) return "byd-song-plus";
        if (text.Contains("coolray", StringComparison.OrdinalIgnoreCase) || text.Contains("کول‌ری")) return "geely-coolray";
        if (text.Contains("shahin", StringComparison.OrdinalIgnoreCase) || text.Contains("شاهین")) return "shahin";
        if (text.Contains("pride 131", StringComparison.OrdinalIgnoreCase) || text.Contains("پراید 131")) return "pride-131";
        if (text.Contains("سمند") || text.Contains("Samand", StringComparison.OrdinalIgnoreCase)) return "samand";
        if (text.Contains("تارا") || text.Contains("Tara", StringComparison.OrdinalIgnoreCase)) return "tara";
        if (text.Contains("دنا") || text.Contains("Dena", StringComparison.OrdinalIgnoreCase)) return "dena";
        if (text.Contains("پراید") || text.Contains("Pride", StringComparison.OrdinalIgnoreCase)) return "pride";
        return "default";
    }
}
