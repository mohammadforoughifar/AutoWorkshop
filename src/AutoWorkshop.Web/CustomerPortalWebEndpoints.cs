using System.Net.Http;
using System.Text.Json;
using AutoWorkshop.Domain;
using AutoWorkshop.Web.Services;

namespace AutoWorkshop.Web;

/// <summary>
/// پل امن بین مرورگر و API Portal. توکن جلسه فقط در کوکی HttpOnly مرورگر و هدر سرور به سرور
/// نگهداری می‌شود؛ هرگز در HTML یا پاسخ JSON ورود برگردانده نمی‌شود.
/// </summary>
public static class CustomerPortalWebEndpoints
{
    public static IEndpointRouteBuilder MapCustomerPortalWebEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/portal", ServePortalPage);

        app.MapPost("/portal-api/otp/send", async (HttpContext ctx, PortalOtpRequest req, WorkshopApiClient api)
            => await ForwardAsync(ctx, api, HttpMethod.Post, "api/portal/otp/send", req));
        app.MapPost("/portal-api/otp/verify", async (HttpContext ctx, PortalOtpVerifyRequest req, WorkshopApiClient api)
            => await ForwardAsync(ctx, api, HttpMethod.Post, "api/portal/otp/verify", req, verifyLogin: true));
        app.MapGet("/portal-api/session", async (HttpContext ctx, WorkshopApiClient api)
            => await ForwardAsync(ctx, api, HttpMethod.Get, "api/portal/session", null, sessionProbe: true));
        app.MapGet("/portal-api/overview", async (HttpContext ctx, WorkshopApiClient api)
            => await ForwardAsync(ctx, api, HttpMethod.Get, "api/portal/overview", null));
        app.MapPost("/portal-api/appointments", async (HttpContext ctx, CreatePortalAppointmentRequest req, WorkshopApiClient api)
            => await ForwardAsync(ctx, api, HttpMethod.Post, "api/portal/appointments", req));
        app.MapPost("/portal-api/appointments/{id:int}/cancel", async (HttpContext ctx, int id, WorkshopApiClient api)
            => await ForwardAsync(ctx, api, HttpMethod.Post, $"api/portal/appointments/{id}/cancel", null));
        app.MapPost("/portal-api/logout", async (HttpContext ctx, WorkshopApiClient api) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            ctx.Response.Headers.Vary = "Cookie";
            var token = ctx.Request.Cookies[CustomerPortalDefaults.CookieName];
            try
            {
                using var response = await api.SendPortalAsync(HttpMethod.Post, "api/portal/logout", null, token);
            }
            catch (HttpRequestException) { /* خروج محلی حتی اگر API موقتاً در دسترس نباشد */ }
            ctx.Response.Cookies.Delete(CustomerPortalDefaults.CookieName, new CookieOptions { Path = "/" });
            return Results.Ok(new { revoked = true });
        });
        return app;
    }

    private static IResult ServePortalPage(HttpContext ctx, IWebHostEnvironment env)
    {
        // HTML و JavaScriptِ Portal نباید در cache مرورگر یا پروکسی میانی بمانند؛
        // در غیر این صورت پس از انتشار نسخهٔ جدید، صفحهٔ قدیمی یا کد آزمایشی قبلی نمایش داده می‌شود.
        ctx.Response.Headers.CacheControl = "no-store";
        ctx.Response.Headers.Vary = "Cookie";
        var path = Path.Combine(env.ContentRootPath, "wwwroot", "portal.html");
        return File.Exists(path) ? Results.File(path, "text/html; charset=utf-8") : Results.NotFound();
    }

    private static async Task<IResult> ForwardAsync(
        HttpContext ctx, WorkshopApiClient api, HttpMethod method, string path, object? body, bool verifyLogin = false, bool sessionProbe = false)
    {
        // پاسخ‌های Portal وابسته به کوکی جلسه هستند و نباید توسط cache به کاربر دیگر برسد.
        ctx.Response.Headers.CacheControl = "no-store";
        ctx.Response.Headers.Vary = "Cookie";
        var token = ctx.Request.Cookies[CustomerPortalDefaults.CookieName];
        if (sessionProbe && string.IsNullOrWhiteSpace(token))
            return Results.Ok(new { authenticated = false });
        try
        {
            using var response = await api.SendPortalAsync(method, path, body, token);
            var bytes = await response.Content.ReadAsByteArrayAsync();
            var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/json; charset=utf-8";
            if (sessionProbe && response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                return Results.Ok(new { authenticated = false });
            if (!verifyLogin || !response.IsSuccessStatusCode)
                return Results.Content(System.Text.Encoding.UTF8.GetString(bytes), contentType, System.Text.Encoding.UTF8, (int)response.StatusCode);

            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (!root.TryGetProperty("sessionToken", out var tokenProperty) ||
                string.IsNullOrWhiteSpace(tokenProperty.GetString()))
                return Results.Json(new { message = "پاسخ ورود API معتبر نبود." }, statusCode: StatusCodes.Status502BadGateway);

            var sessionToken = tokenProperty.GetString()!;
            var expiresAt = root.GetProperty("expiresAt").GetDateTime();
            ctx.Response.Cookies.Append(CustomerPortalDefaults.CookieName, sessionToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = ctx.Request.IsHttps || string.Equals(ctx.Request.Headers["X-Forwarded-Proto"].ToString(), "https", StringComparison.OrdinalIgnoreCase),
                SameSite = SameSiteMode.Lax,
                Path = "/",
                Expires = expiresAt,
                IsEssential = true
            });
            // توکن جلسه را از پاسخ مرورگر حذف می‌کنیم؛ فقط اطلاعات غیرحساس مشتری برمی‌گردد.
            JsonElement? customer = root.TryGetProperty("customer", out var customerProperty) ? customerProperty.Clone() : (JsonElement?)null;
            var safePayload = JsonSerializer.SerializeToUtf8Bytes(new { expiresAt, customer });
            return Results.Content(System.Text.Encoding.UTF8.GetString(safePayload), "application/json; charset=utf-8", System.Text.Encoding.UTF8, StatusCodes.Status200OK);
        }
        catch (HttpRequestException)
        {
            return Results.Json(new { message = "ارتباط با سرویس تعمیرگاه برقرار نشد؛ چند لحظه دیگر تلاش کنید." },
                statusCode: StatusCodes.Status502BadGateway);
        }
        catch (JsonException)
        {
            return Results.Json(new { message = "پاسخ سرویس ورود قابل خواندن نبود." }, statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
