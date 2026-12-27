namespace AutoWorkshop.Domain;

/// <summary>
/// چهار بخش پلاک ایران برای ورود و نمایش زنده:
/// دو رقم | حرف الفبا | سه رقم - دو رقم (کد استان)
/// مثال: 65 ب 659-86
/// </summary>
public sealed record PlateParts(string Two, string Letter, string Three, string Province)
{
    /// <summary>حروفی که روی پلاک‌های ایران به کار می‌رود (خودروی شخصی، عمومی، معلولین، کشاورزی).</summary>
    public static readonly IReadOnlyList<string> Letters = new[]
    {
        "ب", "ج", "د", "س", "ص", "ط", "ق", "ل", "م", "ن", "و", "ه", "ی", "ع", "ک", "ژ", "ت"
    };

    /// <summary>تبدیل حروف عربی/هم‌شکل به حرف استاندارد پلاک.</summary>
    public static string NormalizeLetter(char c) => c switch
    {
        'ي' => "ی",
        'ك' => "ک",
        'ۀ' or 'ة' => "ه",
        'أ' or 'إ' or 'آ' => "ا",
        'ؤ' => "و",
        _ => c.ToString()
    };

    public static bool IsPlateLetter(string? letter)
        => !string.IsNullOrEmpty(letter) && Letters.Contains(letter);

    /// <summary>حرف فارسی/عربی است؟ (برای جدا کردن حرف پلاک از فاصله و خط تیره و نمادها)</summary>
    public static bool IsLetterChar(char c)
        => (c >= '\u0621' && c <= '\u064A') || c == '\u067E' || c == '\u0686'
           || c == '\u0698' || c == '\u06A9' || c == '\u06AF' || c == '\u06CC';

    public bool IsEmpty => Two.Length == 0 && Letter.Length == 0 && Three.Length == 0 && Province.Length == 0;

    public bool IsComplete => Two.Length == 2 && Letter.Length == 1 && Three.Length == 3 && Province.Length == 2;

    /// <summary>قالب استاندارد ذخیره‌سازی: «65 ب 659-86» (بخش‌های ناقص هم قابل خواندن می‌مانند).</summary>
    public string ToCanonical()
    {
        if (IsEmpty) return "";
        var text = Two;
        if (Letter.Length > 0) text = text.Length > 0 ? $"{text} {Letter}" : Letter;
        if (Three.Length > 0) text = text.Length > 0 ? $"{text} {Three}" : Three;
        if (Province.Length > 0) text = text.Length > 0 ? $"{text}-{Province}" : Province;
        return text;
    }

    /// <summary>
    /// خواندن پلاک از هر متنی که کاربر تایپ/چسبانده است.
    /// رقم‌ها به ترتیب در بخش‌های دو رقم، سه رقم و کد استان تقسیم می‌شوند و حرف هر جای متن باشد جدا می‌شود.
    /// </summary>
    public static PlateParts Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new PlateParts("", "", "", "");
        var text = IranianPlate.NormalizeDigits(raw);
        var two = "";
        var three = "";
        var province = "";
        var letter = "";
        foreach (var ch in text)
        {
            if (ch is >= '0' and <= '9')
            {
                if (two.Length < 2) two += ch;
                else if (three.Length < 3) three += ch;
                else if (province.Length < 2) province += ch;
            }
            else if (IsLetterChar(ch))
            {
                letter = NormalizeLetter(ch);
            }
        }
        return new PlateParts(two, letter, three, province);
    }
}
