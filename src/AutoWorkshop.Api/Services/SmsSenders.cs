using System.Text.Json;
using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api.Services;

public interface ISmsSender
{
    Task<string?> SendOtpAsync(string receptor, string code, CancellationToken cancellationToken = default);
    Task<string?> SendTextAsync(string receptor, string message, CancellationToken cancellationToken = default);
}

/// <summary>Development-only sender. It never sends real SMS and is not registered in Production.</summary>
public sealed class ConsoleSmsSender(ILogger<ConsoleSmsSender> logger) : ISmsSender
{
    public Task<string?> SendOtpAsync(string receptor, string code, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[DEV ONLY] OTP delivery simulated for {MaskedPhone}; code is not written to logs.", MaskPhone(receptor));
        return Task.FromResult<string?>(null);
    }

    public Task<string?> SendTextAsync(string receptor, string message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[DEV ONLY] SMS delivery simulated for {MaskedPhone}; message body is not written to logs.", MaskPhone(receptor));
        return Task.FromResult<string?>(null);
    }

    internal static string MaskPhone(string phone)
        => phone.Length < 4 ? "••••" : new string('•', phone.Length - 4) + phone[^4..];
}

/// <summary>Kavenegar VerifyLookup + standard SMS adapter. API key remains server-side and is not logged.</summary>
public sealed class KavenegarSmsSender(HttpClient http, IConfiguration configuration, WorkshopDbContext db) : ISmsSender
{
    public async Task<string?> SendOtpAsync(string receptor, string code, CancellationToken cancellationToken = default)
    {
        var settings = await GetSettingsAsync();
        var apiKey = GetApiKey();
        var template = !string.IsNullOrWhiteSpace(settings?.VerifyTemplate)
            ? settings.VerifyTemplate : configuration["Sms:Kavenegar:VerifyTemplate"];
        if (string.IsNullOrWhiteSpace(template))
            throw new InvalidOperationException("نام الگوی VerifyLookup در تنظیمات پیامک وارد نشده است.");
        var url = $"https://api.kavenegar.com/v1/{Uri.EscapeDataString(apiKey)}/verify/lookup.json" +
                  $"?receptor={Uri.EscapeDataString(receptor)}&token={Uri.EscapeDataString(code)}&template={Uri.EscapeDataString(template)}";
        return await SendKavenegarRequestAsync(url, cancellationToken);
    }

    public async Task<string?> SendTextAsync(string receptor, string message, CancellationToken cancellationToken = default)
    {
        var settings = await GetSettingsAsync();
        var apiKey = GetApiKey();
        var sender = !string.IsNullOrWhiteSpace(settings?.SenderNumber)
            ? settings.SenderNumber : configuration["Sms:Kavenegar:Sender"];
        if (string.IsNullOrWhiteSpace(sender))
            throw new InvalidOperationException("شمارهٔ ارسال‌کنندهٔ کاوه‌نگار در تنظیمات وارد نشده است.");
        var url = $"https://api.kavenegar.com/v1/{Uri.EscapeDataString(apiKey)}/sms/send.json" +
                  $"?receptor={Uri.EscapeDataString(receptor)}&sender={Uri.EscapeDataString(sender)}&message={Uri.EscapeDataString(message)}";
        return await SendKavenegarRequestAsync(url, cancellationToken);
    }

    private string GetApiKey()
    {
        var apiKey = configuration["Sms:Kavenegar:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("API Key کاوه‌نگار تنظیم نشده است؛ متغیر Sms__Kavenegar__ApiKey را روی سرور تنظیم کنید.");
        return apiKey;
    }

    private async Task<SmsGatewaySettings?> GetSettingsAsync()
    {
        var settings = await db.SmsGatewaySettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1);
        if (settings?.Enabled != true)
            throw new InvalidOperationException("ارسال پیامک در صفحهٔ تنظیمات پیامک فعال نشده است.");
        return settings;
    }

    private async Task<string?> SendKavenegarRequestAsync(string url, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(url, cancellationToken);
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"درگاه کاوه‌نگار پاسخ HTTP {(int)response.StatusCode} داد.");
        try
        {
            using var json = JsonDocument.Parse(payload);
            var root = json.RootElement;
            var status = root.TryGetProperty("return", out var ret) && ret.TryGetProperty("status", out var statusElement)
                ? statusElement.GetInt32() : 0;
            if (status != 200)
            {
                var message = root.TryGetProperty("return", out ret) && ret.TryGetProperty("message", out var msg) ? msg.GetString() : null;
                throw new InvalidOperationException("ارسال پیامک از کاوه‌نگار ناموفق بود: " + (message ?? "پاسخ نامعتبر"));
            }
            if (root.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array && entries.GetArrayLength() > 0
                && entries[0].TryGetProperty("messageid", out var messageId))
                return messageId.ToString();
            return null;
        }
        catch (JsonException) { throw new InvalidOperationException("پاسخ درگاه کاوه‌نگار قابل خواندن نیست."); }
    }

    public static string NormalizeIranianMobile(string raw)
    {
        var value = IranianPlate.NormalizeDigits(raw).Trim();
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("0098", StringComparison.Ordinal)) digits = "0" + digits[4..];
        else if (digits.StartsWith("98", StringComparison.Ordinal)) digits = "0" + digits[2..];
        else if (digits.Length == 10 && digits.StartsWith('9')) digits = "0" + digits;
        if (digits.Length != 11 || !digits.StartsWith("09", StringComparison.Ordinal) || digits.Any(c => !char.IsAsciiDigit(c)))
            throw new InvalidOperationException("شمارهٔ همراه مشتری برای ارسال پیامک معتبر نیست.");
        return digits;
    }
}
