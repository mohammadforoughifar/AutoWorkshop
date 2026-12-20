using System.Text.RegularExpressions;

namespace AutoWorkshop.Domain;

/// <summary>
/// اعتبارسنجی و نرمال‌سازی پلاک ایرانی: دو رقم | حرف | سه رقم - دو رقم  (مثال: 12 ب 345-67)
/// ارقام فارسی/عربی به لاتین تبدیل می‌شوند تا جست‌وجو و یکتایی پلاک درست کار کند.
/// </summary>
public static partial class IranianPlate
{
    [GeneratedRegex(@"^(\d{2})\s*([^\d\s])\s*(\d{3})\s*[- ]\s*(\d{2})$")]
    private static partial Regex Pattern();

    public static string NormalizeDigits(string input)
    {
        const string fa = "۰۱۲۳۴۵۶۷۸۹", ar = "٠١٢٣٤٥٦٧٨٩";
        var chars = input.Trim().ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var faIdx = fa.IndexOf(chars[i]);
            if (faIdx >= 0) { chars[i] = (char)('0' + faIdx); continue; }
            var arIdx = ar.IndexOf(chars[i]);
            if (arIdx >= 0) chars[i] = (char)('0' + arIdx);
        }
        return new string(chars).Replace("ي", "ی").Replace("ك", "ک");
    }

    /// <summary>خروجی استاندارد برای ذخیره، یا null اگر قالب پلاک معتبر نباشد.</summary>
    public static string? TryCanonicalize(string? plate)
    {
        if (string.IsNullOrWhiteSpace(plate)) return null;
        var normalized = NormalizeDigits(plate);
        var m = Pattern().Match(normalized);
        return m.Success ? $"{m.Groups[1].Value} {m.Groups[2].Value} {m.Groups[3].Value}-{m.Groups[4].Value}" : null;
    }

    public static bool IsValid(string? plate) => TryCanonicalize(plate) is not null;
}
