using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.StaticFiles;
using AutoWorkshop.Domain;
using AutoWorkshop.Web;
using AutoWorkshop.Web.Components;
using AutoWorkshop.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/access-denied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();

var apiBase = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5101";
builder.Services.AddScoped<ActorHeaderHandler>();
builder.Services.AddHttpClient<WorkshopApiClient>(client =>
    {
        client.BaseAddress = new Uri(apiBase);
        var apiKey = builder.Configuration["ApiKey"];
        if (!string.IsNullOrWhiteSpace(apiKey)) client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
    })
    .AddHttpMessageHandler<ActorHeaderHandler>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

var staticContentTypes = new FileExtensionContentTypeProvider();
staticContentTypes.Mappings[".glb"] = "model/gltf-binary";
app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = staticContentTypes });
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.MapCustomerPortalWebEndpoints();

// پروکسی عکس‌های آسیب: مرورگر عکس را از خود وب می‌گیرد و وب از API می‌خواند
app.MapGet("/damage-photos/{fileName}", async (string fileName, WorkshopApiClient api) =>
{
    var result = await api.DownloadUploadAsync($"/uploads/damages/{fileName}");
    return result is null ? Results.NotFound() : Results.File(result.Value.Bytes, result.Value.ContentType);
});
app.MapGet("/tech-photos/{fileName}", async (string fileName, WorkshopApiClient api) =>
{
    var result = await api.DownloadUploadAsync($"/uploads/images/{fileName}");
    return result is null ? Results.NotFound() : Results.File(result.Value.Bytes, result.Value.ContentType);
});

// ورود: فرم ساده HTML به اینجا پست می‌شود تا کوکی روی پاسخ ست شود (داخل کامپوننت Blazor ممکن نیست)
app.MapPost("/auth/login", async (HttpContext ctx, WorkshopApiClient api) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var username = form["username"].ToString();
    var password = form["password"].ToString();
    var returnUrl = form["returnUrl"].ToString();
    UserDto? user;
    try { user = await api.ValidateLoginAsync(username, password); }
    catch (HttpRequestException)
    {
        // API روی پورت 5101 اجرا نیست — به‌جای صفحه خطای خام، راهنمای روشن نشان بده
        return Results.Redirect("/login?error=api");
    }
    if (user is null) return Results.Redirect("/login?error=1");
    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new(ClaimTypes.Name, user.Username),
        new("FullName", user.FullName),
        new(ClaimTypes.Role, user.Role.ToString())
    };
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
        new AuthenticationProperties { IsPersistent = false });
    return Results.Redirect(string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith('/') ? "/" : returnUrl);
}).DisableAntiforgery();

app.MapPost("/auth/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
}).DisableAntiforgery();

app.MapGet("/auth/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
});

app.Run();
