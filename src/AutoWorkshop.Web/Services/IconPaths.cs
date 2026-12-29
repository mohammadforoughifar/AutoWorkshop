namespace AutoWorkshop.Web.Services;

/// <summary>
/// پک آیکن‌های خطی پروژه (۲۴×۲۴، stroke) — بدون CDN و بدون فونت آیکن،
/// بنابراین هیچ‌وقت به «مربع تُخالی» تبدیل نمی‌شود. هر مقدار، مارک‌آپ داخلی svg است.
/// استفاده در Razor: &lt;Icon Name="wrench" /&gt; یا &lt;IconChip Name="wrench" Tone="violet" /&gt;
/// </summary>
public static class IconPaths
{
    private const string Fallback = """<circle cx="12" cy="12" r="7.5"/>""";

    private static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        // ---------- عمومی / ناوبری ----------
        ["home"] = """<path d="M4 10.5 12 4l8 6.5V20a1 1 0 0 1-1 1h-4v-5.5h-6V21H5a1 1 0 0 1-1-1z"/>""",
        ["dashboard"] = """<rect x="3" y="4" width="8" height="7" rx="1.5"/><rect x="13" y="4" width="8" height="7" rx="1.5"/><rect x="3" y="13" width="8" height="7" rx="1.5"/><rect x="13" y="13" width="8" height="7" rx="1.5"/>""",
        ["grid"] = """<rect x="3.5" y="3.5" width="7" height="7" rx="1.4"/><rect x="13.5" y="3.5" width="7" height="7" rx="1.4"/><rect x="3.5" y="13.5" width="7" height="7" rx="1.4"/><rect x="13.5" y="13.5" width="7" height="7" rx="1.4"/>""",
        ["menu"] = """<path d="M4 7h16M4 12h16M4 17h16"/>""",
        ["chevron"] = """<path d="m9.5 6 6 6-6 6"/>""",
        ["chevron-down"] = """<path d="m6 9.5 6 6 6-6"/>""",
        ["arrow-left"] = """<path d="M20 12H5M11 6l-6 6 6 6"/>""",
        ["arrow-right"] = """<path d="M4 12h15M13 6l6 6-6 6"/>""",
        ["arrow-up"] = """<path d="M12 20V5M6 11l6-6 6 6"/>""",
        ["arrow-down"] = """<path d="M12 4v15M6 13l6 6 6-6"/>""",
        ["arrow-up-right"] = """<path d="M7 17 17 7M9 7h8v8"/>""",
        ["chevron-up"] = """<path d="m6 14.5 6-6 6 6"/>""",
        ["chevron-left"] = """<path d="m14.5 6-6 6 6 6"/>""",
        ["chevron-right"] = """<path d="m9.5 6 6 6-6 6"/>""",
        ["circle"] = """<circle cx="12" cy="12" r="7.5"/>""",
        ["external"] = """<path d="M14 4h6v6"/><path d="M20 4 11 13"/><path d="M18 14v5.5a1.5 1.5 0 0 1-1.5 1.5h-11A1.5 1.5 0 0 1 4 19.5v-11A1.5 1.5 0 0 1 5.5 7H11"/>""",
        ["x"] = """<path d="M6 6l12 12M18 6 6 18"/>""",
        ["expand"] = """<path d="M9 4.5H4.5V9M15 19.5h4.5V15M19.5 9V4.5H15M4.5 15v4.5H9"/>""",
        ["power"] = """<path d="M12 3v8"/><path d="M6.6 6.8a8 8 0 1 0 10.8 0"/>""",
        ["sliders"] = """<path d="M4 7h9M17 7h3M4 17h5M13 17h7"/><circle cx="15" cy="7" r="2"/><circle cx="11" cy="17" r="2"/>""",
        ["search"] = """<circle cx="10.8" cy="10.8" r="6.6"/><path d="m20 20-4.4-4.4"/>""",

