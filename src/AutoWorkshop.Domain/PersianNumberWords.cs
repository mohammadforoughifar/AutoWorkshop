namespace AutoWorkshop.Domain;

/// <summary>
/// تبدیل مبلغ به حروف فارسی برای چاپ فاکتور (تا هزار میلیارد تومان).
/// </summary>
public static class PersianNumberWords
{
    private static readonly string[] Ones =
        { "", "یک", "دو", "سه", "چهار", "پنج", "شش", "هفت", "هشت", "نه" };

    private static readonly string[] Teens =
        { "ده", "یازده", "دوازده", "سیزده", "چهارده", "پانزده", "شانزده", "هفده", "هجده", "نوزده" };

    private static readonly string[] Tens =
        { "", "", "بیست", "سی", "چهل", "پنجاه", "شصت", "هفتاد", "هشتاد", "نود" };

    private static readonly string[] Hundreds =
        { "", "یکصد", "دویست", "سیصد", "چهارصد", "پانصد", "ششصد", "هفتصد", "هشتصد", "نهصد" };

    private static readonly (long Value, string Name)[] Scales =
    {
        (1_000_000_000_000L, "هزار میلیارد"),
        (1_000_000_000L, "میلیارد"),
        (1_000_000L, "میلیون"),
        (1_000L, "هزار"),
    };

    /// <summary>مثال: 11990000 → «یازده میلیون و نهصد و نود هزار تومان»</summary>
    public static string ToWords(decimal amount, string currency = "تومان")
    {
        var value = (long)Math.Round(Math.Abs(amount), 0, MidpointRounding.AwayFromZero);
        if (value == 0) return string.IsNullOrEmpty(currency) ? "صفر" : $"صفر {currency}";

        var parts = new List<string>();
        foreach (var (scale, name) in Scales)
        {
            if (value < scale) continue;
            var chunk = value / scale;
            value %= scale;
            var text = ThreeDigitsToWords((int)chunk);
            if (text.Length > 0) parts.Add(chunk == 1 ? name : $"{text} {name}");
        }
        if (value > 0) parts.Add(ThreeDigitsToWords((int)value));

        var words = string.Join(" و ", parts);
        if (amount < 0) words = "منفی " + words;
        return string.IsNullOrEmpty(currency) ? words : $"{words} {currency}";
    }

    private static string ThreeDigitsToWords(int number)
    {
        if (number is < 0 or > 999) return "";
        var parts = new List<string>();
        var hundreds = number / 100;
        var rest = number % 100;
        if (hundreds > 0) parts.Add(Hundreds[hundreds]);
        if (rest is >= 10 and < 20)
        {
            parts.Add(Teens[rest - 10]);
        }
        else
        {
            var tens = rest / 10;
            var ones = rest % 10;
            if (tens > 1) parts.Add(Tens[tens]);
            if (ones > 0) parts.Add(Ones[ones]);
        }
        return string.Join(" و ", parts);
    }
}