        // ---------- خودرو / تعمیرگاه ----------
        ["car"] = """<path d="M4 16v-2.6c0-.5.1-1 .4-1.5l1.6-2.7A2 2 0 0 1 7.7 8h8.6a2 2 0 0 1 1.7 1.2L19.6 12c.3.4.4.9.4 1.4V16"/><path d="M4 16h16"/><circle cx="7.5" cy="17.6" r="1.6"/><circle cx="16.5" cy="17.6" r="1.6"/>""",
        ["truck"] = """<path d="M2.5 7.5h9V17h-9z"/><path d="M11.5 11h3.6l2.9 3.1V17h-6.5z"/><circle cx="6" cy="18.6" r="1.6"/><circle cx="16.4" cy="18.6" r="1.6"/>""",
        ["wrench"] = """<path d="M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.8-3.8a6 6 0 0 1-8 8l-6.9 6.9a2.1 2.1 0 0 1-3-3l6.9-6.9a6 6 0 0 1 8-8Z"/>""",
        ["gear"] = """<circle cx="12" cy="12" r="3.2"/><path d="M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.2 5.2l2.1 2.1M16.7 16.7l2.1 2.1M18.8 5.2l-2.1 2.1M7.3 16.7l-2.1 2.1"/>""",
        ["bolt"] = """<path d="M13.5 2.5 5 13.6h5.4L10 21.5 19 10.4h-5.4z"/>""",
        ["palette"] = """<path d="M12 3a9 9 0 0 0 0 18c1.7 0 2-1.3 1.2-2.2-.9-1-.2-2.6 1.3-2.6H17a4 4 0 0 0 4-4c0-5-4-9.2-9-9.2Z"/><circle cx="8" cy="10" r="1.1"/><circle cx="12" cy="7.6" r="1.1"/><circle cx="16" cy="10" r="1.1"/>""",
        ["drop"] = """<path d="M12 3c4 4.6 6 7.3 6 9.7A6 6 0 0 1 6 12.7C6 10.3 8 7.6 12 3Z"/>""",
        ["fuel"] = """<path d="M5 21V5.5A1.5 1.5 0 0 1 6.5 4h5A1.5 1.5 0 0 1 13 5.5V21"/><path d="M3.5 21h11"/><path d="M13 9h2.5l3 3v6a1.5 1.5 0 0 0 3 0"/><path d="M7.2 8h4"/>""",
        ["road"] = """<path d="M7.5 3 4 21M16.5 3 20 21"/><path d="M12 4.5v3M12 11v3M12 17.5v3"/>""",
        ["traffic-light"] = """<rect x="8" y="2.5" width="8" height="19" rx="2.5"/><circle cx="12" cy="7.5" r="1.4"/><circle cx="12" cy="12" r="1.4"/><circle cx="12" cy="16.5" r="1.4"/>""",
        ["gauge"] = """<rect x="3" y="4.5" width="18" height="12" rx="2"/><path d="M8.5 20.5h7M12 16.5v4"/>""",
        ["history"] = """<path d="M12 7.5V12l3.5 2"/><path d="M3.8 12a8.2 8.2 0 1 0 2.4-5.8"/><path d="M3.5 4.5V9H8"/>""",
        ["compass"] = """<circle cx="12" cy="12" r="8.6"/><path d="m9 15 2-4 4-2-2 4z"/>""",
        ["bug"] = """<rect x="8" y="7.5" width="8" height="12" rx="4"/><path d="M8 12H4.5M20 12h-3.5M8.5 8 6 5.5M15.5 8 18 5.5M8.5 16.5 6 19M15.5 16.5 18 19"/>""",

        // ---------- انبار / سند ----------
        ["box"] = """<path d="M20.5 8.2v7.6a2 2 0 0 1-1 1.7l-6.7 3.9a2 2 0 0 1-2 0l-6.7-3.9a2 2 0 0 1-1-1.7V8.2a2 2 0 0 1 1-1.7l6.7-3.9a2 2 0 0 1 2 0l6.7 3.9a2 2 0 0 1 1 1.7Z"/><path d="m3.6 7.2 8.4 4.9 8.4-4.9"/><path d="M12 21.2v-9"/>""",
        ["receipt"] = """<path d="M5 3h14v18l-2.5-1.7-2.5 1.7-2-1.7-2 1.7L7.5 19.3 5 21z"/><path d="M9 8h6M9 12h6M9 16h3"/>""",
        ["clipboard"] = """<path d="M9 4.5h6a1 1 0 0 1 1 1V20a1 1 0 0 1-1 1H9a1 1 0 0 1-1-1V5.5a1 1 0 0 1 1-1Z"/><path d="M10 4.5V3h4v1.5"/><path d="M10.5 9.5h3M10.5 13h3M10.5 16.5h1.5"/>""",
        ["file"] = """<path d="M6.5 3h6.8L19 8.7V21H6.5z"/><path d="M13 3v6h6"/>""",
        ["folder"] = """<path d="M3.5 7.5A1.5 1.5 0 0 1 5 6h4l2 2.4h8a1.5 1.5 0 0 1 1.5 1.5v8.6A1.5 1.5 0 0 1 19 20H5a1.5 1.5 0 0 1-1.5-1.5z"/>""",
        ["database"] = """<ellipse cx="12" cy="6.5" rx="7.5" ry="3"/><path d="M4.5 6.5v11c0 1.7 3.4 3 7.5 3s7.5-1.3 7.5-3v-11"/><path d="M4.5 12c0 1.7 3.4 3 7.5 3s7.5-1.3 7.5-3"/>""",
        ["cart"] = """<path d="M3 4.5h2.2l2.5 10.5h9.6l2.2-7.5H6.2"/><circle cx="9" cy="19" r="1.5"/><circle cx="17" cy="19" r="1.5"/>""",
        ["tag"] = """<path d="M11 3H4v7l9.5 9.5a2 2 0 0 0 2.8 0l4.2-4.2a2 2 0 0 0 0-2.8z"/><circle cx="7.5" cy="6.5" r="1.3"/>""",
        ["upload"] = """<path d="M12 16.5V4.5M8 8.5 12 4.5l4 4"/><path d="M4.5 15v4.5h15V15"/>""",
        ["download"] = """<path d="M12 4.5v12M8 12.5l4 4 4-4"/><path d="M4.5 15v4.5h15V15"/>""",
        ["factory"] = """<path d="M3.5 21V10.5l5 3.5v-3.5l5 3.5V7l6.5-2v16z"/><path d="M7 17.5h.01M12 17.5h.01M17 17.5h.01"/>""",
        ["flask"] = """<path d="M9.5 3h5v4.2l4.3 8.6A3 3 0 0 1 16.1 20H7.9a3 3 0 0 1-2.7-4.2L9.5 7.2z"/><path d="M7.5 14h9"/>""",
        ["calculator"] = """<rect x="5.5" y="2.5" width="13" height="19" rx="2"/><path d="M8.5 6.5h7"/><path d="M9 11h.01M12 11h.01M15 11h.01M9 14.5h.01M12 14.5h.01M15 14.5h.01M9 18h.01M12 18h.01M15 18h.01"/>""",
        ["snowflake"] = """<path d="M12 2.5v19M3.8 7.2l16.4 9.6M20.2 7.2 3.8 16.8"/><path d="M9.5 4.5 12 7l2.5-2.5M9.5 19.5 12 17l2.5 2.5"/>""",
        ["scale"] = """<path d="M12 4v16M7 20h10"/><path d="m5 9 3.5-4L12 9zM12 9l3.5-4L19 9z"/>""",
        ["trash"] = """<path d="M4.5 7h15"/><path d="M9.5 7V4.5h5V7"/><path d="m6.8 7 1 13.5h8.4L17.2 7"/>""",
        ["edit"] = """<path d="M4.5 19.5h4L19 9a2.1 2.1 0 0 0-3-3L5.5 16.5z"/><path d="m14.5 6.5 3 3"/>""",
        ["plus"] = """<path d="M12 5v14M5 12h14"/>""",

        // ---------- مالی / مشتری ----------
        ["money"] = """<rect x="2.5" y="6.5" width="19" height="11" rx="2"/><circle cx="12" cy="12" r="2.6"/><path d="M6 12h.01M18 12h.01"/>""",
        ["card"] = """<rect x="2.5" y="5.5" width="19" height="13" rx="2.2"/><path d="M2.5 10h19"/><path d="M6 14.5h3"/>""",
        ["receipt-long"] = """<path d="M6 3h12v18l-2-1.4-2 1.4-2-1.4-2 1.4-2-1.4L6 21z"/><path d="M9.5 8h5M9.5 12h5M9.5 16h2.5"/>""",
        ["user"] = """<circle cx="12" cy="8" r="3.6"/><path d="M4.5 20.5c0-3.8 3.4-5.7 7.5-5.7s7.5 1.9 7.5 5.7"/>""",
        ["users"] = """<circle cx="9" cy="8.5" r="3.2"/><path d="M3 20c0-3.4 2.7-5.2 6-5.2s6 1.8 6 5.2"/><path d="M16 6.2a3 3 0 0 1 0 5.6M17.5 20c0-2.4-.7-4-2-5"/>""",
        ["briefcase"] = """<rect x="2.8" y="7" width="18.4" height="12.5" rx="2"/><path d="M9 7V5a1.5 1.5 0 0 1 1.5-1.5h3A1.5 1.5 0 0 1 15 5v2"/><path d="M2.8 12.5h18.4"/>""",
        ["bag"] = """<path d="M5 8h14l-1 12.5H6z"/><path d="M9 8V6a3 3 0 0 1 6 0v2"/>""",
        ["bell"] = """<path d="M18 16.5H6l1.4-2.2V10a4.6 4.6 0 0 1 9.2 0v4.3z"/><path d="M10 19.5a2 2 0 0 0 4 0"/>""",
        ["mail"] = """<rect x="2.5" y="5.5" width="19" height="13" rx="2"/><path d="m3 7 9 6 9-6"/>""",
        ["chat"] = """<path d="M4 5.5h16v10H9l-4 4v-4H4z"/><path d="M8 9.5h8M8 12.5h5"/>""",
        ["smartphone"] = """<rect x="7.5" y="2.5" width="9" height="19" rx="2"/><path d="M11 18.5h2"/>""",
        ["monitor"] = """<rect x="2.5" y="4" width="19" height="12.5" rx="2"/><path d="M8.5 20.5h7M12 16.5v4"/>""",
        ["mouse"] = """<rect x="7" y="2.5" width="10" height="19" rx="5"/><path d="M12 6v4"/>""",
        ["pointer"] = """<path d="M8.5 3.5 18 12l-4.2.6L16 18l-2.3 1.2-2.1-5.4-3.1 2.4z"/>""",
        ["monitor-network"] = """<circle cx="12" cy="12" r="1.8"/><path d="M12 5a7 7 0 0 1 7 7M12 19a7 7 0 0 1-7-7"/><path d="M12 8.5A3.5 3.5 0 0 1 15.5 12M12 15.5A3.5 3.5 0 0 1 8.5 12"/>""",
        ["pin"] = """<path d="M12 21s6.5-6.2 6.5-10.5a6.5 6.5 0 0 0-13 0C5.5 14.8 12 21 12 21Z"/><circle cx="12" cy="10.2" r="2.3"/>""",

        // ---------- وضعیت ----------
        ["warning"] = """<path d="M10.3 4.1 2.2 18a2 2 0 0 0 1.7 3h16.2a2 2 0 0 0 1.7-3L13.7 4.1a2 2 0 0 0-3.4 0Z"/><path d="M12 9.5v4.2M12 17h.01"/>""",
        ["check"] = """<path d="m4.5 12.5 5 5L20 7"/>""",
        ["check-circle"] = """<circle cx="12" cy="12" r="8.6"/><path d="m8.4 12.2 2.5 2.5 4.7-5.2"/>""",
        ["x-circle"] = """<circle cx="12" cy="12" r="8.6"/><path d="m9 9 6 6M15 9l-6 6"/>""",
        ["ban"] = """<circle cx="12" cy="12" r="8.6"/><path d="M6.4 6.4l11.2 11.2"/>""",
        ["clock"] = """<circle cx="12" cy="12" r="8.6"/><path d="M12 7v5.3l3.6 2.2"/>""",
        ["alarm"] = """<circle cx="12" cy="13.2" r="7.4"/><path d="M12 9.8v3.6l2.4 1.4"/><path d="M5 3.5 3.2 5.6M19 3.5l1.8 2.1"/>""",
        ["pause"] = """<path d="M9 5v14M15 5v14"/>""",
        ["eye"] = """<path d="M2.5 12S6 6 12 6s9.5 6 9.5 6-3.5 6-9.5 6-9.5-6-9.5-6Z"/><circle cx="12" cy="12" r="2.6"/>""",
        ["sparkle"] = """<path d="M12 3.5 13.8 9l5.7 1.8-5.7 1.8L12 18.5l-1.8-5.9L4.5 10.8 10.2 9z"/>""",
        ["star"] = """<path d="m12 3.5 2.7 5.6 6.1.8-4.5 4.2 1.1 6-5.4-3-5.4 3 1.1-6L3.2 9.9l6.1-.8z"/>""",
        ["trophy"] = """<path d="M8 4h8v4.5a4 4 0 0 1-8 0z"/><path d="M8 5.5H5.5v1.8a3 3 0 0 0 3 3M16 5.5h2.5v1.8a3 3 0 0 1-3 3"/><path d="M12 12.5V16M9.5 20h5"/>""",
        ["flag"] = """<path d="M6 21V3.5h11l-2 4 2 4H6"/>""",
        ["dot"] = """<circle cx="12" cy="12" r="4.8" fill="currentColor" stroke="none"/>""",
        ["help"] = """<circle cx="12" cy="12" r="8.6"/><path d="M9.6 9.4a2.5 2.5 0 1 1 3.4 2.3c-.7.3-1 .9-1 1.6v.3"/><path d="M12 17h.01"/>""",
        ["shield"] = """<path d="M12 3 4.5 6v6c0 4.4 3.2 7.6 7.5 9 4.3-1.4 7.5-4.6 7.5-9V6z"/>""",
        ["lock"] = """<rect x="4.5" y="10.5" width="15" height="10.5" rx="2"/><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5"/>""",
        ["key"] = """<circle cx="8" cy="8" r="4.2"/><path d="m11 11 9 9M17 17l-2 2M14 14l-2 2"/>""",
        ["link"] = """<path d="M10 13.5a4 4 0 0 0 5.7 0l2.6-2.6a4 4 0 0 0-5.7-5.7l-1.5 1.5"/><path d="M14 10.5a4 4 0 0 0-5.7 0l-2.6 2.6a4 4 0 0 0 5.7 5.7l1.5-1.5"/>""",
        ["clip"] = """<path d="M15.5 6.5 8.4 13.6a2.6 2.6 0 0 0 3.7 3.7l7.1-7.1a4.6 4.6 0 0 0-6.5-6.5L5.6 10.4"/>""",
        ["camera"] = """<path d="M4 8.5h3l1.5-2.2h7L17 8.5h3a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1v-9a1 1 0 0 1 1-1Z"/><circle cx="12" cy="13.4" r="3.1"/>""",
        ["image"] = """<rect x="3" y="4.5" width="18" height="15" rx="2"/><circle cx="8.5" cy="10" r="1.6"/><path d="m4 17 4.5-4.5L13 17l3-3 4 4"/>""",
        ["video"] = """<rect x="2.5" y="6.5" width="13" height="11" rx="2"/><path d="m16 11 5.5-2.8v7.6L16 13z"/>""",
        ["mask"] = """<path d="M4 6.5c3 1.5 13 1.5 16 0v5c0 5.5-3.6 8.5-8 8.5s-8-3-8-8.5z"/><circle cx="9" cy="11.5" r="1.2"/><circle cx="15" cy="11.5" r="1.2"/>""",
        ["save"] = """<path d="M18.5 21h-13A1.5 1.5 0 0 1 4 19.5v-15A1.5 1.5 0 0 1 5.5 3H16l4 4v13.5A1.5 1.5 0 0 1 18.5 21Z"/><path d="M16.5 21v-7h-9v7"/><path d="M8 3v4.5h6"/>""",
        ["printer"] = """<path d="M7 9V3.5h10V9"/><path d="M7 18H5a1.5 1.5 0 0 1-1.5-1.5V12A1.5 1.5 0 0 1 5 10.5h14A1.5 1.5 0 0 1 20.5 12v4.5A1.5 1.5 0 0 1 19 18h-2"/><path d="M7.5 14.5h9V21h-9z"/>""",
        ["refresh"] = """<path d="M20.5 12a8.5 8.5 0 1 1-2.6-6"/><path d="M20.5 3.5V9H15"/>""",
        ["calendar"] = """<rect x="3.5" y="5" width="17" height="16" rx="2"/><path d="M8 2.5V6M16 2.5V6M3.5 10.5h17"/>""",
        ["chart"] = """<path d="M4 20V10M9.5 20V5M15 20v-6M20.5 20H3.5"/>""",
        ["chart-up"] = """<path d="M3.5 17.5 9 12l3.5 3.5L20.5 7"/><path d="M15.5 7h5v5"/>"""
    };

    /// <summary>
    /// نگاشت ایموجی → نام آیکن. برای داده‌هایی که از قبل ایموجی ذخیره کرده‌اند
    /// (مثل «آیکن نوع سند») تا بدون مهاجرت دیتابیس، همان مقدار ذخیره‌شده به شکل آیکن خطی نمایش داده شود.
    /// </summary>
    private static readonly Dictionary<string, string> EmojiMap = new(StringComparer.Ordinal)
    {
        ["\U0001F4E5"] = "download", ["\U0001F4E4"] = "upload", ["\U0001F4E6"] = "box",
        ["\U0001F69A"] = "truck", ["\U0001F501"] = "refresh", ["\U0001F504"] = "refresh",
        ["\u21A9"] = "arrow-left", ["\U0001F527"] = "wrench", ["\U0001F9F0"] = "box",
        ["\U0001F6D2"] = "cart", ["\U0001F9FE"] = "receipt", ["\U0001F4DD"] = "file",
        ["\U0001F4C4"] = "file", ["\u2696"] = "scale", ["\u274C"] = "x-circle",
        ["\U0001F5D1"] = "trash", ["\U0001F52C"] = "flask", ["\U0001F3ED"] = "factory",
        ["\U0001F4A7"] = "drop", ["\U0001F9F4"] = "flask", ["\u26A1"] = "bolt",
        ["\U0001F6E0"] = "wrench", ["\U0001F4CA"] = "chart", ["\U0001F4C8"] = "chart-up",
        ["\u23F3"] = "clock", ["\u23F0"] = "alarm", ["\U0001F3F7"] = "tag",
        ["\u2B50"] = "star", ["\U0001F3A8"] = "palette", ["\U0001F697"] = "car",
        ["\U0001F698"] = "car", ["\U0001F4B3"] = "card", ["\U0001F4B0"] = "money",
        ["\U0001F4B5"] = "money", ["\U0001F4C5"] = "calendar", ["\U0001F50D"] = "search",
        ["\U0001F50E"] = "search", ["\u2315"] = "search", ["\u2705"] = "check-circle",
        ["\u26A0"] = "warning", ["\U0001F4CB"] = "clipboard", ["\U0001F464"] = "user",
        ["\U0001F465"] = "users", ["\U0001F3E0"] = "home", ["\U0001F5C2"] = "folder",
        ["\U0001F4C1"] = "folder", ["\U0001F9EE"] = "calculator", ["\U0001F5A8"] = "printer",
        ["\U0001F4BE"] = "save", ["\U0001F512"] = "lock", ["\U0001F510"] = "lock",
        ["\U0001F511"] = "key", ["\U0001F6E1"] = "shield", ["\u26D4"] = "ban",
        ["\U0001F6AB"] = "ban", ["\u2753"] = "help", ["\U0001F4CD"] = "pin",
        ["\U0001F517"] = "link", ["\U0001F6E3"] = "road", ["\U0001F6A6"] = "traffic-light",
        ["\U0001F3C1"] = "flag", ["\U0001F3C6"] = "trophy", ["\u2728"] = "sparkle",
        ["\U0001F389"] = "sparkle", ["\U0001F441"] = "eye", ["\U0001F4F7"] = "camera",
        ["\U0001F4F8"] = "camera", ["\U0001F5BC"] = "image", ["\U0001F3A5"] = "video",
        ["\U0001F4F1"] = "smartphone", ["\U0001F5A5"] = "monitor", ["\U0001F4E1"] = "monitor-network",
        ["\U0001F514"] = "bell", ["\U0001F4E8"] = "mail", ["\U0001F4CE"] = "clip",
        ["\U0001F41E"] = "bug", ["\U0001F9CA"] = "snowflake",
        ["\u26FD"] = "fuel", ["\u2795"] = "plus", ["\U0001F4BC"] = "briefcase",
        ["\U0001F392"] = "bag", ["\U0001F3AD"] = "mask", ["\U0001F9ED"] = "compass",
        ["\U0001F5C4"] = "database", ["\U0001F5E3"] = "chat", ["\u2716"] = "x",
        ["\u2715"] = "x", ["\u23F8"] = "pause", ["\U0001F534"] = "dot",
        ["\u2611"] = "check-circle", ["\u2714"] = "check"
    };

    /// <summary>نام آیکن معادل یک ایموجی ذخیره‌شده؛ ناشناخته → "tag".</summary>
    public static string FromEmoji(string? emoji)
    {
        if (string.IsNullOrWhiteSpace(emoji)) return "tag";
        var text = emoji.Replace("\uFE0F", "").Trim();
        if (text.Length == 0) return "tag";
        // اگر از قبل نام آیکن باشد، همان را برگردان
        if (Map.ContainsKey(text)) return text.Trim();
        return EmojiMap.TryGetValue(text, out var name) ? name : "tag";
    }

    /// <summary>مارک‌آپ داخلی svg برای نام آیکن؛ نام ناشناخته → دایرهٔ ساده.</summary>
    public static string Get(string? name) =>
        name is not null && Map.TryGetValue(name.Trim(), out var inner) ? inner : Fallback;

    public static bool Exists(string? name) => name is not null && Map.ContainsKey(name.Trim());

    public static IEnumerable<string> Names => Map.Keys;
}
