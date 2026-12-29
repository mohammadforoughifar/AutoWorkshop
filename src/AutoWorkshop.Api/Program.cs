using System.Text.Json;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using AutoWorkshop.Api.Services;
using AutoWorkshop.Api;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // AutoPro and Totall intentionally keep similarly named DTOs in separate namespaces.
    // Use full CLR names so their OpenAPI schemas do not collide (e.g. WarehouseInput).
    options.CustomSchemaIds(type => type.FullName?.Replace('+', '.') ?? type.Name);
});
builder.Services.AddSignalR();
builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(20) });
if (builder.Environment.IsDevelopment() && string.Equals(builder.Configuration["Sms:Provider"], "Console", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddScoped<ISmsSender, ConsoleSmsSender>();
else
    builder.Services.AddScoped<ISmsSender, KavenegarSmsSender>();
builder.Services.AddHostedService<EstimateReminderWorker>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

// دیتابیس: پیش‌فرض SQL Server (محیط واقعی تعمیرگاه).
// فقط برای اجرای نمایشی/توسعه محلی بدون SQL Server می‌توان Provider را روی Sqlite گذاشت.
var provider = builder.Configuration["Database:Provider"] ?? "SqlServer";
builder.Services.AddScoped<TotallInventoryDocumentOperations>();
builder.Services.AddDbContext<WorkshopDbContext>(opt =>
{
    if (string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase))
        opt.UseSqlite(builder.Configuration.GetConnectionString("Sqlite"));
    else
        opt.UseSqlServer(builder.Configuration.GetConnectionString("Default"));
});

var app = builder.Build();
var inventoryPostingStartupValidated = false;
var inventoryCutoverRequested = builder.Configuration.GetValue("Inventory:EnableDocumentPosting", false)
    || builder.Configuration.GetValue("Inventory:CutoverCompleted", false);
app.UseCors();
// خطاهای سرور با پیام واقعی برمی‌گردند تا علت دقیق (مثلا خطای SQL) در صفحه دیده شود، نه فقط «500»
app.UseExceptionHandler(handler => handler.Run(async ctx =>
{
    var ex = ctx.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    Console.WriteLine("[API ERROR] " + ex);
    ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await ctx.Response.WriteAsJsonAsync(new
    {
        message = "خطای داخلی سرور: " + (ex?.Message ?? "نامشخص"),
        detail = ex?.InnerException?.Message
    });
}));
// عکس‌های آسیب در پوشه uploads کنار API نگهداری و با مسیر /uploads سرو می‌شوند
var uploadsRoot = Path.Combine(app.Environment.ContentRootPath, "uploads", "damages");
Directory.CreateDirectory(uploadsRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsRoot),
    RequestPath = "/uploads/damages"
});
var imagesRoot = Path.Combine(app.Environment.ContentRootPath, "uploads", "images");
Directory.CreateDirectory(imagesRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(imagesRoot),
    RequestPath = "/uploads/images"
});
// Swagger در همه محیط‌ها با مسیر صریح: ریشه سایت کاربر را مستقیم به مستندات API می‌برد.
// (قبلا فقط Development بود و نشانی نسبی داشت؛ پشت پروکسی/اجرای غیرتوسعه‌ای خطای «Select a definition» می‌داد.)
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "AutoWorkshop API v1");
    c.RoutePrefix = "swagger";
});
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

// کلید سرویس بین وب و API: اگر Api:ApiKey تنظیم شده باشد، همه /apiها (جز health) این هدر را می‌خواهند.
// توجه فاز ۲: این «کلید سرویس» است، نه احراز هویت کاربر نهایی در API — JWT کاربری در سخت‌سازی بعدی می‌آید.
var apiKey = builder.Configuration["Api:ApiKey"];
app.Use(async (ctx, next) =>
{
    if (!string.IsNullOrWhiteSpace(apiKey)
        && ctx.Request.Path.StartsWithSegments("/api")
        && !ctx.Request.Path.Equals("/api/health", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(ctx.Request.Headers["X-Api-Key"], apiKey, StringComparison.Ordinal))
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await ctx.Response.WriteAsJsonAsync(new { message = "کلید سرویس API معتبر نیست." });
        return;
    }
    await next();
});

// مجوز سمت API برای عملیات انبار: کلید سرویس به‌تنهایی مجوز کاربر نیست.
// وب فقط نقش کاربرِ واردشده را از کوکی احراز هویت به این هدر منتقل می‌کند.
// API باید پشت سرویس وب بماند و Api:ApiKey محرمانه باشد؛ هدر نقش به‌تنهایی credential نیست.
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path;
    var isInventoryEndpoint = path.StartsWithSegments("/api/inventory")
        || path.StartsWithSegments("/api/totall-inventory")
        || (path.StartsWithSegments("/api/partrequests")
            && path.Value?.EndsWith("/totall-delivery", StringComparison.OrdinalIgnoreCase) == true);
    var isPartMasterMutation = path.Equals("/api/parts", StringComparison.OrdinalIgnoreCase)
        && HttpMethods.IsPost(ctx.Request.Method)
        || path.StartsWithSegments("/api/parts")
            && (HttpMethods.IsPut(ctx.Request.Method)
                || path.Value?.Contains("/stock-adjustment", StringComparison.OrdinalIgnoreCase) == true);

    if (!isInventoryEndpoint && !isPartMasterMutation)
    {
        await next();
        return;
    }

    var role = ctx.Request.Headers["X-Acting-Role"].FirstOrDefault();
    if (!string.Equals(role, nameof(UserRole.Admin), StringComparison.Ordinal)
        && !string.Equals(role, nameof(UserRole.WarehouseKeeper), StringComparison.Ordinal))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { message = "برای عملیات انبار، ورود با نقش مدیر یا انباردار لازم است." });
        return;
    }

    await next();
});

// Fail closed: if cutover flags are requested but startup validation did not pass, block every stock-posting workflow.
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path.Value ?? "";
    var isPartPostingMutation = (ctx.Request.Path.Equals("/api/parts", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsPost(ctx.Request.Method))
        || (ctx.Request.Path.StartsWithSegments("/api/parts") && path.Contains("/stock-adjustment", StringComparison.OrdinalIgnoreCase));
    var isRequestPostingMutation = ctx.Request.Path.StartsWithSegments("/api/partrequests")
        && (path.EndsWith("/deliver", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/totall-delivery", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/consume", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/return", StringComparison.OrdinalIgnoreCase));
    var isDocumentPosting = ctx.Request.Path.StartsWithSegments("/api/inventory/documents")
        && path.EndsWith("/post", StringComparison.OrdinalIgnoreCase);
    var isPostingMutation = isPartPostingMutation || isRequestPostingMutation || isDocumentPosting;
    if (InventoryCutoverGuard.ShouldBlockStockPosting(inventoryCutoverRequested, inventoryPostingStartupValidated) && isPostingMutation)
    {
        ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await ctx.Response.WriteAsJsonAsync(new { message = "قطعی‌سازی انبار در شروع سرویس از پیش‌بررسی ایمنی عبور نکرده است؛ عملیات موجودی تا رفع موارد گزارش‌شده مسدود است." });
        return;
    }
    await next();
});

// ثبت رویدادها (Audit): هر عملیات تغییردهنده API با کاربر انجام‌دهنده ذخیره می‌شود.
// کاربر از هدر X-Acting-User می‌آید (وب آن را از روی لاگین فعلی می‌فرستد)؛ فراخوانی مستقیم API «مستقیم/API» ثبت می‌شود.
app.Use(async (ctx, next) =>
{
    var isAuditPath = ctx.Request.Path.StartsWithSegments("/api")
        && !ctx.Request.Path.Equals("/api/health", StringComparison.OrdinalIgnoreCase)
        && !ctx.Request.Path.StartsWithSegments("/api/audit-logs");
    var isMutation = HttpMethods.IsPost(ctx.Request.Method) || HttpMethods.IsPut(ctx.Request.Method) || HttpMethods.IsDelete(ctx.Request.Method);
    if (!isAuditPath || !isMutation) { await next(); return; }

    // برای ورود ناموفق هم رویداد می‌خواهیم؛ نام کاربری از بدنه خوانده می‌شود
    string? loginUsername = null;
    if (ctx.Request.Path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Request.EnableBuffering();
        using var reader = new StreamReader(ctx.Request.Body, leaveOpen: true);
        var bodyText = await reader.ReadToEndAsync();
        ctx.Request.Body.Position = 0;
        try
        {
            using var doc = JsonDocument.Parse(bodyText);
            if (doc.RootElement.TryGetProperty("username", out var u)) loginUsername = u.GetString();
        }
        catch { /* بدنه نامعتبر؛ رویداد بدون نام ثبت می‌شود */ }
    }

    // گرفتن شناسه ساخته‌شده از پاسخ (برای ساخت‌های 201)
    var originalBody = ctx.Response.Body;
    using var buffer = new MemoryStream();
    ctx.Response.Body = buffer;
    await next();
    var responseText = "";
    if (buffer.Length > 0)
    {
        buffer.Position = 0;
        responseText = await new StreamReader(buffer).ReadToEndAsync();
        buffer.Position = 0;
        await buffer.CopyToAsync(originalBody);
    }
    ctx.Response.Body = originalBody;

    try
    {
        var requestPath = ctx.Request.Path.Value ?? "";
        var safeAuditPath = requestPath;
        if (requestPath.StartsWith("/api/public/estimates/", StringComparison.OrdinalIgnoreCase))
        {
            var pathParts = requestPath.Split('/');
            if (pathParts.Length > 4) pathParts[4] = "[token-redacted]";
            safeAuditPath = string.Join('/', pathParts);
        }
        var (action, entityType, entityIdFromPath) = DescribeAudit(ctx.Request.Method, requestPath);
        string? entityId = entityIdFromPath;
        if (entityId is null && responseText.StartsWith("{"))
        {
            try
            {
                using var doc = JsonDocument.Parse(responseText);
                if (doc.RootElement.TryGetProperty("id", out var idProp)) entityId = idProp.ToString();
            }
            catch { }
        }
        var actor = ctx.Request.Headers["X-Acting-User"].ToString();
        var isLogin = ctx.Request.Path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase);
        var username = isLogin ? (loginUsername ?? "نامشخص") : (string.IsNullOrWhiteSpace(actor) ? "مستقیم/API" : actor);
        var success = ctx.Response.StatusCode is >= 200 and < 300;
        if (isLogin) action = success ? "ورود موفق به سیستم" : "تلاش ناموفق برای ورود";

        using var scope = app.Services.CreateScope();
        var auditDb = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var user = await auditDb.AppUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Username == username);
        auditDb.AuditLogs.Add(new AuditLog
        {
            Username = username, FullName = user?.FullName, Role = user?.Role.ToString(),
            Action = action, EntityType = entityType, EntityId = entityId,
            Description = $"{ctx.Request.Method} {safeAuditPath} -> {ctx.Response.StatusCode}",
            Success = success
        });
        await auditDb.SaveChangesAsync();

        // پخش زنده برای مانیتورینگ (SignalR) — بدون خطا دادن به عملیات اصلی
        try
        {
            var hub = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.SignalR.IHubContext<AutoWorkshop.Api.Hubs.WorkshopHub>>();
            await hub.Clients.All.SendAsync("WorkshopChanged", new
            {
                action, entityType, entityId,
                path = ctx.Request.Path.Value,
                at = DateTime.UtcNow
            });
        }
        catch { /* مانیتورینگ نباید عملیات اصلی را خراب کند */ }
    }
    catch (Exception ex) { Console.WriteLine("[Audit] failed: " + ex.Message); } // خطای ثبت رویداد نباید عملیات اصلی را خراب کند
});

// ساخت دیتابیس: توسعه محلی = EnsureCreated روی SQLite | تولید (SQL Server) = Migration رسمی در صورت فعال‌بودن Database:AutoMigrate
// اگر دیتابیس مشکل داشته باشد API نباید کرش کند: بالا می‌ماند تا Swagger و /api/health خطای واقعی را نشان دهند.
string? startupDbError = null;
var isSqlite = string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase);
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
    // Repair the DVI columns before Migrate/Seed so an older SQL Server database cannot
    // fail the Portal overview query during startup. The script is a no-op on a new database.
    if (!isSqlite)
        await DviEndpoints.EnsureSchemaAsync(db, false);
    if (isSqlite && app.Environment.IsDevelopment()) db.Database.EnsureCreated();
    if (isSqlite && app.Environment.IsDevelopment())
        await InventoryDefinitionSchema.EnsureSqliteAsync(db, builder.Configuration.GetValue("Inventory:EnableDocumentPosting", false)
            && builder.Configuration.GetValue("Inventory:CutoverCompleted", false));
    if (!isSqlite && builder.Configuration.GetValue("Database:AutoMigrate", false))
    {
        if (inventoryCutoverRequested)
        {
            var pendingBeforeCutover = (await db.Database.GetPendingMigrationsAsync()).ToList();
            if (InventoryCutoverGuard.ShouldBlockAutomaticMigration(inventoryCutoverRequested, pendingBeforeCutover.Count))
                throw new InvalidOperationException($"برای ایمنی cutover، اجرای خودکار {pendingBeforeCutover.Count} migration هنگام فعال بودن پرچم‌های انبار متوقف شد. ابتدا migration را جداگانه در پنجرهٔ نگهداشت و پس از backup اجرا کنید.");
        }
        await BaselineExistingDatabaseAsync(db); // ترمیم دیتابیس‌های قدیمی EnsureCreated قبل از Migration
        await db.Database.MigrateAsync();
    }
    if (isSqlite || builder.Configuration.GetValue("Database:AutoMigrate", false))
    {
        await EnsureEstimateSchemaAsync(db, isSqlite);
            await EnsureWorkshopJobSchemaAsync(db, isSqlite);
            await EnsureReceptionFollowUpSchemaAsync(db, isSqlite);
            await EnsureCustomerPortalSchemaAsync(db, isSqlite);
            await DviEndpoints.EnsureSchemaAsync(db, isSqlite);
            if (isSqlite)
        {
            await EnsureEstimateOtpColumnsAsync(db);
            await EnsureSmsSchemaAsync(db);
        }
    }
    if (!isSqlite) await EnsureWorkOrderChecklistSqlServerAsync(db);
    await EnsureShortageDeclineSchemaAsync(db, isSqlite);
    await EnsureProductCompatibilitySchemaAsync(db, isSqlite);
    // جای دکمهٔ دستی «همگام‌سازی با قطعات تعمیرگاه»: کالاهای ERP که هنوز در کاتالوگ قطعات
    // بازتاب ندارند یک‌بار در استارت‌آپ همگام می‌شوند. همگام‌سازی تک‌کالا هنگام ذخیره/ورود اکسل
    // از قبل انجام می‌شود؛ این فقط برای داده‌های قدیمی است و اگر چیزی نباشد هیچ کوئری سنگینی نمی‌زند.
    try
    {
        var startupSync = await ErpCatalogSync.SyncMissingAsync(db);
        if (startupSync is not null)
            Console.WriteLine($"[ErpCatalogSync] startup mirror: created={startupSync.Created} linked={startupSync.Linked} updated={startupSync.Updated} skipped={startupSync.Skipped}");
    }
    catch (Exception ex)
    {
        Console.WriteLine("[ErpCatalogSync] startup mirror skipped: " + ex.Message);
    }
    var postingEnabledAtStartup = builder.Configuration.GetValue("Inventory:EnableDocumentPosting", false);
    var cutoverCompletedAtStartup = builder.Configuration.GetValue("Inventory:CutoverCompleted", false);
    if (postingEnabledAtStartup != cutoverCompletedAtStartup)
        throw new InvalidOperationException("پرچم‌های Inventory:EnableDocumentPosting و Inventory:CutoverCompleted باید هم‌زمان خاموش یا روشن باشند.");
    if (inventoryCutoverRequested)
    {
        if (isSqlite && app.Environment.IsDevelopment())
        {
            // Test/demo-only: production SQL Server must pass the complete readiness guard below.
            inventoryPostingStartupValidated = true;
            Console.WriteLine("[Inventory cutover] SQLite development bypass enabled for tests/demo only.");
        }
        else
        {
            var cutoverBlockers = await InventoryCutoverGuard.GetBlockingReasonsAsync(db);
            if (cutoverBlockers.Count > 0)
                throw new InvalidOperationException("قطعی‌سازی انبار به‌دلیل عبور نکردن از پیش‌بررسی مسدود شد: " + string.Join(" | ", cutoverBlockers));
            inventoryPostingStartupValidated = true;
        }
    }
    await SeedAsync(db, seedDemoData: app.Environment.IsDevelopment(),
        initialAdminPassword: builder.Configuration["Auth:InitialAdminPassword"]);
    if (postingEnabledAtStartup && cutoverCompletedAtStartup)
    {
        var defaultWarehouseId = await db.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).FirstAsync();
        var missingStockPartIds = await db.Parts.Where(p => !db.InventoryStocks.Any(s => s.PartId == p.Id && s.WarehouseId == defaultWarehouseId))
            .Select(p => p.Id).ToListAsync();
        foreach (var partId in missingStockPartIds) await InventoryDocumentService.InitializeNewPartStockAsync(db, partId);
    }
}
catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 18456) // Login failed
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine();
    Console.WriteLine("SQL SERVER LOGIN FAILED: کاربر جاری اجازه ورود به SQL Server ندارد.");
    Console.WriteLine("این خطا ربطی به رمز کاربران برنامه ندارد؛ خود API نمی‌تواند به دیتابیس وصل شود.");
    Console.WriteLine("راه‌حل: اسکریپت docs/fix-sql-login.sql را در SSMS با حساب sysadmin اجرا کنید");
    Console.WriteLine("یا در appsettings.json یک کاربر SQL اختصاصی (User Id/Password) بگذارید.");
    Console.ResetColor();
    startupDbError = "SQL Server login failed (18456): " + ex.Message;
}
catch (Exception ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine();
    Console.WriteLine("DATABASE STARTUP FAILED: " + ex.Message);
    Console.WriteLine("API بالا می‌ماند تا خطا را از /api/health ببینید؛ بعد از رفع مشکل دیتابیس، API را ری‌استارت کنید.");
    Console.ResetColor();
    startupDbError = ex.Message;
}

app.MapHub<AutoWorkshop.Api.Hubs.WorkshopHub>("/hubs/workshop");

app.MapGet("/api/health", () => startupDbError is null
    ? Results.Ok(new { status = "ok", provider, database = "connected", time = DateTime.UtcNow })
    : Results.Json(new
    {
        status = "db-error", provider, database = "unavailable", error = startupDbError,
        hint = "مشکل اتصال/ورود SQL Server را رفع و API را ری‌استارت کنید. راهنما: docs/fix-sql-login.sql"
    }, statusCode: StatusCodes.Status503ServiceUnavailable));

// ---------------- جست‌وجوی خودرو با پلاک یا VIN ----------------
app.MapGet("/api/vehicles/search", async (string? q, WorkshopDbContext db) =>
{
    if (!string.IsNullOrWhiteSpace(q)) q = IranianPlate.NormalizeDigits(q); // جست‌وجو با ارقام فارسی هم کار کند
    var query = db.Vehicles.AsNoTracking().AsQueryable();
    if (!string.IsNullOrWhiteSpace(q))
        query = query.Where(v => v.PlateNumber.Contains(q) || (v.Vin != null && v.Vin.Contains(q))
                              || v.Brand.Contains(q) || v.Model.Contains(q));
    var vehicles = await query.OrderByDescending(v => v.Id).Take(50).ToListAsync();
    var result = new List<VehicleSummaryDto>();
    foreach (var v in vehicles) result.Add(await ToSummaryAsync(db, v));
    return Results.Ok(result);
});

// ---------------- پرونده خودرو: سوابق پذیرش + مالکین قبلی و جاری ----------------
app.MapGet("/api/vehicles/{id:int}", async (int id, WorkshopDbContext db) =>
{
    var v = await db.Vehicles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
    if (v is null) return Results.NotFound();
    var summary = await ToSummaryAsync(db, v);
    var detail = new VehicleDetailDto
    {
        Id = summary.Id, PlateNumber = summary.PlateNumber, Vin = summary.Vin, Brand = summary.Brand,
        Model = summary.Model, ProductionYear = summary.ProductionYear, Color = summary.Color,
        CurrentOwnerName = summary.CurrentOwnerName, CurrentOwnerMobile = summary.CurrentOwnerMobile,
        ReceptionCount = summary.ReceptionCount, LastEntryAt = summary.LastEntryAt,
        Owners = await db.VehicleOwnerships.AsNoTracking().Where(o => o.VehicleId == id)
            .OrderByDescending(o => o.FromDate)
            .Select(o => new OwnerDto
            {
                CustomerId = o.CustomerId, FullName = o.Customer!.FullName, Mobile = o.Customer.Mobile,
                FromDate = o.FromDate, ToDate = o.ToDate, IsCurrent = o.ToDate == null, TransferNote = o.TransferNote
            }).ToListAsync(),
        Receptions = await db.Receptions.AsNoTracking().Include(r => r.Vehicle).Include(r => r.ReceivedByCustomer)
            .Where(r => r.VehicleId == id).OrderByDescending(r => r.EntryAt)
            .Select(r => new ReceptionSummaryDto
            {
                Id = r.Id, ReceptionNumber = r.ReceptionNumber, VehicleId = r.VehicleId,
                PlateNumber = r.Vehicle!.PlateNumber, VehicleTitle = r.Vehicle.Brand + " " + r.Vehicle.Model,
                OwnerName = r.ReceivedByCustomer!.FullName, EntryAt = r.EntryAt, Status = r.Status,
                MileageKm = r.MileageKm, MarkerCount = r.DamageMarkers.Count,
                Type = r.Type, RelatedReceptionId = r.RelatedReceptionId,
                RelatedReceptionNumber = r.RelatedReception != null ? r.RelatedReception.ReceptionNumber : null,
                ComebackReason = r.ComebackReason, ComebackDescription = r.ComebackDescription
            }).ToListAsync(),
        Shortages = await db.PartShortages.AsNoTracking().Include(c => c.Part).Include(c => c.Reception)
            .Where(c => c.Reception!.VehicleId == id).OrderByDescending(c => c.CreatedAt)
            .Select(c => new VehicleShortageSummary
            {
                Id = c.Id, PartName = c.Part!.Name, MissingQuantity = c.MissingQuantity,
                Decision = c.Decision, Status = c.Status, CreatedAt = c.CreatedAt,
                ReceptionNumber = c.Reception!.ReceptionNumber
            }).ToListAsync()
    };
    return Results.Ok(detail);
});

// ---------------- انتقال مالکیت ----------------
app.MapPost("/api/vehicles/{id:int}/transfer-ownership", async (int id, TransferOwnershipRequest req, WorkshopDbContext db) =>
{
    var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == id);
    if (vehicle is null) return Results.NotFound();
    var customer = await db.Customers.FirstOrDefaultAsync(c => c.Mobile == req.NewOwnerMobile)
        ?? new Customer { FullName = req.NewOwnerFullName, Mobile = req.NewOwnerMobile };
    if (customer.Id == 0) db.Customers.Add(customer);
    var now = DateTime.UtcNow;
    var current = await db.VehicleOwnerships.FirstOrDefaultAsync(o => o.VehicleId == id && o.ToDate == null);
    if (current is not null) current.ToDate = now; // بستن مالکیت قبلی
    db.VehicleOwnerships.Add(new VehicleOwnership
    { VehicleId = id, Customer = customer, FromDate = now, TransferNote = req.Note });
    await db.SaveChangesAsync();
    return Results.Ok(new { message = "مالکیت منتقل شد", newOwner = req.NewOwnerFullName });
});

// ---------------- پذیرش‌ها ----------------
app.MapGet("/api/receptions", async (string? q, ReceptionStatus? status, WorkshopDbContext db) =>
{
    if (!string.IsNullOrWhiteSpace(q)) q = IranianPlate.NormalizeDigits(q);
    var query = db.Receptions.AsNoTracking().Include(r => r.Vehicle).Include(r => r.ReceivedByCustomer)
        .Include(r => r.DamageMarkers).Include(r => r.RelatedReception).AsQueryable();
    if (status is not null) query = query.Where(r => r.Status == status);
    if (!string.IsNullOrWhiteSpace(q))
        query = query.Where(r => r.Vehicle!.PlateNumber.Contains(q) || (r.Vehicle.Vin != null && r.Vehicle.Vin.Contains(q))
                              || r.ReceptionNumber.Contains(q));
    var list = await query.OrderByDescending(r => r.EntryAt).Take(100).ToListAsync();
    return Results.Ok(list.Select(ToSummary).ToList());
});

app.MapGet("/api/receptions/{id:int}", async (int id, WorkshopDbContext db) =>
{
    var r = await db.Receptions.AsNoTracking().Include(x => x.Vehicle).Include(x => x.ReceivedByCustomer)
        .Include(x => x.RelatedReception).Include(x => x.DamageMarkers).ThenInclude(m => m.Photos).Include(x => x.Issues)
        .FirstOrDefaultAsync(x => x.Id == id);
    if (r is null) return Results.NotFound();
    var s = ToSummary(r);
    return Results.Ok(new ReceptionDetailDto
    {
        Id = s.Id, ReceptionNumber = s.ReceptionNumber, VehicleId = s.VehicleId, PlateNumber = s.PlateNumber,
        VehicleTitle = s.VehicleTitle, OwnerName = s.OwnerName, EntryAt = s.EntryAt, ExitAt = r.ExitAt, Status = s.Status,
        MileageKm = s.MileageKm, MarkerCount = s.MarkerCount, Type = s.Type,
        RelatedReceptionId = s.RelatedReceptionId, RelatedReceptionNumber = r.RelatedReception?.ReceptionNumber,
        ComebackReason = s.ComebackReason, ComebackDescription = s.ComebackDescription,
        Vin = r.Vehicle?.Vin, Color = r.Vehicle?.Color, OwnerMobile = r.ReceivedByCustomer?.Mobile ?? "",
        FuelLevelPercent = r.FuelLevelPercent, CustomerDescription = r.CustomerDescription,
        AccompanyingItems = string.IsNullOrWhiteSpace(r.AccompanyingItems)
            ? new() : JsonSerializer.Deserialize<List<string>>(r.AccompanyingItems) ?? new(),
        DamageMarkers = r.DamageMarkers.OrderBy(m => m.CreatedAt).Select(m => new MarkerDto
        {
            Id = m.Id, X = m.X, Y = m.Y, Z = m.Z, NormalX = m.NormalX, NormalY = m.NormalY, NormalZ = m.NormalZ,
            BodyPart = m.BodyPart, ViewName = m.ViewName, DamageType = m.DamageType, Severity = m.Severity,
            Description = m.Description, CreatedAt = m.CreatedAt,
            Photos = m.Photos.Select(ph => new DamagePhotoInput { Url = ph.Url, OriginalFileName = ph.OriginalFileName }).ToList(),
            PhotoDetails = m.Photos.OrderBy(ph => ph.CreatedAt).Select(ph => new DamagePhotoDto
            { Id = ph.Id, Url = ph.Url, OriginalFileName = ph.OriginalFileName, CreatedAt = ph.CreatedAt }).ToList()
        }).ToList(),
        Issues = r.Issues.OrderBy(i => i.CreatedAt).Select(i => new IssueDto
        {
            Id = i.Id, Source = i.Source, Title = i.Title, Description = i.Description, Status = i.Status
        }).ToList()
    });
});

// ثبت پذیرش کامل: خودرو+مالک+پذیرش+مارکرهای سه‌بعدی+ایرادها در یک تراکنش
app.MapPost("/api/receptions", async (CreateReceptionRequest req, WorkshopDbContext db, ISmsSender sms) =>
{
    if (string.IsNullOrWhiteSpace(req.PlateNumber) || string.IsNullOrWhiteSpace(req.OwnerFullName))
        return Results.BadRequest(new { message = "پلاک و نام مالک الزامی است." });
    var canonicalPlate = IranianPlate.TryCanonicalize(req.PlateNumber);
    if (canonicalPlate is null)
        return Results.BadRequest(new { message = "قالب پلاک معتبر نیست. قالب درست: ۱۲ ب ۳۴۵ - ۶۷ (دو رقم، حرف، سه رقم، خط تیره، دو رقم)." });
    req.PlateNumber = canonicalPlate;
    if (!Enum.IsDefined(req.Type))
        return Results.BadRequest(new { message = "نوع پذیرش معتبر نیست." });
    if (req.Type == ReceptionType.Comeback &&
        (req.RelatedReceptionId is null || req.ComebackReason is null || !Enum.IsDefined(req.ComebackReason.Value)
         || string.IsNullOrWhiteSpace(req.ComebackDescription)))
        return Results.BadRequest(new { message = "برای مراجعهٔ مجدد، پذیرش قبلی، دلیل بازگشت و توضیح آن را مشخص کنید." });
    if (!string.IsNullOrWhiteSpace(req.Vin)) req.Vin = req.Vin.Trim().ToUpperInvariant();
    if (req.FuelLevelPercent is < 0 or > 100)
        return Results.BadRequest(new { message = "میزان سوخت باید بین ۰ تا ۱۰۰ باشد." });

    var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.PlateNumber == req.PlateNumber);
    if (vehicle is null)
    {
        vehicle = new Vehicle
        {
            PlateNumber = req.PlateNumber.Trim(), Vin = req.Vin, Brand = req.Brand, Model = req.Model,
            ProductionYear = req.ProductionYear, Color = req.Color
        };
        db.Vehicles.Add(vehicle);
    }
    else
    {   // به‌روزرسانی مشخصات پایه در صورت تغییر
        vehicle.Vin = req.Vin ?? vehicle.Vin; vehicle.Brand = req.Brand; vehicle.Model = req.Model;
        vehicle.ProductionYear = req.ProductionYear ?? vehicle.ProductionYear; vehicle.Color = req.Color ?? vehicle.Color;
    }

    if (req.Type == ReceptionType.Comeback)
    {
        var related = await db.Receptions.AsNoTracking().FirstOrDefaultAsync(r => r.Id == req.RelatedReceptionId);
        if (related is null)
            return Results.BadRequest(new { message = "پذیرش قبلی انتخاب‌شده پیدا نشد." });
        if (related.VehicleId != vehicle.Id)
            return Results.BadRequest(new { message = "پذیرش قبلی باید متعلق به همین خودرو باشد." });
    }

    var customer = await db.Customers.FirstOrDefaultAsync(c => c.Mobile == req.OwnerMobile);
    if (customer is null)
    {
        customer = new Customer { FullName = req.OwnerFullName, Mobile = req.OwnerMobile, NationalCode = req.OwnerNationalCode };
        db.Customers.Add(customer);
    }
    else customer.FullName = req.OwnerFullName;

    await db.SaveChangesAsync();

    // اگر مراجعه‌کننده مالک جاری نیست، یعنی انتقال مالکیت رخ داده است
    var current = await db.VehicleOwnerships.FirstOrDefaultAsync(o => o.VehicleId == vehicle.Id && o.ToDate == null);
    if (current is null || current.CustomerId != customer.Id)
    {
        if (current is not null) current.ToDate = DateTime.UtcNow;
        db.VehicleOwnerships.Add(new VehicleOwnership { VehicleId = vehicle.Id, CustomerId = customer.Id });
    }

    var yearPrefix = $"R-{DateTime.UtcNow:yyyy}-";
    var lastNumber = await db.Receptions.Where(r => r.ReceptionNumber.StartsWith(yearPrefix))
        .Select(r => r.ReceptionNumber).ToListAsync();
    var nextSeq = lastNumber
        .Select(n => int.TryParse(n[yearPrefix.Length..], out var v) ? v : 0)
        .DefaultIfEmpty(0).Max() + 1;
    var reception = new Reception
    {
        ReceptionNumber = $"{yearPrefix}{nextSeq:D4}",
        VehicleId = vehicle.Id, ReceivedByCustomerId = customer.Id,
        MileageKm = req.MileageKm, FuelLevelPercent = req.FuelLevelPercent,
        Type = req.Type,
        RelatedReceptionId = req.Type == ReceptionType.Comeback ? req.RelatedReceptionId : null,
        ComebackReason = req.Type == ReceptionType.Comeback ? req.ComebackReason : null,
        ComebackDescription = req.Type == ReceptionType.Comeback ? req.ComebackDescription?.Trim() : null,
        CustomerDescription = req.CustomerDescription,
        AccompanyingItems = JsonSerializer.Serialize(req.AccompanyingItems),
        Status = ReceptionStatus.Received,
        DamageMarkers = req.DamageMarkers.Select(m => new DamageMarker
        {
            X = m.X, Y = m.Y, Z = m.Z, NormalX = m.NormalX, NormalY = m.NormalY, NormalZ = m.NormalZ,
            BodyPart = m.BodyPart, ViewName = m.ViewName, DamageType = m.DamageType,
            Severity = m.Severity, Description = m.Description,
            Photos = m.Photos
                .Where(ph => ph.Url.StartsWith("/uploads/damages/", StringComparison.OrdinalIgnoreCase))
                .Select(ph => new DamagePhoto { StoredFileName = Path.GetFileName(ph.Url), OriginalFileName = ph.OriginalFileName })
                .ToList()
        }).ToList(),
        Issues = req.Issues.Where(i => !string.IsNullOrWhiteSpace(i.Title)).Select(i => new VehicleIssue
        { Source = i.Source, Title = i.Title, Description = i.Description }).ToList()
    };
    foreach (var marker in reception.DamageMarkers)
        foreach (var photo in marker.Photos) photo.Reception = reception; // اتصال درست کلید خارجی قبل از ذخیره
    db.Receptions.Add(reception);
    await db.SaveChangesAsync();
    try
    {
        var phone = KavenegarSmsSender.NormalizeIranianMobile(customer.Mobile);
        var text = $"اتوپرو: خودروی شما پذیرش شد. شماره پذیرش {reception.ReceptionNumber}. وضعیت را از طریق تعمیرگاه پیگیری کنید.";
        await SendSmsTextAndLogAsync(db, sms, phone, text, "ثبت پذیرش", reception.Id, null);
    }
    catch (InvalidOperationException) { /* شماره نامعتبر؛ پذیرش اصلی نباید به‌خاطر پیامک شکست بخورد */ }
    return Results.Created($"/api/receptions/{reception.Id}", new { reception.Id, reception.ReceptionNumber });
});


// آپلود یک عکس آسیب (از دوربین گوشی یا گالری) — فایل روی سرور ذخیره و نشانی آن برمی‌گردد
app.MapPost("/api/uploads/damage-photo", async (HttpRequest request) =>
{
    if (!request.HasFormContentType) return Results.BadRequest(new { message = "فایل ارسال نشده است." });
    var form = await request.ReadFormAsync();
    var file = form.Files.FirstOrDefault();
    if (file is null || file.Length == 0) return Results.BadRequest(new { message = "فایل خالی است." });
    if (file.Length > 10 * 1024 * 1024) return Results.BadRequest(new { message = "حجم عکس باید کمتر از ۱۰ مگابایت باشد." });
    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp") || !file.ContentType.StartsWith("image/"))
        return Results.BadRequest(new { message = "فقط فایل تصویری (jpg/png/webp) مجاز است." });
    var stored = $"{Guid.NewGuid():N}{ext}";
    var path = Path.Combine(uploadsRoot, stored);
    await using (var stream = System.IO.File.Create(path)) await file.CopyToAsync(stream);
    return Results.Ok(new { url = $"/uploads/damages/{stored}", originalFileName = file.FileName });
});

// پیوست عکس به یک مارکر موجود در پرونده ثبت‌شده
app.MapPost("/api/receptions/{id:int}/markers/{markerId:int}/photos", async (int id, int markerId, HttpRequest request, WorkshopDbContext db) =>
{
    var marker = await db.DamageMarkers.FirstOrDefaultAsync(m => m.Id == markerId && m.ReceptionId == id);
    if (marker is null) return Results.NotFound();
    if (!request.HasFormContentType) return Results.BadRequest(new { message = "فایل ارسال نشده است." });
    var form = await request.ReadFormAsync();
    var file = form.Files.FirstOrDefault();
    if (file is null || file.Length == 0) return Results.BadRequest(new { message = "فایل خالی است." });
    if (file.Length > 10 * 1024 * 1024) return Results.BadRequest(new { message = "حجم عکس باید کمتر از ۱۰ مگابایت باشد." });
    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp") || !file.ContentType.StartsWith("image/"))
        return Results.BadRequest(new { message = "فقط فایل تصویری مجاز است." });
    var stored = $"{Guid.NewGuid():N}{ext}";
    var path = Path.Combine(uploadsRoot, stored);
    await using (var stream = System.IO.File.Create(path)) await file.CopyToAsync(stream);
    var photo = new DamagePhoto { ReceptionId = id, DamageMarkerId = markerId, StoredFileName = stored, OriginalFileName = file.FileName };
    db.DamagePhotos.Add(photo);
    await db.SaveChangesAsync();
    return Results.Created(photo.Url, new DamagePhotoDto { Id = photo.Id, Url = photo.Url, OriginalFileName = photo.OriginalFileName, CreatedAt = photo.CreatedAt });
});

app.MapPost("/api/receptions/{id:int}/markers", async (int id, DamageMarkerInput input, WorkshopDbContext db) =>
{
    if (!await db.Receptions.AnyAsync(r => r.Id == id)) return Results.NotFound();
    var m = new DamageMarker
    {
        ReceptionId = id, X = input.X, Y = input.Y, Z = input.Z, NormalX = input.NormalX, NormalY = input.NormalY,
        NormalZ = input.NormalZ, BodyPart = input.BodyPart, ViewName = input.ViewName,
        DamageType = input.DamageType, Severity = input.Severity, Description = input.Description
    };
    db.DamageMarkers.Add(m); await db.SaveChangesAsync();
    return Results.Created($"/api/receptions/{id}/markers/{m.Id}", new { m.Id });
});

app.MapDelete("/api/receptions/{id:int}/markers/{markerId:int}", async (int id, int markerId, WorkshopDbContext db) =>
{
    var m = await db.DamageMarkers.FirstOrDefaultAsync(x => x.Id == markerId && x.ReceptionId == id);
    if (m is null) return Results.NotFound();
    db.DamageMarkers.Remove(m); await db.SaveChangesAsync();
    return Results.NoContent();
});

// تغییر وضعیت با دروازه QC: «آماده تحویل» فقط با آخرین QC تأییدشده
app.MapPut("/api/receptions/{id:int}/status", async (int id, StatusChangeRequest req, WorkshopDbContext db) =>
{
    var r = await db.Receptions.FirstOrDefaultAsync(x => x.Id == id);
    if (r is null) return Results.NotFound();
    if (req.Status == ReceptionStatus.ReadyForDelivery)
    {
        if (await HasPendingStationChecklistQcAsync(db, id))
            return Results.BadRequest(new { message = "تا تأیید QC چک‌لیست همهٔ ایستگاه‌ها، خودرو آمادهٔ تحویل نمی‌شود." });
        var lastQc = await db.QualityControls.Where(q => q.ReceptionId == id)
            .OrderByDescending(q => q.InspectedAt).FirstOrDefaultAsync();
        if (lastQc?.Result != QcResult.Approved)
            return Results.BadRequest(new { message = "بدون تأیید کنترل کیفیت، وضعیت «آماده تحویل» ممکن نیست." });
        var latestStationChecklistReview = await db.WorkOrders.Where(x => x.ReceptionId == id && x.StationChecklistJson != "[]")
            .MaxAsync(x => (DateTime?)x.ChecklistQcReviewedAt);
        if (latestStationChecklistReview is not null && lastQc!.InspectedAt < latestStationChecklistReview)
            return Results.BadRequest(new { message = "پس از آخرین تأیید چک‌لیست ایستگاه‌ها، بازرسی نهایی QC باید دوباره انجام شود." });
    }
    r.Status = req.Status;
    if (req.Status == ReceptionStatus.Delivered) r.ExitAt = DateTime.UtcNow;
    await db.SaveChangesAsync();
    return Results.Ok(new { r.Id, r.Status });
});

// ---------------- ایستگاه‌های کاری (گام ۲) ----------------
app.MapGet("/api/workstations", async (WorkshopDbContext db) =>
{
    var stations = await db.WorkStations.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
    var orders = await db.WorkOrders.AsNoTracking().ToListAsync();
    return Results.Ok(stations.Select(s => new WorkStationDto
    {
        Id = s.Id, Name = s.Name, Description = s.Description, IsActive = s.IsActive,
        WaitingCount = orders.Count(o => o.WorkStationId == s.Id && o.Status is WorkOrderStatus.Waiting or WorkOrderStatus.Received or WorkOrderStatus.Returned),
        InProgressCount = orders.Count(o => o.WorkStationId == s.Id && o.Status == WorkOrderStatus.InProgress),
        DoneCount = orders.Count(o => o.WorkStationId == s.Id && o.Status == WorkOrderStatus.Done)
    }).ToList());
});

app.MapGet("/api/workorders", async (int? stationId, int? receptionId, HttpContext ctx, WorkshopDbContext db) =>
{
    // تکنسین واردشده فقط سفارش‌های ایستگاه خودش را می‌گیرد (محدودیت سمت سرور، نه فقط رابط)
    var actorName = ctx.Request.Headers["X-Acting-User"].ToString();
    if (!string.IsNullOrWhiteSpace(actorName))
    {
        var myTech = await db.Technicians.AsNoTracking().FirstOrDefaultAsync(x => x.Username == actorName && x.IsActive);
        if (myTech is not null) stationId = myTech.WorkStationId;
    }
    var q = db.WorkOrders
        .Include(o => o.WorkStation).Include(o => o.Services).Include(o => o.PartRequests).ThenInclude(pr => pr.Part!)
        .Include(o => o.Reception!).ThenInclude(r => r.Vehicle)
        .Include(o => o.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .AsQueryable();
    if (stationId is not null) q = q.Where(o => o.WorkStationId == stationId);
    if (receptionId is not null) q = q.Where(o => o.ReceptionId == receptionId);
    var list = await q.OrderByDescending(o => o.Id).Take(200).ToListAsync();
    var initializedAny = false;
    foreach (var order in list.Where(o => !o.StationChecklistInitialized))
        initializedAny |= InitializeStationChecklistSnapshot(order, order.WorkStation?.WorkChecklistTemplateJson);
    if (initializedAny) await db.SaveChangesAsync();
    return Results.Ok(list.Select(ToWorkOrder).ToList());
});

app.MapGet("/api/my-station", async (HttpContext ctx, WorkshopDbContext db) =>
{
    var actor = ctx.Request.Headers["X-Acting-User"].ToString();
    if (string.IsNullOrWhiteSpace(actor)) return Results.Ok(new { isTechnician = false });
    var tech = await db.Technicians.AsNoTracking().Include(x => x.WorkStation)
        .FirstOrDefaultAsync(x => x.Username == actor && x.IsActive);
    if (tech is null) return Results.Ok(new { isTechnician = false });
    return Results.Ok(new { isTechnician = true, technicianId = tech.Id, fullName = tech.FullName, stationId = tech.WorkStationId, stationName = tech.WorkStation?.Name });
});

app.MapGet("/api/workorders/{id:int}", async (int id, WorkshopDbContext db) =>
{
    var o = await db.WorkOrders
        .Include(x => x.WorkStation).Include(x => x.Services).Include(x => x.PartRequests).ThenInclude(pr => pr.Part!)
        .Include(x => x.Reception!).ThenInclude(r => r.Vehicle)
        .Include(x => x.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .FirstOrDefaultAsync(x => x.Id == id);
    if (o is null) return Results.NotFound();
    if (InitializeStationChecklistSnapshot(o, o.WorkStation?.WorkChecklistTemplateJson)) await db.SaveChangesAsync();
    return Results.Ok(ToWorkOrder(o));
});

// ارجاع یک پذیرش به یک ایستگاه کاری
app.MapPost("/api/receptions/{id:int}/workorders", async (int id, AssignWorkOrderRequest req, WorkshopDbContext db) =>
{
    var reception = await db.Receptions.FirstOrDefaultAsync(r => r.Id == id);
    if (reception is null) return Results.NotFound();
    if (reception.Status is ReceptionStatus.Delivered or ReceptionStatus.Cancelled)
        return Results.BadRequest(new { message = "پذیرش بسته‌شده قابل ارجاع نیست." });
    var estimate = await db.RepairEstimates.AsNoTracking().FirstOrDefaultAsync(e => e.ReceptionId == id && e.IsCurrent);
    if (estimate is not null && estimate.Status != EstimateStatus.Approved)
        return Results.BadRequest(new { message = "برای این پذیرش برآوردی ثبت شده؛ شروع تعمیر تا تأیید برآورد توسط مشتری و امضای او متوقف است." });
    var station = await db.WorkStations.FirstOrDefaultAsync(s => s.Id == req.WorkStationId && s.IsActive);
    if (station is null)
        return Results.BadRequest(new { message = "ایستگاه کاری یافت نشد." });
    var duplicate = await db.WorkOrders.AnyAsync(o => o.ReceptionId == id && o.WorkStationId == req.WorkStationId
        && o.Status != WorkOrderStatus.Done && o.Status != WorkOrderStatus.Returned);
    if (duplicate) return Results.BadRequest(new { message = "این خودرو هم‌اکنون در این ایستگاه کار فعال دارد." });

    string? techName = req.TechnicianName;
    if (req.TechnicianId is not null)
    {
        var tech = await db.Technicians.FirstOrDefaultAsync(x => x.Id == req.TechnicianId && x.WorkStationId == req.WorkStationId && x.IsActive);
        if (tech is null) return Results.BadRequest(new { message = "تکنسین انتخاب‌شده متعلق به این ایستگاه نیست." });
        techName = tech.FullName;
    }
    var wo = new WorkOrder
    {
        ReceptionId = id, WorkStationId = req.WorkStationId, TechnicianId = req.TechnicianId,
        TechnicianName = techName, Status = WorkOrderStatus.Waiting,
        StationChecklistJson = JsonSerializer.Serialize(BuildStationChecklistSnapshot(station.WorkChecklistTemplateJson)),
        StationChecklistInitialized = true
    };
    db.WorkOrders.Add(wo);
    await db.SaveChangesAsync();
    return Results.Created($"/api/workorders/{wo.Id}", new { wo.Id });
});

// چرخه کار ایستگاه: Waiting -> Received -> InProgress -> Done  (Done همه = رفتن پذیرش به QC)
app.MapPut("/api/workorders/{id:int}/status", async (int id, ChangeWorkOrderStatusRequest req, WorkshopDbContext db, ISmsSender sms, HttpContext ctx) =>
{
    var wo = await db.WorkOrders.Include(o => o.Reception).Include(o => o.WorkStation).FirstOrDefaultAsync(o => o.Id == id);
    if (wo is null) return Results.NotFound();
    var allowed = new Dictionary<WorkOrderStatus, WorkOrderStatus[]>
    {
        [WorkOrderStatus.Waiting] = new[] { WorkOrderStatus.Received },
        [WorkOrderStatus.Received] = new[] { WorkOrderStatus.InProgress, WorkOrderStatus.Returned },
        [WorkOrderStatus.InProgress] = new[] { WorkOrderStatus.Done, WorkOrderStatus.Returned },
        [WorkOrderStatus.Returned] = new[] { WorkOrderStatus.Received },
        [WorkOrderStatus.Done] = Array.Empty<WorkOrderStatus>()
    };
    if (!allowed[wo.Status].Contains(req.Status))
        return Results.BadRequest(new { message = $"انتقال وضعیت از {wo.Status} به {req.Status} مجاز نیست." });

    if (req.Status == WorkOrderStatus.Done)
    {
        if (InitializeStationChecklistSnapshot(wo, wo.WorkStation?.WorkChecklistTemplateJson))
            await db.SaveChangesAsync();
        var checklist = ReadStationChecklist(wo.StationChecklistJson);
        if (checklist.Any(x => x.IsRequired && x.Result == WorkChecklistResult.NotChecked))
            return Results.BadRequest(new { message = "برای اتمام این ایستگاه، همهٔ موارد اجباری چک‌لیست پایان کار را بررسی و ذخیره کنید." });
        if (checklist.Any(x => x.Result == WorkChecklistResult.Fail && string.IsNullOrWhiteSpace(x.Notes)))
            return Results.BadRequest(new { message = "برای هر مورد مردود، شرح نتیجه الزامی است." });
        var signer = await ResolveChecklistAuditActorAsync(db, ctx, wo.TechnicianName);
        var signaturePayload = $"workorder:{wo.Id};station:{wo.WorkStationId};technician:{wo.TechnicianName ?? ""};checklist:{wo.StationChecklistJson ?? "[]"}";
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(signaturePayload))).ToLowerInvariant();
        AddChecklistAuditEntry(db, wo.Id, signer, "امضای الکترونیکی چک‌لیست پایان کار",
            $"کار #{wo.Id} در ایستگاه «{wo.WorkStation?.Name ?? "—"}» توسط حساب {signer.Username} تأیید و امضا شد؛ تکنسین مسئول: {wo.TechnicianName ?? "—"}؛ اثرانگشت SHA-256 چک‌لیست: {fingerprint}.", DateTime.UtcNow);
    }

    var now = DateTime.UtcNow;
    wo.Status = req.Status;
    if (!string.IsNullOrWhiteSpace(req.TechnicianName)) wo.TechnicianName = req.TechnicianName;
    if (req.TechnicianId is not null)
    {
        var tech = await db.Technicians.FirstOrDefaultAsync(x => x.Id == req.TechnicianId && x.WorkStationId == wo.WorkStationId && x.IsActive);
        if (tech is not null) { wo.TechnicianId = tech.Id; wo.TechnicianName = tech.FullName; }
    }
    if (req.Status == WorkOrderStatus.Received)
    {
        wo.ReceivedAt ??= now;
        if (wo.Reception is not null && wo.Reception.Status == ReceptionStatus.Received)
            wo.Reception.Status = ReceptionStatus.InProgress;
    }
    if (req.Status == WorkOrderStatus.InProgress) wo.StartedAt ??= now;
    if (req.Status == WorkOrderStatus.Done)
    {
        // Every rework completion must return to QC as pending, even if this work order
        // had a previous reviewer decision; its prior decisions remain in AuditLogs.
        wo.ChecklistQcStatus = WorkOrderChecklistQcStatus.Pending;
        wo.ChecklistQcReviewedBy = null;
        wo.ChecklistQcReviewedAt = null;
        wo.ChecklistQcReviewNote = null;
        wo.CompletedAt = now;
        await db.SaveChangesAsync();
        var siblings = await db.WorkOrders.Where(o => o.ReceptionId == wo.ReceptionId).ToListAsync();
        if (siblings.Count > 0 && siblings.All(o => o.Status == WorkOrderStatus.Done)
            && wo.Reception is not null && wo.Reception.Status is ReceptionStatus.Received or ReceptionStatus.InProgress)
            wo.Reception.Status = ReceptionStatus.QualityControl;
    }
    await db.SaveChangesAsync();

    var full = await db.WorkOrders.AsNoTracking()
        .Include(x => x.WorkStation).Include(x => x.Services).Include(x => x.PartRequests).ThenInclude(pr => pr.Part!)
        .Include(x => x.Reception!).ThenInclude(r => r.Vehicle)
        .Include(x => x.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .FirstAsync(x => x.Id == id);
    if (full.Reception?.ReceivedByCustomer is { } customer &&
        (req.Status == WorkOrderStatus.InProgress || (req.Status == WorkOrderStatus.Done && full.Reception.Status == ReceptionStatus.QualityControl)))
    {
        try
        {
            var phone = KavenegarSmsSender.NormalizeIranianMobile(customer.Mobile);
            var plate = full.Reception?.Vehicle?.PlateNumber ?? "خودرو";
            var station = full.WorkStation?.Name ?? "ایستگاه تعمیر";
            var message = req.Status == WorkOrderStatus.InProgress
                ? $"اتوپرو: تعمیر خودروی {plate} در ایستگاه {station} آغاز شد."
                : $"اتوپرو: عملیات تعمیر خودروی {plate} تکمیل و خودرو برای کنترل کیفیت ارسال شد.";
            await SendSmsTextAndLogAsync(db, sms, phone, message, "به‌روزرسانی وضعیت تعمیر", full.ReceptionId, null);
        }
        catch (InvalidOperationException) { }
    }
    return Results.Ok(ToWorkOrder(full));
});

// ثبت نتیجهٔ چک‌لیست پایان کار، فقط برای کارِ در حال انجام همان ایستگاه
app.MapPut("/api/workorders/{id:int}/checklist", async (int id, UpdateWorkOrderChecklistRequest req, WorkshopDbContext db, HttpContext ctx) =>
{
    var wo = await db.WorkOrders.Include(o => o.WorkStation).Include(o => o.Services)
        .Include(o => o.PartRequests).ThenInclude(pr => pr.Part!)
        .Include(o => o.Reception!).ThenInclude(r => r.Vehicle)
        .Include(o => o.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .FirstOrDefaultAsync(o => o.Id == id);
    if (wo is null) return Results.NotFound();
    if (wo.Status != WorkOrderStatus.InProgress)
        return Results.BadRequest(new { message = "چک‌لیست پایان کار فقط پس از شروع کار ایستگاه قابل ثبت است." });
    if (InitializeStationChecklistSnapshot(wo, wo.WorkStation?.WorkChecklistTemplateJson))
        await db.SaveChangesAsync();

    var items = ReadStationChecklist(wo.StationChecklistJson);
    if (items.Count == 0) return Results.BadRequest(new { message = "برای این ایستگاه چک‌لیستی تعریف نشده است." });
    if (req.Items is null || req.Items.Count != items.Count || req.Items.Select(x => x.Id).Distinct().Count() != items.Count)
        return Results.BadRequest(new { message = "همهٔ موارد چک‌لیست باید یک‌بار ارسال شوند." });
    if (req.TechnicianId is int techId)
    {
        var tech = await db.Technicians.FirstOrDefaultAsync(t => t.Id == techId && t.WorkStationId == wo.WorkStationId && t.IsActive);
        if (tech is null) return Results.BadRequest(new { message = "تکنسین انتخاب‌شده متعلق به این ایستگاه نیست." });
        wo.TechnicianId = tech.Id;
        wo.TechnicianName = tech.FullName;
    }
    else if (!string.IsNullOrWhiteSpace(req.TechnicianName))
    {
        wo.TechnicianName = req.TechnicianName.Trim()[..Math.Min(120, req.TechnicianName.Trim().Length)];
    }
    if (string.IsNullOrWhiteSpace(wo.TechnicianName))
        return Results.BadRequest(new { message = "پیش از تکمیل چک‌لیست، تکنسین این کار را انتخاب کنید." });

    var byId = items.ToDictionary(x => x.Id);
    var now = DateTime.UtcNow;
    var auditActor = await ResolveChecklistAuditActorAsync(db, ctx, wo.TechnicianName);
    foreach (var input in req.Items)
    {
        if (!byId.TryGetValue(input.Id, out var item))
            return Results.BadRequest(new { message = "چک‌لیست این کار تغییر کرده است؛ صفحه را تازه‌سازی کنید." });
        if (!Enum.IsDefined(input.Result))
            return Results.BadRequest(new { message = "نتیجهٔ یکی از موارد چک‌لیست معتبر نیست." });
        var note = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();
        if (note?.Length > 2000) return Results.BadRequest(new { message = "یادداشت هر مورد حداکثر ۲۰۰۰ نویسه است." });
        if (input.Result == WorkChecklistResult.Fail && string.IsNullOrWhiteSpace(note))
            return Results.BadRequest(new { message = $"برای مورد «{item.Title}» که مردود است، شرح نتیجه را وارد کنید." });
        var previousResult = item.Result;
        var previousNotes = item.Notes;
        var previousTechnician = item.CheckedBy;
        var nextTechnician = input.Result == WorkChecklistResult.NotChecked ? null : wo.TechnicianName;
        var itemChanged = previousResult != input.Result || !string.Equals(previousNotes, note, StringComparison.Ordinal) ||
            !string.Equals(previousTechnician, nextTechnician, StringComparison.Ordinal);
        if (itemChanged)
        {
            var action = previousResult == WorkChecklistResult.NotChecked && input.Result != WorkChecklistResult.NotChecked
                ? "ثبت نتیجهٔ چک‌لیست ایستگاه" : "اصلاح نتیجهٔ چک‌لیست ایستگاه";
            var description = $"کار #{wo.Id}، بند #{item.Id} «{item.Title}»: {ChecklistResultLabel(previousResult)} به {ChecklistResultLabel(input.Result)}؛ " +
                $"توضیح قبلی: {previousNotes ?? "—"}؛ توضیح جدید: {note ?? "—"}؛ تکنسین: {previousTechnician ?? "—"} به {nextTechnician ?? "—"}";
            AddChecklistAuditEntry(db, wo.Id, auditActor, action, description, now);
        }
        item.Result = input.Result;
        item.Notes = note;
        item.CheckedBy = nextTechnician;
        item.CheckedAt = input.Result == WorkChecklistResult.NotChecked ? null : itemChanged ? now : item.CheckedAt;
    }
    wo.StationChecklistJson = JsonSerializer.Serialize(items);
    await db.SaveChangesAsync();
    return Results.Ok(ToWorkOrder(wo));
});

// بازبینی چک‌لیست پایان کار توسط QC؛ رد هر کار به همان ایستگاه برای اصلاح برمی‌گردد
app.MapPost("/api/workorders/{id:int}/checklist/qc-review", async (int id, ReviewWorkOrderChecklistRequest req, WorkshopDbContext db, HttpContext ctx) =>
{
    var wo = await db.WorkOrders.Include(o => o.WorkStation).Include(o => o.Reception)
        .FirstOrDefaultAsync(o => o.Id == id);
    if (wo is null) return Results.NotFound();
    if (wo.Status != WorkOrderStatus.Done || wo.Reception?.Status != ReceptionStatus.QualityControl)
        return Results.BadRequest(new { message = "فقط کار تکمیل‌شدهٔ پذیرشی که در صف QC است قابل بازبینی است." });
    if (wo.ChecklistQcStatus == WorkOrderChecklistQcStatus.Approved)
        return Results.BadRequest(new { message = "چک‌لیست این کار قبلاً توسط QC تأیید شده است." });
    if (string.IsNullOrWhiteSpace(req.InspectorName) || req.InspectorName.Trim().Length > 120)
        return Results.BadRequest(new { message = "نام کارشناس QC الزامی است و حداکثر ۱۲۰ نویسه باشد." });
    var note = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
    if (note?.Length > 2000) return Results.BadRequest(new { message = "یادداشت QC حداکثر ۲۰۰۰ نویسه است." });
    if (!req.Approved && string.IsNullOrWhiteSpace(note))
        return Results.BadRequest(new { message = "برای رد چک‌لیست و برگشت به ایستگاه، دلیل اصلاح را بنویسید." });

    var checklist = ReadStationChecklist(wo.StationChecklistJson);
    if (checklist.Count == 0)
        return Results.BadRequest(new { message = "این کار چک‌لیست ایستگاه ندارد و بازبینی جداگانهٔ QC لازم نیست." });
    if (req.Approved && checklist.Any(x => x.Result == WorkChecklistResult.Fail || (x.IsRequired && x.Result == WorkChecklistResult.NotChecked)))
        return Results.BadRequest(new { message = "تا وقتی همهٔ موارد اجباری بررسی نشده‌اند و هیچ موردی مردود است، تأیید QC ممکن نیست." });

    var now = DateTime.UtcNow;
    var inspector = req.InspectorName.Trim();
    var action = req.Approved ? "تأیید چک‌لیست کار ایستگاه توسط QC" : "رد چک‌لیست و بازگشت کار به ایستگاه";
    var actor = await ResolveChecklistAuditActorAsync(db, ctx, inspector);
    wo.ChecklistQcStatus = req.Approved ? WorkOrderChecklistQcStatus.Approved : WorkOrderChecklistQcStatus.Rejected;
    wo.ChecklistQcReviewedBy = inspector;
    wo.ChecklistQcReviewedAt = now;
    wo.ChecklistQcReviewNote = note;
    if (!req.Approved)
    {
        wo.Status = WorkOrderStatus.Returned;
        wo.CompletedAt = null;
        if (wo.Reception is not null) wo.Reception.Status = ReceptionStatus.InProgress;
    }
    var decision = req.Approved ? "تأیید شد" : "رد شد و به همان ایستگاه برگشت";
    AddChecklistAuditEntry(db, wo.Id, actor, action,
        $"کار #{wo.Id}، ایستگاه «{wo.WorkStation?.Name ?? "—"}»: چک‌لیست {decision}؛ کارشناس QC: {inspector}؛ توضیح: {note ?? "—"}.", now);
    await db.SaveChangesAsync();

    var full = await db.WorkOrders.AsNoTracking().Include(x => x.WorkStation).Include(x => x.Services)
        .Include(x => x.PartRequests).ThenInclude(pr => pr.Part!)
        .Include(x => x.Reception!).ThenInclude(r => r.Vehicle)
        .Include(x => x.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .FirstAsync(x => x.Id == id);
    return Results.Ok(ToWorkOrder(full));
});

// تاریخچهٔ تغییرات و امضای الکترونیکی چک‌لیست یک کار ایستگاه
app.MapGet("/api/workorders/{id:int}/checklist/history", async (int id, WorkshopDbContext db) =>
{
    if (!await db.WorkOrders.AsNoTracking().AnyAsync(x => x.Id == id)) return Results.NotFound();
    var rows = await db.AuditLogs.AsNoTracking()
        .Where(x => x.EntityType == "WorkOrderChecklist" && x.EntityId == id.ToString())
        .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(200).ToListAsync();
    return Results.Ok(rows.Select(x => new AuditLogDto
    {
        Id = x.Id, Username = x.Username, FullName = x.FullName, Role = x.Role,
        Action = x.Action, EntityType = x.EntityType, EntityId = x.EntityId,
        Description = x.Description, Success = x.Success, CreatedAt = x.CreatedAt
    }).ToList());
});

// پیوست عکسِ مدرک به مورد مردودِ چک‌لیست کار ایستگاه
app.MapPost("/api/workorders/{id:int}/checklist/{itemId:int}/photos", async (int id, int itemId, HttpRequest request, WorkshopDbContext db, HttpContext ctx) =>
{
    var wo = await db.WorkOrders.Include(o => o.WorkStation).Include(o => o.Services)
        .Include(o => o.PartRequests).ThenInclude(pr => pr.Part!)
        .Include(o => o.Reception!).ThenInclude(r => r.Vehicle)
        .Include(o => o.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .FirstOrDefaultAsync(o => o.Id == id);
    if (wo is null) return Results.NotFound();
    if (wo.Status != WorkOrderStatus.InProgress)
        return Results.BadRequest(new { message = "افزودن عکس فقط هنگام انجام کار ایستگاه ممکن است." });

    var items = ReadStationChecklist(wo.StationChecklistJson);
    var item = items.FirstOrDefault(x => x.Id == itemId);
    if (item is null) return Results.NotFound(new { message = "بند چک‌لیست پیدا نشد." });
    item.Photos ??= new();
    if (item.Result != WorkChecklistResult.Fail)
        return Results.BadRequest(new { message = "عکس مدرک فقط برای مورد مردود قابل ثبت است." });
    if (item.Photos.Count >= 5)
        return Results.BadRequest(new { message = "برای هر مورد حداکثر ۵ عکس می‌توان ثبت کرد." });
    if (!request.HasFormContentType) return Results.BadRequest(new { message = "فایل تصویری ارسال نشده است." });

    var form = await request.ReadFormAsync();
    var file = form.Files.FirstOrDefault();
    if (file is null || file.Length == 0) return Results.BadRequest(new { message = "فایل خالی است." });
    if (file.Length > 10 * 1024 * 1024) return Results.BadRequest(new { message = "حجم عکس باید کمتر از ۱۰ مگابایت باشد." });
    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp") ||
        !file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        return Results.BadRequest(new { message = "فقط فایل تصویری jpg/png/webp مجاز است." });

    await using (var signatureStream = file.OpenReadStream())
    {
        var header = new byte[12];
        var read = await signatureStream.ReadAsync(header);
        var jpeg = read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        var png = read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var webp = read >= 12 && header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F'
            && header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P';
        if (!(jpeg || png || webp)) return Results.BadRequest(new { message = "محتوای فایل، عکس معتبر نیست." });
    }

    var stored = $"checklist-{id}-{itemId}-{Guid.NewGuid():N}{ext}";
    var path = Path.Combine(uploadsRoot, stored);
    await using (var stream = System.IO.File.Create(path)) await file.CopyToAsync(stream);
    item.Photos.Add($"/uploads/damages/{stored}");
    wo.StationChecklistJson = JsonSerializer.Serialize(items);
    var photoActor = await ResolveChecklistAuditActorAsync(db, ctx, wo.TechnicianName);
    AddChecklistAuditEntry(db, wo.Id, photoActor, "پیوست عکس مدرک چک‌لیست ایستگاه",
        $"کار #{wo.Id}، بند #{item.Id} «{item.Title}»: عکس مدرک پیوست شد؛ نتیجهٔ بند: مردود.", DateTime.UtcNow);
    await db.SaveChangesAsync();
    return Results.Ok(ToWorkOrder(wo));
});

// ثبت خدمت انجام‌شده روی کار ایستگاه (فقط بعد از دریافت کار)
app.MapPost("/api/workorders/{id:int}/services", async (int id, AddServiceRequest req, WorkshopDbContext db) =>
{
    var wo = await db.WorkOrders.Include(o => o.WorkStation).FirstOrDefaultAsync(o => o.Id == id);
    if (wo is null) return Results.NotFound();
    if (wo.Status == WorkOrderStatus.Waiting) return Results.BadRequest(new { message = "ابتدا کار را در ایستگاه دریافت کنید." });
    if (wo.Status == WorkOrderStatus.Done) return Results.BadRequest(new { message = "کار تمام‌شده قابل ویرایش نیست." });
    var estimateGate = await db.RepairEstimates.AsNoTracking().FirstOrDefaultAsync(e => e.ReceptionId == wo.ReceptionId && e.IsCurrent);
    if (estimateGate is not null && estimateGate.Status != EstimateStatus.Approved)
        return Results.BadRequest(new { message = "ثبت خدمت/هزینه جدید تا تأیید برآورد توسط مشتری مجاز نیست." });
    if (string.IsNullOrWhiteSpace(req.ServiceTitle)) return Results.BadRequest(new { message = "عنوان خدمت الزامی است." });
    var svc = new ServiceRecord
    {
        WorkOrderId = id, ServiceTitle = req.ServiceTitle, Description = req.Description,
        LaborCost = req.LaborCost, DurationMinutes = Math.Max(0, req.DurationMinutes)
    };
    db.ServiceRecords.Add(svc);
    if (wo.Status == WorkOrderStatus.Received) { wo.Status = WorkOrderStatus.InProgress; wo.StartedAt ??= DateTime.UtcNow; }
    await db.SaveChangesAsync();

    return Results.Created($"/api/workorders/{id}/services/{svc.Id}",
        new ServiceDto { Id = svc.Id, ServiceTitle = svc.ServiceTitle, Description = svc.Description, LaborCost = svc.LaborCost, DurationMinutes = svc.DurationMinutes, PerformedAt = svc.PerformedAt });
});

// ویرایش خدمتی که تکنسین ثبت کرده است (فقط تا وقتی کار بسته نشده)
app.MapPut("/api/workorders/{id:int}/services/{serviceId:int}", async (int id, int serviceId, AddServiceRequest req, WorkshopDbContext db) =>
{
    var wo = await db.WorkOrders.FirstOrDefaultAsync(o => o.Id == id);
    if (wo is null) return Results.NotFound();
    if (wo.Status == WorkOrderStatus.Waiting) return Results.BadRequest(new { message = "ابتدا کار را در ایستگاه دریافت کنید." });
    if (wo.Status == WorkOrderStatus.Done) return Results.BadRequest(new { message = "کار تمام‌شده قابل ویرایش نیست." });
    var svc = await db.ServiceRecords.FirstOrDefaultAsync(s => s.Id == serviceId && s.WorkOrderId == id);
    if (svc is null) return Results.NotFound();
    var estimateGate = await db.RepairEstimates.AsNoTracking().FirstOrDefaultAsync(e => e.ReceptionId == wo.ReceptionId && e.IsCurrent);
    if (estimateGate is not null && estimateGate.Status != EstimateStatus.Approved)
        return Results.BadRequest(new { message = "ویرایش خدمت/هزینه تا تأیید برآورد توسط مشتری مجاز نیست." });
    if (string.IsNullOrWhiteSpace(req.ServiceTitle)) return Results.BadRequest(new { message = "عنوان خدمت الزامی است." });
    if (req.LaborCost < 0) return Results.BadRequest(new { message = "اجرت نمی‌تواند منفی باشد." });

    svc.ServiceTitle = req.ServiceTitle.Trim();
    svc.Description = req.Description;
    svc.LaborCost = req.LaborCost;
    svc.DurationMinutes = Math.Max(0, req.DurationMinutes);
    await db.SaveChangesAsync();

    return Results.Ok(new ServiceDto
    {
        Id = svc.Id, ServiceTitle = svc.ServiceTitle, Description = svc.Description,
        LaborCost = svc.LaborCost, DurationMinutes = svc.DurationMinutes, PerformedAt = svc.PerformedAt
    });
});

// حذف خدمت ثبت‌شده؛ خطوط Job View که به آن وصل بودند «snapshot» خود را نگه می‌دارند و فقط لینکشان قطع می‌شود
app.MapDelete("/api/workorders/{id:int}/services/{serviceId:int}", async (int id, int serviceId, WorkshopDbContext db) =>
{
    var wo = await db.WorkOrders.FirstOrDefaultAsync(o => o.Id == id);
    if (wo is null) return Results.NotFound();
    if (wo.Status == WorkOrderStatus.Waiting) return Results.BadRequest(new { message = "ابتدا کار را در ایستگاه دریافت کنید." });
    if (wo.Status == WorkOrderStatus.Done) return Results.BadRequest(new { message = "کار تمام‌شده قابل حذف خدمت نیست." });
    var svc = await db.ServiceRecords.FirstOrDefaultAsync(s => s.Id == serviceId && s.WorkOrderId == id);
    if (svc is null) return Results.NotFound();
    var estimateGate = await db.RepairEstimates.AsNoTracking().FirstOrDefaultAsync(e => e.ReceptionId == wo.ReceptionId && e.IsCurrent);
    if (estimateGate is not null && estimateGate.Status != EstimateStatus.Approved)
        return Results.BadRequest(new { message = "حذف خدمت/هزینه تا تأیید برآورد توسط مشتری مجاز نیست." });

    var linkedJobLines = await db.WorkshopJobLines.Where(l => l.SourceServiceId == serviceId).ToListAsync();
    foreach (var line in linkedJobLines) line.SourceServiceId = null;
    db.ServiceRecords.Remove(svc);
    await db.SaveChangesAsync();

    return Results.Ok(new { removed = true, unlinkedJobLines = linkedJobLines.Count });
});

// ---------------- تعاریف انبار (فاز ۳ انتقال تعاریف ERP) ----------------
app.MapGet("/api/inventory/warehouses", async (WorkshopDbContext db) =>
    Results.Ok(await db.Warehouses.AsNoTracking().OrderByDescending(w => w.IsDefault).ThenBy(w => w.Code)
        .Select(w => new { w.Id, w.Code, w.Name, w.Description, w.IsActive, w.AllowNegativeStock, w.CostingMethod, w.IsDefault })
        .ToListAsync()));

app.MapPost("/api/inventory/warehouses", async (WarehouseInput req, WorkshopDbContext db) =>
{
    var code = req.Code?.Trim(); var name = req.Name?.Trim();
    if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        return Results.BadRequest(new { message = "کد و نام انبار الزامی است." });
    if (req.CostingMethod is < InventoryCostingMethod.WeightedAverage or > InventoryCostingMethod.Lifo)
        return Results.BadRequest(new { message = "روش بهایابی معتبر نیست." });
    if (await db.Warehouses.AnyAsync(w => w.Code == code)) return Results.Conflict(new { message = "کد انبار تکراری است." });
    var warehouse = new Warehouse { Code = code, Name = name, Description = req.Description?.Trim(), AllowNegativeStock = req.AllowNegativeStock, CostingMethod = req.CostingMethod };
    db.Warehouses.Add(warehouse);
    await db.SaveChangesAsync();
    return Results.Created($"/api/inventory/warehouses/{warehouse.Id}", new { warehouse.Id, warehouse.Code, warehouse.Name, warehouse.Description, warehouse.IsActive, warehouse.AllowNegativeStock, warehouse.CostingMethod, warehouse.IsDefault });
});

app.MapPut("/api/inventory/warehouses/{id:int}", async (int id, WarehouseInput req, WorkshopDbContext db) =>
{
    var w = await db.Warehouses.FirstOrDefaultAsync(x => x.Id == id);
    if (w is null) return Results.NotFound();
    var code = req.Code?.Trim(); var name = req.Name?.Trim();
    if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) return Results.BadRequest(new { message = "کد و نام انبار الزامی است." });
    if (req.CostingMethod is < InventoryCostingMethod.WeightedAverage or > InventoryCostingMethod.Lifo) return Results.BadRequest(new { message = "روش بهایابی معتبر نیست." });
    if (req.CostingMethod != w.CostingMethod && await db.InventoryLedgerEntries.AnyAsync(e => e.WarehouseId == id))
        return Results.BadRequest(new { message = "پس از ثبت گردش انبار، تغییر روش بهایابی مجاز نیست؛ ابتدا کاردکس را با فرآیند بازسازی و تطبیق رسمی تغییر دهید." });
    if (await db.Warehouses.AnyAsync(x => x.Id != id && x.Code == code)) return Results.Conflict(new { message = "کد انبار تکراری است." });
    w.Code = code; w.Name = name; w.Description = req.Description?.Trim(); w.AllowNegativeStock = req.AllowNegativeStock; w.CostingMethod = req.CostingMethod;
    await db.SaveChangesAsync();
    return Results.Ok(new { w.Id, w.Code, w.Name, w.Description, w.IsActive, w.AllowNegativeStock, w.CostingMethod, w.IsDefault });
});

app.MapGet("/api/inventory/categories", async (WorkshopDbContext db) =>
    Results.Ok(await db.PartCategories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
        .Select(c => new { c.Id, c.Code, c.Name, c.ParentId, ParentName = c.Parent == null ? null : c.Parent.Name, c.MinStockLevel, c.MaxStockLevel, c.SortOrder, c.IsActive })
        .ToListAsync()));

app.MapPost("/api/inventory/categories", async (PartCategoryInput req, WorkshopDbContext db) =>
{
    var code = req.Code?.Trim(); var name = req.Name?.Trim();
    if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) return Results.BadRequest(new { message = "کد و نام گروه کالا الزامی است." });
    if (req.MinStockLevel < 0 || req.MaxStockLevel < 0 || (req.MaxStockLevel.HasValue && req.MaxStockLevel < req.MinStockLevel))
        return Results.BadRequest(new { message = "حداقل/حداکثر موجودی معتبر نیست." });
    if (await db.PartCategories.AnyAsync(c => c.Code == code)) return Results.Conflict(new { message = "کد گروه کالا تکراری است." });
    if (await db.PartCategories.AnyAsync(c => c.Name == name)) return Results.Conflict(new { message = "نام گروه کالا تکراری است." });
    if (req.ParentId.HasValue && !await db.PartCategories.AnyAsync(c => c.Id == req.ParentId && c.IsActive)) return Results.BadRequest(new { message = "گروه والد معتبر یا فعال نیست." });
    var c = new PartCategory { Code = code, Name = name, ParentId = req.ParentId, MinStockLevel = req.MinStockLevel, MaxStockLevel = req.MaxStockLevel, SortOrder = req.SortOrder };
    db.PartCategories.Add(c); await db.SaveChangesAsync();
    return Results.Created($"/api/inventory/categories/{c.Id}", new { c.Id, c.Code, c.Name, c.ParentId, c.MinStockLevel, c.MaxStockLevel, c.SortOrder, c.IsActive });
});

app.MapPut("/api/inventory/categories/{id:int}", async (int id, PartCategoryInput req, WorkshopDbContext db) =>
{
    var c = await db.PartCategories.FirstOrDefaultAsync(x => x.Id == id);
    if (c is null) return Results.NotFound();
    var code = req.Code?.Trim(); var name = req.Name?.Trim();
    if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) return Results.BadRequest(new { message = "کد و نام گروه کالا الزامی است." });
    if (req.MinStockLevel < 0 || req.MaxStockLevel < 0 || (req.MaxStockLevel.HasValue && req.MaxStockLevel < req.MinStockLevel)) return Results.BadRequest(new { message = "حداقل/حداکثر موجودی معتبر نیست." });
    if (req.ParentId == id) return Results.BadRequest(new { message = "گروه نمی‌تواند والد خودش باشد." });
    if (req.ParentId.HasValue && !await db.PartCategories.AnyAsync(x => x.Id == req.ParentId && x.IsActive)) return Results.BadRequest(new { message = "گروه والد معتبر یا فعال نیست." });
    if (req.ParentId.HasValue)
    {
        var ancestor = req.ParentId.Value; var visited = new HashSet<int>();
        // چرخه فقط وقتی است که در زنجیرهٔ والدها به گرهٔ تکراری برسیم؛ رسیدن به ریشه چرخه نیست.
        while (true)
        {
            if (!visited.Add(ancestor)) return Results.BadRequest(new { message = "سلسله‌مراتب فعلی چرخه دارد؛ ابتدا آن را اصلاح کنید." });
            if (ancestor == id) return Results.BadRequest(new { message = "این تغییر چرخه‌ای در سلسله‌مراتب گروه‌ها می‌سازد." });
            var parent = await db.PartCategories.Where(x => x.Id == ancestor).Select(x => x.ParentId).FirstOrDefaultAsync();
            if (!parent.HasValue) break;
            ancestor = parent.Value;
        }
    }
    if (await db.PartCategories.AnyAsync(x => x.Id != id && x.Code == code)) return Results.Conflict(new { message = "کد گروه کالا تکراری است." });
    if (await db.PartCategories.AnyAsync(x => x.Id != id && x.Name == name)) return Results.Conflict(new { message = "نام گروه کالا تکراری است." });
    var oldName = c.Name;
    c.Code = code; c.Name = name; c.ParentId = req.ParentId; c.MinStockLevel = req.MinStockLevel; c.MaxStockLevel = req.MaxStockLevel; c.SortOrder = req.SortOrder;
    await db.SaveChangesAsync();
    if (!string.Equals(oldName, name, StringComparison.Ordinal))
    {
        var linkedParts = await db.Parts.Where(p => p.CategoryId == id).ToListAsync();
        foreach (var part in linkedParts) part.Category = name;
        await db.SaveChangesAsync();
    }
    return Results.Ok(new { c.Id, c.Code, c.Name, c.ParentId, c.MinStockLevel, c.MaxStockLevel, c.SortOrder, c.IsActive });
});

app.MapPut("/api/inventory/categories/{id:int}/active", async (int id, bool isActive, WorkshopDbContext db) =>
{
    var c = await db.PartCategories.FirstOrDefaultAsync(x => x.Id == id);
    if (c is null) return Results.NotFound();
    if (!isActive && await db.PartCategories.AnyAsync(x => x.ParentId == id && x.IsActive)) return Results.Conflict(new { message = "ابتدا زیرگروه‌های فعال را غیرفعال کنید." });
    c.IsActive = isActive; await db.SaveChangesAsync();
    return Results.Ok(new { c.Id, c.IsActive });
});

app.MapGet("/api/inventory/document-types", async (WorkshopDbContext db) =>
    Results.Ok(await db.InventoryDocumentTypes.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.SortOrder)
        .Select(t => new { t.Id, t.Code, t.Name, t.Kind, t.RequiresSourceWarehouse, t.RequiresDestinationWarehouse, t.IsSystem, t.SortOrder }).ToListAsync()));

app.MapGet("/api/inventory/documents", async (InventoryDocumentStatus? status, WorkshopDbContext db) =>
{
    var query = db.InventoryDocuments.AsNoTracking().Include(d => d.DocumentType).Include(d => d.SourceWarehouse)
        .Include(d => d.DestinationWarehouse).Include(d => d.Lines).ThenInclude(l => l.Part).AsQueryable();
    if (status.HasValue) query = query.Where(d => d.Status == status.Value);
    var documents = await query.OrderByDescending(d => d.CreatedAt).Take(250).ToListAsync();
    var ids = documents.Select(d => d.Id).ToArray();
    var links = await db.InventoryDocuments.AsNoTracking()
        .Where(d => d.ReversalOfDocumentId.HasValue && ids.Contains(d.ReversalOfDocumentId.Value) && d.Status != InventoryDocumentStatus.Voided)
        .Select(d => new { OriginalId = d.ReversalOfDocumentId!.Value, ReversalId = d.Id }).ToListAsync();
    var reversalByOriginal = links.GroupBy(x => x.OriginalId).ToDictionary(g => g.Key, g => g.Max(x => x.ReversalId));
    return Results.Ok(documents.Select(d => ToInventoryDocumentDto(d, reversalByOriginal.GetValueOrDefault(d.Id))));
});

app.MapGet("/api/inventory/documents/{id:int}", async (int id, WorkshopDbContext db) =>
{
    var document = await db.InventoryDocuments.AsNoTracking().Include(d => d.DocumentType).Include(d => d.SourceWarehouse)
        .Include(d => d.DestinationWarehouse).Include(d => d.Lines).ThenInclude(l => l.Part).FirstOrDefaultAsync(d => d.Id == id);
    if (document is null) return Results.NotFound();
    var reversedBy = await db.InventoryDocuments.AsNoTracking()
        .Where(d => d.ReversalOfDocumentId == id && d.Status != InventoryDocumentStatus.Voided)
        .OrderByDescending(d => d.Id).Select(d => (int?)d.Id).FirstOrDefaultAsync();
    return Results.Ok(ToInventoryDocumentDto(document, reversedBy));
});

app.MapPost("/api/inventory/documents", async (InventoryDocumentInput req, HttpContext http, WorkshopDbContext db) =>
{
    var actor = http.Request.Headers["X-Acting-User"].FirstOrDefault() ?? "API";
    var (document, error) = await InventoryDocumentService.CreateAsync(db, req, actor);
    if (error is not null) return Results.BadRequest(new { message = error });
    return Results.Created($"/api/inventory/documents/{document!.Id}", await LoadInventoryDocumentDtoAsync(db, document.Id));
});

app.MapPut("/api/inventory/documents/{id:int}", async (int id, InventoryDocumentInput req, WorkshopDbContext db) =>
{
    var error = await InventoryDocumentService.ReplaceDraftAsync(db, id, req);
    if (error is not null) return error == "سند پیدا نشد." ? Results.NotFound(new { message = error }) : Results.BadRequest(new { message = error });
    return Results.Ok(await LoadInventoryDocumentDtoAsync(db, id));
});

app.MapPost("/api/inventory/documents/{id:int}/post", async (int id, HttpContext http, IConfiguration config, WorkshopDbContext db) =>
{
    if (!config.GetValue("Inventory:EnableDocumentPosting", false) || !config.GetValue("Inventory:CutoverCompleted", false))
        return Results.Conflict(new { message = "قطعی‌سازی سند تا تکمیل مهاجرت مانده‌ها و اتصال گردش‌های فعلی تعمیرگاه به دفتر انبار غیرفعال است." });
    try
    {
        var actor = http.Request.Headers["X-Acting-User"].FirstOrDefault() ?? "API";
        var error = await InventoryDocumentService.PostAsync(db, id, actor);
        if (error is not null) return error == "سند پیدا نشد." ? Results.NotFound(new { message = error }) : Results.BadRequest(new { message = error });
        return Results.Ok(await LoadInventoryDocumentDtoAsync(db, id));
    }
    catch (InventoryPostingException ex) { return Results.BadRequest(new { message = ex.Message }); }
});

app.MapPut("/api/inventory/documents/{id:int}/void", async (int id, WorkshopDbContext db) =>
{
    var error = await InventoryDocumentService.VoidDraftAsync(db, id);
    if (error is not null) return error == "سند پیدا نشد." ? Results.NotFound(new { message = error }) : Results.BadRequest(new { message = error });
    return Results.NoContent();
});

app.MapPost("/api/inventory/documents/{id:int}/reverse", async
    (int id, InventoryDocumentReversalInput req, HttpContext http, WorkshopDbContext db) =>
{
    if (!string.Equals(http.Request.Headers["X-Acting-Role"].FirstOrDefault(), nameof(UserRole.Admin), StringComparison.Ordinal))
        return Results.Forbid();
    var actor = http.Request.Headers["X-Acting-User"].FirstOrDefault() ?? "API";
    var (reversal, error) = await InventoryDocumentService.CreateReversalDraftAsync(db, id, req.Reason, actor);
    if (error is not null)
        return error == "سند پیدا نشد." ? Results.NotFound(new { message = error }) : Results.BadRequest(new { message = error });
    return Results.Created($"/api/inventory/documents/{reversal!.Id}", await LoadInventoryDocumentDtoAsync(db, reversal.Id));
});

app.MapGet("/api/inventory/stocks", async (int? warehouseId, int? partId, WorkshopDbContext db) =>
{
    var query = db.InventoryStocks.AsNoTracking().Include(s => s.Part).Include(s => s.Warehouse).AsQueryable();
    if (warehouseId.HasValue) query = query.Where(s => s.WarehouseId == warehouseId.Value);
    if (partId.HasValue) query = query.Where(s => s.PartId == partId.Value);
    return Results.Ok(await query.OrderBy(s => s.Part!.Name).Select(s => new InventoryStockDto
    { Id = s.Id, PartId = s.PartId, PartCode = s.Part!.Code, PartName = s.Part.Name, WarehouseId = s.WarehouseId, WarehouseName = s.Warehouse!.Name,
      Quantity = s.Quantity, InventoryValue = s.InventoryValue, AverageUnitCost = s.AverageUnitCost, IsOpeningValueReviewed = s.IsOpeningValueReviewed, UpdatedAt = s.UpdatedAt }).ToListAsync());
});

app.MapGet("/api/inventory/stock-report", async
    (WorkshopDbContext db, int? warehouseId = null, int? categoryId = null, string? q = null, bool lowStockOnly = false, int page = 1, int pageSize = 50) =>
{
    page = Math.Max(1, page);
    pageSize = Math.Clamp(pageSize <= 0 ? 50 : pageSize, 1, 200);
    var query = db.InventoryStocks.AsNoTracking().Include(s => s.Part).Include(s => s.Warehouse).AsQueryable();
    if (warehouseId.HasValue) query = query.Where(s => s.WarehouseId == warehouseId.Value);
    if (categoryId.HasValue) query = query.Where(s => s.Part!.CategoryId == categoryId.Value);
    if (!string.IsNullOrWhiteSpace(q))
    {
        var term = q.Trim();
        query = query.Where(s => s.Part!.Code.Contains(term) || s.Part.Name.Contains(term)
            || (s.Part.Barcode != null && s.Part.Barcode.Contains(term))
            || (s.Part.PartNumber != null && s.Part.PartNumber.Contains(term))
            || (s.Part.Model != null && s.Part.Model.Contains(term))
            || (s.Part.EnName != null && s.Part.EnName.Contains(term)));
    }
    if (lowStockOnly)
        query = query.Where(s => s.Quantity <= (s.Part!.ReorderPoint > 0 ? s.Part.ReorderPoint : s.Part.MinStockLevel));

    var totalCount = await query.CountAsync();
    var totals = await query.Select(s => new { s.Quantity, s.InventoryValue }).ToListAsync();
    var rows = await query.OrderBy(s => s.Part!.Name).ThenBy(s => s.Warehouse!.Name).ThenBy(s => s.Part!.Code)
        .Skip((page - 1) * pageSize).Take(pageSize)
        .Select(s => new InventoryStockReportRowDto
        {
            PartId = s.PartId, PartCode = s.Part!.Code, PartName = s.Part.Name, Category = s.Part.Category,
            WarehouseId = s.WarehouseId, WarehouseName = s.Warehouse!.Name, Quantity = s.Quantity,
            InventoryValue = s.InventoryValue, AverageUnitCost = s.Quantity == 0 ? 0 : s.InventoryValue / s.Quantity,
            CostingMethod = s.Warehouse!.CostingMethod,
            ReorderPoint = s.Part.ReorderPoint > 0 ? s.Part.ReorderPoint : s.Part.MinStockLevel,
            MaxStock = s.Part.MaxStock > 0 ? s.Part.MaxStock : null,
            IsLowStock = s.Quantity <= (s.Part.ReorderPoint > 0 ? s.Part.ReorderPoint : s.Part.MinStockLevel),
            IsAboveMaxStock = s.Part.MaxStock > 0 && s.Quantity > s.Part.MaxStock,
            IsOpeningValueReviewed = s.IsOpeningValueReviewed
        }).ToListAsync();
    return Results.Ok(new InventoryStockReportDto
    {
        Page = page, PageSize = pageSize, TotalCount = totalCount,
        TotalQuantity = totals.Sum(x => x.Quantity), TotalValue = totals.Sum(x => x.InventoryValue), Items = rows
    });
});

app.MapGet("/api/inventory/kardex", async
    (int partId, int warehouseId, DateOnly? fromDate, DateOnly? toDate, WorkshopDbContext db) =>
{
    if (partId <= 0 || warehouseId <= 0) return Results.BadRequest(new { message = "کالا و انبار برای کاردکس الزامی است." });
    if (fromDate.HasValue && toDate.HasValue && toDate.Value < fromDate.Value)
        return Results.BadRequest(new { message = "تاریخ پایان کاردکس نمی‌تواند قبل از تاریخ شروع باشد." });
    var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == partId);
    var warehouse = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == warehouseId);
    if (part is null || warehouse is null) return Results.NotFound(new { message = "کالا یا انبار پیدا نشد." });

    var ledger = await db.InventoryLedgerEntries.AsNoTracking().Include(e => e.Document).Include(e => e.DocumentLine)
        .Where(e => e.PartId == partId && e.WarehouseId == warehouseId
            && e.Document != null && e.Document.Status == InventoryDocumentStatus.Posted)
        .OrderBy(e => e.Document!.DocumentDate).ThenBy(e => e.DocumentId).ThenBy(e => e.Id).ToListAsync();
    var before = fromDate.HasValue
        ? ledger.Where(e => DateOnly.FromDateTime(e.Document!.DocumentDate) < fromDate.Value).ToList()
        : new List<InventoryLedgerEntry>();
    var period = ledger.Where(e => (!fromDate.HasValue || DateOnly.FromDateTime(e.Document!.DocumentDate) >= fromDate.Value)
        && (!toDate.HasValue || DateOnly.FromDateTime(e.Document!.DocumentDate) <= toDate.Value)).ToList();
    var openingQuantity = before.Sum(e => e.QuantityChange);
    var openingValue = before.Sum(e => e.ValueChange);
    var balanceQuantity = openingQuantity;
    var balanceValue = openingValue;
    var rows = new List<InventoryKardexRowDto>();
    foreach (var entry in period)
    {
        balanceQuantity += entry.QuantityChange;
        balanceValue = decimal.Round(balanceValue + entry.ValueChange, 4, MidpointRounding.AwayFromZero);
        rows.Add(new InventoryKardexRowDto
        {
            LedgerEntryId = entry.Id, DocumentId = entry.DocumentId, DocumentNumber = entry.Document!.Number,
            DocumentKind = entry.Document.Kind, DocumentDate = entry.Document.DocumentDate,
            Reference = entry.Document.Reference, Note = entry.Document.Note,
            QuantityChange = entry.QuantityChange, UnitCost = entry.UnitCost, ValueChange = entry.ValueChange,
            BatchNumber = entry.DocumentLine?.BatchNumber, SerialNumber = entry.DocumentLine?.SerialNumber,
            ExpiryDate = entry.DocumentLine?.ExpiryDate,
            BalanceQuantity = balanceQuantity, BalanceValue = balanceValue
        });
    }
    return Results.Ok(new InventoryKardexReportDto
    {
        PartId = part.Id, PartCode = part.Code, PartName = part.Name, WarehouseId = warehouse.Id,
        WarehouseName = warehouse.Name, FromDate = fromDate, ToDate = toDate,
        OpeningQuantity = openingQuantity, OpeningValue = openingValue,
        PeriodQuantityChange = period.Sum(e => e.QuantityChange), PeriodValueChange = period.Sum(e => e.ValueChange),
        ClosingQuantity = balanceQuantity, ClosingValue = balanceValue, Entries = rows
    });
});

app.MapPost("/api/inventory/valuation/rebuild", async
    (InventoryValuationRebuildInput req, HttpContext http, IConfiguration config, WorkshopDbContext db) =>
{
    if (!string.Equals(http.Request.Headers["X-Acting-Role"].FirstOrDefault(), nameof(UserRole.Admin), StringComparison.Ordinal))
        return Results.Forbid();
    if (req.Apply && (!config.GetValue("Inventory:EnableDocumentPosting", false)
        || !config.GetValue("Inventory:CutoverCompleted", false) || !inventoryPostingStartupValidated))
        return Results.Conflict(new { message = "اعمال بازسازی فقط پس از فعال‌شدن ایمن posting و عبور پیش‌بررسی startup مجاز است؛ dry-run همچنان در دسترس است." });
    try
    {
        var result = await InventoryValuationRebuildService.RebuildAsync(db, req.Apply);
        if (req.Apply && !result.CanApply) return Results.Conflict(result);
        return Results.Ok(result);
    }
    catch (InventoryPostingException ex) { return Results.BadRequest(new { message = ex.Message }); }
});

app.MapPut("/api/inventory/stocks/{partId:int}/{warehouseId:int}/opening-valuation", async
    (int partId, int warehouseId, InventoryOpeningValuationInput req, WorkshopDbContext db) =>
{
    if (req.UnitCost < 0 || req.UnitCost != decimal.Round(req.UnitCost, 4))
        return Results.BadRequest(new { message = "بهای افتتاحیه باید نامنفی و حداکثر چهار رقم اعشار باشد." });
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var stock = await db.InventoryStocks.FirstOrDefaultAsync(s => s.PartId == partId && s.WarehouseId == warehouseId);
    if (stock is null) return Results.NotFound(new { message = "ماندهٔ کالا/انبار پیدا نشد." });
    if (await db.InventoryLedgerEntries.AnyAsync(e => e.PartId == partId && e.WarehouseId == warehouseId && e.Document != null && e.Document.Kind != InventoryDocumentKind.Opening))
        return Results.Conflict(new { message = "برای این کالا/انبار گردش عملیاتی ثبت شده؛ ارزش افتتاحیه دیگر قابل بازنویسی نیست." });
    var openingEntries = await db.InventoryLedgerEntries.Include(e => e.DocumentLine)
        .Where(e => e.PartId == partId && e.WarehouseId == warehouseId && e.Document != null && e.Document.Kind == InventoryDocumentKind.Opening)
        .OrderBy(e => e.Id).ToListAsync();
    if (stock.Quantity > 0 && openingEntries.Count == 0)
        return Results.Conflict(new { message = "ردپای سند افتتاحیه برای این مانده وجود ندارد." });

    decimal balanceQuantity = 0, balanceValue = 0;
    foreach (var entry in openingEntries)
    {
        entry.UnitCost = req.UnitCost;
        entry.ValueChange = decimal.Round(entry.QuantityChange * req.UnitCost, 4, MidpointRounding.AwayFromZero);
        balanceQuantity += entry.QuantityChange; balanceValue += entry.ValueChange;
        entry.BalanceQuantityAfter = balanceQuantity; entry.BalanceValueAfter = balanceValue;
        if (entry.DocumentLine is not null) entry.DocumentLine.UnitCost = req.UnitCost;
    }
    if (openingEntries.Count > 0 && balanceQuantity != stock.Quantity)
        return Results.Conflict(new { message = "جمع سطرهای افتتاحیه با ماندهٔ فعلی برابر نیست؛ تطبیق دستی لازم است." });
    stock.InventoryValue = decimal.Round(stock.Quantity * req.UnitCost, 4, MidpointRounding.AwayFromZero);
    stock.IsOpeningValueReviewed = true; stock.UpdatedAt = DateTime.UtcNow;
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    return Results.Ok(new { stock.PartId, stock.WarehouseId, stock.Quantity, stock.InventoryValue, stock.IsOpeningValueReviewed });
});

app.MapGet("/api/inventory/ledger",  async (int? partId, int? warehouseId, WorkshopDbContext db) =>
{
    var query = db.InventoryLedgerEntries.AsNoTracking().AsQueryable();
    if (partId.HasValue) query = query.Where(e => e.PartId == partId.Value);
    if (warehouseId.HasValue) query = query.Where(e => e.WarehouseId == warehouseId.Value);
    return Results.Ok(await query.OrderByDescending(e => e.Id).Take(500).Select(e => new
    { e.Id, e.DocumentId, DocumentNumber = e.Document!.Number, e.DocumentLineId, e.PartId, e.WarehouseId,
      e.QuantityChange, e.UnitCost, e.ValueChange, BatchNumber = e.DocumentLine!.BatchNumber,
      SerialNumber = e.DocumentLine!.SerialNumber, ExpiryDate = e.DocumentLine!.ExpiryDate, e.BalanceQuantityAfter, e.BalanceValueAfter, e.CreatedAt }).ToListAsync());
});

app.MapGet("/api/inventory/reconciliation", async (WorkshopDbContext db) =>
{
    var parts = await db.Parts.AsNoTracking().Select(p => new { p.Id, p.Code, p.Name, p.StockQuantity }).ToListAsync();
    var warehouses = await db.Warehouses.AsNoTracking().ToDictionaryAsync(w => w.Id, w => w.Name);
    var defaultWarehouseId = await db.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).FirstOrDefaultAsync();
    var stocks = await db.InventoryStocks.AsNoTracking().Select(s => new
    { s.PartId, s.WarehouseId, s.Quantity, s.InventoryValue, s.IsOpeningValueReviewed }).ToListAsync();
    // Sum(decimal) is unsupported by the SQLite provider; fetch only the two numeric ledger fields and aggregate exactly in .NET.
    var ledgerEntries = await db.InventoryLedgerEntries.AsNoTracking()
        .Select(e => new { e.PartId, e.WarehouseId, e.QuantityChange, e.ValueChange }).ToListAsync();
    var ledger = ledgerEntries.GroupBy(e => new { e.PartId, e.WarehouseId })
        .Select(g => new { g.Key.PartId, g.Key.WarehouseId, Quantity = g.Sum(e => e.QuantityChange), Value = g.Sum(e => e.ValueChange) }).ToList();
    var ledgerByStock = ledger.ToDictionary(x => (x.PartId, x.WarehouseId));
    var partById = parts.ToDictionary(p => p.Id);
    var rows = new List<InventoryReconciliationRowDto>();

    foreach (var s in stocks)
    {
        ledgerByStock.TryGetValue((s.PartId, s.WarehouseId), out var l);
        var part = partById.GetValueOrDefault(s.PartId);
        var differences = new List<string>();
        var ledgerQty = l?.Quantity ?? 0; var ledgerValue = l?.Value ?? 0;
        if (ledgerQty != s.Quantity) differences.Add("مانده با جمع دفتر انبار برابر نیست.");
        if (decimal.Round(ledgerValue, 4) != decimal.Round(s.InventoryValue, 4)) differences.Add("ارزش مانده با جمع دفتر برابر نیست.");
        if (s.Quantity > 0 && !s.IsOpeningValueReviewed) differences.Add("ارزش افتتاحیه بازبینی نشده است.");
        if (part is not null && differences.Count > 0)
            rows.Add(new InventoryReconciliationRowDto
            {
                PartId = part.Id, PartCode = part.Code, PartName = part.Name, WarehouseId = s.WarehouseId,
                WarehouseName = warehouses.GetValueOrDefault(s.WarehouseId, "?"), LegacyPartQuantity = part.StockQuantity,
                StockQuantity = s.Quantity, LedgerQuantity = ledgerQty, StockValue = s.InventoryValue,
                LedgerValue = ledgerValue, OpeningValueReviewed = s.IsOpeningValueReviewed, Differences = differences
            });
    }

    var stockByPart = stocks.GroupBy(s => s.PartId).ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity));
    foreach (var p in parts)
    {
        var stockQty = stockByPart.GetValueOrDefault(p.Id);
        if (stockQty == p.StockQuantity) continue;
        var existing = rows.FirstOrDefault(r => r.PartId == p.Id);
        if (existing is null)
        {
            existing = new InventoryReconciliationRowDto
            {
                PartId = p.Id, PartCode = p.Code, PartName = p.Name,
                WarehouseId = defaultWarehouseId, WarehouseName = warehouses.GetValueOrDefault(defaultWarehouseId, "—"),
                LegacyPartQuantity = p.StockQuantity, StockQuantity = stockQty,
                LedgerQuantity = ledger.Where(x => x.PartId == p.Id).Sum(x => x.Quantity),
                LedgerValue = ledger.Where(x => x.PartId == p.Id).Sum(x => x.Value)
            };
            rows.Add(existing);
        }
        existing.Differences.Add("موجودی تجمیعی قدیمی قطعه با جمع موجودی انبارها برابر نیست.");
        existing.LegacyPartQuantity = p.StockQuantity;
    }

    foreach (var l in ledger.Where(l => !stocks.Any(s => s.PartId == l.PartId && s.WarehouseId == l.WarehouseId)))
    {
        if (!partById.TryGetValue(l.PartId, out var part)) continue;
        rows.Add(new InventoryReconciliationRowDto
        {
            PartId = part.Id, PartCode = part.Code, PartName = part.Name, WarehouseId = l.WarehouseId,
            WarehouseName = warehouses.GetValueOrDefault(l.WarehouseId, "?"), LegacyPartQuantity = part.StockQuantity,
            LedgerQuantity = l.Quantity, LedgerValue = l.Value,
            Differences = { "گردش دفتر بدون سطر ماندهٔ کالا/انبار است." }
        });
    }

    var documents = await db.InventoryDocuments.AsNoTracking().Select(d => new { d.Id, d.Status }).ToListAsync();
    var ledgerDocumentIds = (await db.InventoryLedgerEntries.AsNoTracking().Select(e => e.DocumentId).Distinct().ToListAsync()).ToHashSet();
    var postedMissingLedger = documents.Count(d => d.Status == InventoryDocumentStatus.Posted && !ledgerDocumentIds.Contains(d.Id));
    var nonPostedWithLedger = documents.Count(d => d.Status != InventoryDocumentStatus.Posted && ledgerDocumentIds.Contains(d.Id));
    var deliveredRequestIds = await db.PartRequests.AsNoTracking().Where(r => r.Status == PartRequestStatus.Delivered).Select(r => r.Id).ToListAsync();
    var issueRequestIds = (await db.InventoryDocumentLines.AsNoTracking()
        .Where(l => l.PartRequestId.HasValue && l.Document!.Kind == InventoryDocumentKind.Issue
            && l.Document.Status == InventoryDocumentStatus.Posted)
        .Select(l => l.PartRequestId!.Value).Distinct().ToListAsync()).ToHashSet();
    var legacyDelivered = deliveredRequestIds.Count(id => !issueRequestIds.Contains(id));

    var report = new InventoryReconciliationReportDto
    {
        PartCount = parts.Count, StockRowCount = stocks.Count, LedgerEntryCount = ledgerEntries.Count,
        DraftDocumentCount = documents.Count(d => d.Status == InventoryDocumentStatus.Draft),
        PostedDocumentCount = documents.Count(d => d.Status == InventoryDocumentStatus.Posted),
        LegacyDeliveredRequestsWithoutNewIssueDocument = legacyDelivered,
        LegacyQuantityTotal = parts.Sum(p => (decimal)p.StockQuantity), InventoryStockQuantityTotal = stocks.Sum(s => s.Quantity),
        LedgerQuantityTotal = ledger.Sum(e => e.Quantity), InventoryValueTotal = stocks.Sum(s => s.InventoryValue),
        Differences = rows.Take(250).ToList()
    };
    if (rows.Any(r => r.Differences.Any(d => d.Contains("برابر نیست", StringComparison.Ordinal) || d.Contains("بدون سطر", StringComparison.Ordinal))))
        report.BlockingIssues.Add("اختلاف مقدار/ارزش میان مانده، دفتر یا موجودی قدیمی وجود دارد.");
    if (stocks.Any(s => s.Quantity > 0 && !s.IsOpeningValueReviewed))
        report.BlockingIssues.Add("ارزش افتتاحیهٔ یک یا چند ماندهٔ مثبت بازبینی نشده است.");
    if (postedMissingLedger > 0) report.BlockingIssues.Add($"{postedMissingLedger} سند قطعی‌شده دفتر گردش ندارد.");
    if (nonPostedWithLedger > 0) report.BlockingIssues.Add($"{nonPostedWithLedger} سند غیرقطعی دارای گردش دفتر است.");
    report.DataReconciled = report.BlockingIssues.Count == 0;
    return Results.Ok(report);
});

// پیش‌بررسی cutover فقط خواندنی است؛ هیچ flag یا داده‌ای را تغییر نمی‌دهد.
app.MapGet("/api/inventory/cutover-readiness", async (WorkshopDbContext db, IConfiguration config) =>
{
    var providerName = db.Database.ProviderName ?? "Unknown";
    var isSqlServer = providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase);
    var postingEnabled = config.GetValue("Inventory:EnableDocumentPosting", false);
    var cutoverCompleted = config.GetValue("Inventory:CutoverCompleted", false);
    var report = new InventoryCutoverReadinessDto
    {
        DatabaseProvider = providerName,
        IsSqlServer = isSqlServer,
        PostingEnabled = postingEnabled,
        CutoverCompletedFlag = cutoverCompleted,
        FeatureFlagsConsistent = postingEnabled == cutoverCompleted
    };

    try { report.DatabaseReachable = await db.Database.CanConnectAsync(); }
    catch (Exception ex) { Console.WriteLine("[Inventory preflight] Database connectivity check failed: " + ex.Message); }

    var appliedMigrations = new List<string>();
    var pendingMigrations = new List<string>();
    if (isSqlServer && report.DatabaseReachable)
    {
        try
        {
            appliedMigrations = (await db.Database.GetAppliedMigrationsAsync()).ToList();
            pendingMigrations = (await db.Database.GetPendingMigrationsAsync()).ToList();
        }
        catch (Exception ex)
        {
            Console.WriteLine("[Inventory preflight] Migration check failed: " + ex.Message);
            pendingMigrations.Add("migration-status-unavailable");
        }
    }
    report.AppliedMigrationCount = isSqlServer && report.DatabaseReachable ? appliedMigrations.Count : -1;
    report.PendingMigrationCount = isSqlServer && report.DatabaseReachable ? pendingMigrations.Count : -1;

    // Do not query new inventory tables on an unmigrated SQL Server: this endpoint must still explain the pending state instead of returning 500.
    var dataChecksAvailable = !isSqlServer || (report.DatabaseReachable && pendingMigrations.Count == 0);
    var legacyBalancesMatch = false; var stockLedgerMatches = false; var documentLedgerMatches = false;
    if (dataChecksAvailable && report.DatabaseReachable)
    {
        try
        {
            var parts = await db.Parts.AsNoTracking().Select(p => new { p.Id, p.StockQuantity }).ToListAsync();
            var stocks = await db.InventoryStocks.AsNoTracking().Select(s => new
            { s.PartId, s.WarehouseId, s.Quantity, s.InventoryValue, s.IsOpeningValueReviewed }).ToListAsync();
            var ledgerEntries = await db.InventoryLedgerEntries.AsNoTracking().Select(e => new
            { e.PartId, e.WarehouseId, e.DocumentId, e.QuantityChange, e.ValueChange }).ToListAsync();
            var ledger = ledgerEntries.GroupBy(e => new { e.PartId, e.WarehouseId }).ToDictionary(g =>
                (g.Key.PartId, g.Key.WarehouseId), g => (Quantity: g.Sum(e => e.QuantityChange), Value: g.Sum(e => e.ValueChange)));
            var stockByKey = stocks.ToDictionary(s => (s.PartId, s.WarehouseId));
            var stockByPart = stocks.GroupBy(s => s.PartId).ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity));
            stockLedgerMatches = stocks.All(s => ledger.TryGetValue((s.PartId, s.WarehouseId), out var movement)
                && movement.Quantity == s.Quantity && decimal.Round(movement.Value, 4) == decimal.Round(s.InventoryValue, 4))
                && ledger.Keys.All(key => stockByKey.ContainsKey(key));
            legacyBalancesMatch = parts.All(p => stockByPart.GetValueOrDefault(p.Id) == p.StockQuantity);
            var documents = await db.InventoryDocuments.AsNoTracking().Select(d => new { d.Id, d.Status }).ToListAsync();
            var ledgerDocumentIds = ledgerEntries.Select(e => e.DocumentId).ToHashSet();
            documentLedgerMatches = documents.All(d => d.Status == InventoryDocumentStatus.Posted
                ? ledgerDocumentIds.Contains(d.Id) : !ledgerDocumentIds.Contains(d.Id));
            report.PositiveUnreviewedStockCount = stocks.Count(s => s.Quantity > 0 && !s.IsOpeningValueReviewed);
            report.NegativeLegacyPartCount = parts.Count(p => p.StockQuantity < 0);
            report.DraftDocumentCount = documents.Count(d => d.Status == InventoryDocumentStatus.Draft);
            report.PartCount = parts.Count; report.StockRowCount = stocks.Count; report.LedgerEntryCount = ledgerEntries.Count;
        }
        catch (Exception ex)
        {
            dataChecksAvailable = false;
            Console.WriteLine("[Inventory preflight] Inventory schema/data check failed: " + ex.Message);
        }
    }
    else dataChecksAvailable = false;
    if (!dataChecksAvailable)
    {
        report.PositiveUnreviewedStockCount = -1; report.NegativeLegacyPartCount = -1; report.DraftDocumentCount = -1;
        report.PartCount = -1; report.StockRowCount = -1; report.LedgerEntryCount = -1;
    }

    void AddCheck(string code, string title, bool passed, string detail)
        => report.Checks.Add(new InventoryCutoverCheckDto { Code = code, Title = title, Passed = passed, Detail = detail });

    AddCheck("sql-server", "پایگاه هدف SQL Server است", isSqlServer,
        isSqlServer ? providerName : "این بررسی روی پایگاه غیر SQL Server انجام شده و cutover عملیاتی را تأیید نمی‌کند.");
    AddCheck("database", "پایگاه داده در دسترس است", report.DatabaseReachable,
        report.DatabaseReachable ? "اتصال خواندنی موفق بود." : "اتصال به پایگاه برقرار نشد.");
    AddCheck("migrations", "وضعیت migrationها", isSqlServer && report.DatabaseReachable && pendingMigrations.Count == 0,
        !isSqlServer ? "برای SQLite قابل ارزیابی نیست."
            : !report.DatabaseReachable ? "به‌دلیل در دسترس نبودن پایگاه بررسی نشد."
            : pendingMigrations.Count == 0 ? $"بدون migration معوق؛ {appliedMigrations.Count} migration ثبت‌شده."
            : $"{pendingMigrations.Count} migration معوق یا وضعیت migration نامشخص است.");
    AddCheck("inventory-schema", "ساختار و دادهٔ انبار قابل بررسی است", dataChecksAvailable,
        dataChecksAvailable ? "جدول‌های انبار در دسترس‌اند." : "ابتدا migrationها را اعمال کنید یا دسترسی/ساختار پایگاه را بررسی کنید.");
    AddCheck("balances", "تطبیق ماندهٔ legacy با انبارها", dataChecksAvailable && legacyBalancesMatch,
        !dataChecksAvailable ? "به‌دلیل آماده‌نبودن schema، تطبیق انجام نشد."
            : legacyBalancesMatch ? "جمع موجودی انبارها با موجودی تجمیعی قطعات برابر است." : "موجودی legacy و جمع مانده‌های انبار برابر نیست.");
    AddCheck("ledger", "تطبیق مانده با دفتر گردش", dataChecksAvailable && stockLedgerMatches && documentLedgerMatches,
        !dataChecksAvailable ? "به‌دلیل آماده‌نبودن schema، تطبیق انجام نشد."
            : stockLedgerMatches && documentLedgerMatches ? "مقدار/ارزش مانده و دفتر و وضعیت اسناد سازگارند." : "اختلاف مانده/دفتر یا سند قطعی/غیرقطعی مشاهده شد.");
    AddCheck("opening-values", "بازبینی ارزش افتتاحیه", dataChecksAvailable && report.PositiveUnreviewedStockCount == 0,
        !dataChecksAvailable ? "به‌دلیل آماده‌نبودن schema بررسی نشد."
            : report.PositiveUnreviewedStockCount == 0 ? "همهٔ مانده‌های مثبت بازبینی شده‌اند." : $"{report.PositiveUnreviewedStockCount} ماندهٔ مثبت ارزش بازبینی‌نشده دارد.");
    AddCheck("negative-legacy", "نبود موجودی legacy منفی", dataChecksAvailable && report.NegativeLegacyPartCount == 0,
        !dataChecksAvailable ? "به‌دلیل آماده‌نبودن schema بررسی نشد."
            : report.NegativeLegacyPartCount == 0 ? "موجودی منفی legacy پیدا نشد." : $"{report.NegativeLegacyPartCount} کالا موجودی legacy منفی دارد.");
    AddCheck("draft-documents", "تعیین تکلیف پیش‌نویس‌ها", dataChecksAvailable && report.DraftDocumentCount == 0,
        !dataChecksAvailable ? "به‌دلیل آماده‌نبودن schema بررسی نشد."
            : report.DraftDocumentCount == 0 ? "پیش‌نویس باز وجود ندارد." : $"{report.DraftDocumentCount} پیش‌نویس باز باقی مانده است.");
    AddCheck("feature-flags", "سازگاری پرچم‌های قطعی‌سازی", report.FeatureFlagsConsistent,
        report.FeatureFlagsConsistent ? "دو پرچم یا هر دو خاموش‌اند یا هر دو روشن." : "دو پرچم باید هم‌زمان تغییر کنند؛ وضعیت فعلی ناسازگار است.");

    report.TechnicalPreflightPassed = report.Checks.All(c => c.Passed);
    report.DataChanged = false;
    return Results.Ok(report);
});

// ---------------- انبار و درخواست قطعه (گام ۳) ----------------
// قانون موجودی: «درخواست» موجودی را کم نمی‌کند؛ «تحویل» کسر می‌کند؛ «برگشت» برمی‌گرداند؛ فاکتور فقط «مصرف» را می‌بیند.
app.MapGet("/api/parts", async (string? q, string? category, WorkshopDbContext db) =>
{
    var query = db.Parts.AsNoTracking().AsQueryable();
    if (!string.IsNullOrWhiteSpace(q))
    {
        var term = q.Trim();
        query = query.Where(x => x.Name.Contains(term) || x.Code.Contains(term)
            || (x.Brand != null && x.Brand.Contains(term)) || (x.Barcode != null && x.Barcode.Contains(term))
            || (x.PartNumber != null && x.PartNumber.Contains(term)) || (x.Model != null && x.Model.Contains(term))
            || (x.EnName != null && x.EnName.Contains(term)));
    }
    if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Category == category);
    var list = await query.OrderBy(x => x.Category).ThenBy(x => x.Name).ToListAsync();
    return Results.Ok(list.Select(ToPart).ToList());
});

app.MapPost("/api/parts", async (PartInput req, WorkshopDbContext db, IConfiguration config) =>
{
    if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
        return Results.BadRequest(new { message = "کد و نام قطعه الزامی است." });
    var catalogError = ValidatePartCatalogInput(req);
    if (catalogError is not null) return Results.BadRequest(new { message = catalogError });
    if (req.StockQuantity > 0 && (req.TrackBatch || req.TrackSerial || req.TrackExpiry))
        return Results.BadRequest(new { message = "برای کالای رهگیری‌شده، موجودی اولیه را پس از ساخت کالا از سند افتتاحیهٔ دارای بچ/سریال/انقضا ثبت کنید." });
    var attributeError = await InventoryProductAttributeEndpoints.ValidatePartValuesAsync(db, 0, req.CategoryId, req.Attributes);
    if (attributeError is not null) return Results.BadRequest(new { message = attributeError });
    if (await db.Parts.AnyAsync(p => p.Code == req.Code.Trim()))
        return Results.BadRequest(new { message = "این کد قطعه قبلا ثبت شده است." });
    if (req.CategoryId.HasValue && !await db.PartCategories.AnyAsync(c => c.Id == req.CategoryId && c.IsActive))
        return Results.BadRequest(new { message = "گروه کالای انتخاب‌شده معتبر یا فعال نیست." });
    var categoryName = req.CategoryId.HasValue ? await db.PartCategories.Where(c => c.Id == req.CategoryId).Select(c => c.Name).FirstAsync() : req.Category;
    var part = new Part
    {
        Code = req.Code.Trim(), Name = req.Name.Trim(), Category = categoryName, CategoryId = req.CategoryId,
        Brand = CleanPartText(req.Brand, 100), FitsFor = CleanPartText(req.FitsFor, 500), Location = CleanPartText(req.Location, 100),
        Unit = string.IsNullOrWhiteSpace(req.Unit) ? "عدد" : CleanPartText(req.Unit, 50),
        EnName = CleanPartText(req.EnName, 200), SecondUnit = CleanPartText(req.SecondUnit, 50), UnitFactor = req.UnitFactor,
        Model = CleanPartText(req.Model, 100), PartNumber = CleanPartText(req.PartNumber, 100), Barcode = CleanPartText(req.Barcode, 100),
        PurchasePrice = req.PurchasePrice, SalePrice = req.SalePrice,
        MinStockLevel = Math.Max(0, req.MinStockLevel), ReorderPoint = req.ReorderPoint ?? Math.Max(0, req.MinStockLevel),
        MaxStock = req.MaxStock, MinOrderQty = req.MinOrderQty,
        TrackBatch = req.TrackBatch, TrackSerial = req.TrackSerial, TrackExpiry = req.TrackExpiry,
        ShelfLifeDays = req.ShelfLifeDays, Weight = req.Weight, Length = req.Length, Width = req.Width, Height = req.Height,
        Description = CleanPartText(req.Description, 2000), Note = CleanPartText(req.Note, 1000),
        StockQuantity = Math.Max(0, req.StockQuantity)
    };
    var cutoverEnabled = config.GetValue("Inventory:EnableDocumentPosting", false) && config.GetValue("Inventory:CutoverCompleted", false);
    var needsAtomicCreate = cutoverEnabled || req.Attributes is not null;
    await using var inventoryInitializationTransaction = needsAtomicCreate
        ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable) : null;
    db.Parts.Add(part);
    await db.SaveChangesAsync();
    if (req.Attributes is not null)
        await InventoryProductAttributeEndpoints.SavePartValuesAsync(db, part.Id, req.Attributes);
    if (part.StockQuantity > 0)
    {
        db.InventoryTransactions.Add(new InventoryTransaction
        { PartId = part.Id, QuantityChange = part.StockQuantity, BalanceAfter = part.StockQuantity, TransactionType = "Initial", Note = "موجودی اولیه" });
        await db.SaveChangesAsync();
    }
    if (cutoverEnabled) await InventoryDocumentService.InitializeNewPartStockAsync(db, part.Id);
    if (inventoryInitializationTransaction is not null) await inventoryInitializationTransaction.CommitAsync();
    return Results.Created($"/api/parts/{part.Id}", ToPart(part));
});

// ویرایش مشخصات کالا (موجودی فقط از مسیر تعدیل انبار عوض می‌شود)
app.MapPut("/api/parts/{id:int}", async (int id, PartInput req, WorkshopDbContext db) =>
{
    var part = await db.Parts.FirstOrDefaultAsync(x => x.Id == id);
    if (part is null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(req.Name)) return Results.BadRequest(new { message = "نام قطعه الزامی است." });
    var catalogError = ValidatePartCatalogInput(req);
    if (catalogError is not null) return Results.BadRequest(new { message = catalogError });
    if (part.StockQuantity > 0 && (part.TrackBatch != req.TrackBatch || part.TrackSerial != req.TrackSerial || part.TrackExpiry != req.TrackExpiry))
        return Results.Conflict(new { message = "پرچم‌های رهگیری را در حالی که موجودی کالا مثبت است تغییر ندهید؛ ابتدا موجودی را از مسیر سندی تعیین تکلیف کنید." });
    if (!string.IsNullOrWhiteSpace(req.Code) && req.Code.Trim() != part.Code
        && await db.Parts.AnyAsync(x => x.Code == req.Code.Trim()))
        return Results.BadRequest(new { message = "این کد قطعه قبلا ثبت شده است." });
    if (req.CategoryId.HasValue && !await db.PartCategories.AnyAsync(c => c.Id == req.CategoryId && c.IsActive)) return Results.BadRequest(new { message = "گروه کالای انتخاب‌شده معتبر یا فعال نیست." });
    var attributeError = await InventoryProductAttributeEndpoints.ValidatePartValuesAsync(db, id, req.CategoryId, req.Attributes);
    if (attributeError is not null) return Results.BadRequest(new { message = attributeError });
    await using var attributeTransaction = req.Attributes is not null
        ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable) : null;
    if (!string.IsNullOrWhiteSpace(req.Code)) part.Code = req.Code.Trim();
    part.Name = req.Name.Trim(); part.CategoryId = req.CategoryId;
    part.Category = req.CategoryId.HasValue ? await db.PartCategories.Where(c => c.Id == req.CategoryId).Select(c => c.Name).FirstAsync() : req.Category;
    part.Brand = CleanPartText(req.Brand, 100);
    part.FitsFor = CleanPartText(req.FitsFor, 500); part.Location = CleanPartText(req.Location, 100);
    part.Unit = string.IsNullOrWhiteSpace(req.Unit) ? "عدد" : CleanPartText(req.Unit, 50);
    part.EnName = CleanPartText(req.EnName, 200); part.SecondUnit = CleanPartText(req.SecondUnit, 50); part.UnitFactor = req.UnitFactor;
    part.Model = CleanPartText(req.Model, 100); part.PartNumber = CleanPartText(req.PartNumber, 100); part.Barcode = CleanPartText(req.Barcode, 100);
    part.PurchasePrice = req.PurchasePrice; part.SalePrice = req.SalePrice;
    part.MinStockLevel = Math.Max(0, req.MinStockLevel); part.ReorderPoint = req.ReorderPoint ?? Math.Max(0, req.MinStockLevel);
    part.MaxStock = req.MaxStock; part.MinOrderQty = req.MinOrderQty;
    part.TrackBatch = req.TrackBatch; part.TrackSerial = req.TrackSerial; part.TrackExpiry = req.TrackExpiry;
    part.ShelfLifeDays = req.ShelfLifeDays; part.Weight = req.Weight; part.Length = req.Length; part.Width = req.Width; part.Height = req.Height;
    part.Description = CleanPartText(req.Description, 2000); part.Note = CleanPartText(req.Note, 1000);
    await db.SaveChangesAsync();
    if (req.Attributes is not null)
        await InventoryProductAttributeEndpoints.SavePartValuesAsync(db, part.Id, req.Attributes);
    if (attributeTransaction is not null) await attributeTransaction.CommitAsync();
    return Results.Ok(ToPart(part));
});

// تعدیل دستی انبار (ورود خرید / اصلاح / برگشت متفرقه) — خروجی منفی بیش از موجودی ممنوع
app.MapPost("/api/parts/{id:int}/stock-adjustment", async (int id, StockAdjustmentRequest req, WorkshopDbContext db, IConfiguration config) =>
{
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == id);
    if (part is null) return Results.NotFound();
    if (req.QuantityChange == 0) return Results.BadRequest(new { message = "تعداد تعدیل نمی‌تواند صفر باشد." });
    if (config.GetValue("Inventory:EnableDocumentPosting", false) && config.GetValue("Inventory:CutoverCompleted", false))
    {
        var warehouseId = await db.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).FirstAsync();
        var (doc, createError) = await InventoryDocumentService.CreateAsync(db, new InventoryDocumentInput
        {
            DocumentTypeId = 5, DestinationWarehouseId = warehouseId, Note = req.Note,
            Lines = { new InventoryDocumentLineInput { PartId = id, Quantity = req.QuantityChange, UnitCost = req.QuantityChange > 0 ? part.PurchasePrice : 0 } }
        }, "Stock adjustment");
        if (createError is not null) return Results.BadRequest(new { message = createError });
        try
        {
            var postError = await InventoryDocumentService.PostAsync(db, doc!.Id, "Stock adjustment");
            if (postError is not null) { await tx.RollbackAsync(); return Results.BadRequest(new { message = postError }); }
            await tx.CommitAsync();
            return Results.Ok(new PartDto { Id = part.Id, Code = part.Code, Name = part.Name, Unit = part.Unit, SalePrice = part.SalePrice, StockQuantity = part.StockQuantity, CategoryId = part.CategoryId });
        }
        catch (InventoryPostingException ex) { await tx.RollbackAsync(); return Results.BadRequest(new { message = ex.Message }); }
    }
    var balance = part.StockQuantity + req.QuantityChange;
    if (balance < 0) return Results.BadRequest(new { message = "موجودی نمی‌تواند منفی شود." });
    part.StockQuantity = balance;
    db.InventoryTransactions.Add(new InventoryTransaction
    { PartId = id, QuantityChange = req.QuantityChange, BalanceAfter = balance, TransactionType = "Adjustment", Note = req.Note });
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    return Results.Ok(new PartDto { Id = part.Id, Code = part.Code, Name = part.Name, Unit = part.Unit, SalePrice = part.SalePrice, StockQuantity = part.StockQuantity, CategoryId = part.CategoryId });
});

app.MapGet("/api/parts/{id:int}/transactions", async (int id, WorkshopDbContext db) =>
    Results.Ok(await db.InventoryTransactions.AsNoTracking().Where(t => t.PartId == id)
        .OrderByDescending(t => t.CreatedAt)
        .Select(t => new InventoryTransactionDto { Id = t.Id, QuantityChange = t.QuantityChange, BalanceAfter = t.BalanceAfter, TransactionType = t.TransactionType, CreatedAt = t.CreatedAt, Note = t.Note })
        .ToListAsync()));

// شمارش سراسری برای کارت‌های پنل انبار؛ مستقل از فیلتر فهرست درخواست‌ها
app.MapGet("/api/partrequests/summary", async (WorkshopDbContext db) =>
{
    var counts = await db.PartRequests.AsNoTracking()
        .GroupBy(pr => pr.Status)
        .Select(g => new { Status = g.Key, Count = g.Count() })
        .ToListAsync();
    return Results.Ok(new PartRequestSummaryDto
    {
        Total = counts.Sum(x => x.Count),
        Pending = counts.Where(x => x.Status == PartRequestStatus.Pending).Sum(x => x.Count),
        Approved = counts.Where(x => x.Status == PartRequestStatus.Approved).Sum(x => x.Count)
    });
});

app.MapGet("/api/partrequests", async (PartRequestStatus? status, int? workOrderId, int? receptionId, int? stationId, string? q, WorkshopDbContext db) =>
{
    var query = db.PartRequests.AsNoTracking().Include(pr => pr.Part)
        .Include(pr => pr.WorkOrder!).ThenInclude(o => o.WorkStation)
        .Include(pr => pr.WorkOrder!).ThenInclude(o => o.Reception!).ThenInclude(r => r.Vehicle)
        .AsQueryable();
    if (status is not null) query = query.Where(pr => pr.Status == status);
    if (workOrderId is not null) query = query.Where(pr => pr.WorkOrderId == workOrderId);
    if (receptionId is not null) query = query.Where(pr => pr.WorkOrder!.ReceptionId == receptionId);
    if (stationId is not null) query = query.Where(pr => pr.WorkOrder!.WorkStationId == stationId);
    if (!string.IsNullOrWhiteSpace(q))
    {
        var nq = IranianPlate.NormalizeDigits(q);
        query = query.Where(pr => pr.Part!.Name.Contains(q) || pr.Part.Code.Contains(q)
            || pr.WorkOrder!.Reception!.Vehicle!.PlateNumber.Contains(nq)
            || pr.WorkOrder.Reception.ReceptionNumber.Contains(q));
    }
    var list = await query.OrderByDescending(pr => pr.RequestedAt).Take(300).ToListAsync();
    var result = list.Select(pr => ToPartRequest(pr)).ToList();
    var requestIds = result.Select(r => r.Id).ToArray();
    if (requestIds.Length > 0)
    {
        var linkedDocs = await db.TotallInvDocLines.AsNoTracking()
            .Where(line => line.PartRequestId.HasValue && requestIds.Contains(line.PartRequestId.Value))
            .Select(line => new { RequestId = line.PartRequestId!.Value, line.DocId, Number = line.Doc!.Number })
            .ToListAsync();
        foreach (var group in linkedDocs.GroupBy(x => x.RequestId))
        {
            var link = group.OrderBy(x => x.DocId).First();
            var dto = result.First(x => x.Id == group.Key);
            dto.TotallIssueDocumentId = link.DocId;
            dto.TotallIssueDocumentNumber = link.Number;
        }
    }
    return Results.Ok(result);
});

// جزئیات کامل یک درخواست برای پنل انباردار
app.MapGet("/api/partrequests/{id:int}", async (int id, WorkshopDbContext db) =>
{
    var pr = await db.PartRequests.AsNoTracking().Include(x => x.Part)
        .Include(x => x.WorkOrder!).ThenInclude(o => o.WorkStation)
        .Include(x => x.WorkOrder!).ThenInclude(o => o.Services)
        .Include(x => x.WorkOrder!).ThenInclude(o => o.Reception!).ThenInclude(r => r.Vehicle)
        .Include(x => x.WorkOrder!).ThenInclude(o => o.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .FirstOrDefaultAsync(x => x.Id == id);
    if (pr is null) return Results.NotFound();
    var b = ToPartRequest(pr);
    var issueLink = await db.TotallInvDocLines.AsNoTracking().Where(line => line.PartRequestId == id)
        .OrderBy(line => line.DocId).Select(line => new { line.DocId, Number = line.Doc!.Number }).FirstOrDefaultAsync();
    b.TotallIssueDocumentId = issueLink?.DocId;
    b.TotallIssueDocumentNumber = issueLink?.Number;
    return Results.Ok(new PartRequestDetailDto
    {
        Id = b.Id, WorkOrderId = b.WorkOrderId, ReceptionId = b.ReceptionId, ReceptionNumber = b.ReceptionNumber,
        PlateNumber = b.PlateNumber, VehicleTitle = b.VehicleTitle, WorkStationName = b.WorkStationName, WorkStationId = b.WorkStationId,
        RequestedByName = b.RequestedByName,
        PartId = b.PartId, PartCode = b.PartCode, PartName = b.PartName, Quantity = b.Quantity, Priority = b.Priority, RequestNote = b.RequestNote, Status = b.Status,
        WarehouseNote = b.WarehouseNote, RequestedAt = b.RequestedAt, DecidedAt = b.DecidedAt, DeliveredAt = b.DeliveredAt,
        ConsumedQuantity = b.ConsumedQuantity, ReturnedQuantity = b.ReturnedQuantity, UnitPrice = b.UnitPrice,
        TotallIssueDocumentId = b.TotallIssueDocumentId, TotallIssueDocumentNumber = b.TotallIssueDocumentNumber,
        OwnerName = pr.WorkOrder?.Reception?.ReceivedByCustomer?.FullName ?? "",
        OwnerMobile = pr.WorkOrder?.Reception?.ReceivedByCustomer?.Mobile ?? "",
        TechnicianName = pr.WorkOrder?.TechnicianName,
        WorkOrderStatus = pr.WorkOrder?.Status ?? WorkOrderStatus.Waiting,
        ReceptionStatus = pr.WorkOrder?.Reception?.Status ?? ReceptionStatus.Received,
        CustomerDescription = pr.WorkOrder?.Reception?.CustomerDescription,
        CurrentPartStock = pr.Part?.StockQuantity ?? 0,
        Services = (pr.WorkOrder?.Services ?? new()).OrderBy(s => s.PerformedAt).Select(s => new ServiceDto
        {
            Id = s.Id, ServiceTitle = s.ServiceTitle, Description = s.Description,
            LaborCost = s.LaborCost, DurationMinutes = s.DurationMinutes, PerformedAt = s.PerformedAt
        }).ToList()
    });
});

// درخواست قطعه از ایستگاه — موجودی در این مرحله دست نمی‌خورد
app.MapPost("/api/workorders/{id:int}/partrequests", async (int id, CreatePartRequestInput req, HttpRequest request, WorkshopDbContext db) =>
{
    var wo = await db.WorkOrders.FirstOrDefaultAsync(o => o.Id == id);
    if (wo is null) return Results.NotFound();
    if (wo.Status == WorkOrderStatus.Done) return Results.BadRequest(new { message = "کار تمام‌شده نمی‌تواند درخواست قطعه بدهد." });
    var estimateGate = await db.RepairEstimates.AsNoTracking().FirstOrDefaultAsync(e => e.ReceptionId == wo.ReceptionId && e.IsCurrent);
    if (estimateGate is not null && estimateGate.Status != EstimateStatus.Approved)
        return Results.BadRequest(new { message = "درخواست قطعه/هزینه جدید تا تأیید برآورد توسط مشتری مجاز نیست." });
    if (!await db.Parts.AnyAsync(p => p.Id == req.PartId)) return Results.BadRequest(new { message = "قطعه یافت نشد." });
    if (req.Quantity <= 0) return Results.BadRequest(new { message = "تعداد باید بیشتر از صفر باشد." });
    // نام درخواست‌دهنده در لحظهٔ ثبت نگه داشته می‌شود تا در کارتابل انبار و روی فرم تحویل دیده شود.
    var actingUser = request.Headers["X-Acting-User"].FirstOrDefault();
    var requestedByName = string.IsNullOrWhiteSpace(actingUser)
        ? null
        : await db.AppUsers.AsNoTracking().Where(u => u.Username == actingUser).Select(u => u.FullName).FirstOrDefaultAsync();
    if (string.IsNullOrWhiteSpace(requestedByName)) requestedByName = string.IsNullOrWhiteSpace(actingUser) ? null : actingUser.Trim();
    var pr = new PartRequest
    {
        WorkOrderId = id, PartId = req.PartId, Quantity = req.Quantity, Priority = req.Priority,
        RequestNote = req.RequestNote, Status = PartRequestStatus.Pending, RequestedByName = requestedByName
    };
    db.PartRequests.Add(pr);
    await db.SaveChangesAsync();
    return Results.Created($"/api/partrequests/{pr.Id}", new { pr.Id });
});

// لغو درخواست توسط ایستگاه (فقط وقتی هنوز انبار تصمیم نگرفته است)
app.MapPut("/api/partrequests/{id:int}/cancel", async (int id, WorkshopDbContext db) =>
{
    var pr = await db.PartRequests.FirstOrDefaultAsync(x => x.Id == id);
    if (pr is null) return Results.NotFound();
    if (pr.Status != PartRequestStatus.Pending)
        return Results.BadRequest(new { message = "فقط درخواست «در انتظار» قابل لغو است." });
    pr.Status = PartRequestStatus.Cancelled;
    await db.SaveChangesAsync();
    return Results.Ok(ToPartRequest(await LoadPartRequestAsync(db, id)));
});

// جانشین‌کردن قطعهٔ درخواست: وقتی قطعهٔ درخواستی موجود نیست و کالای سازگار/جانشین موجود است،
// انباردار می‌تواند همان درخواست را روی کالای جانشین ببرد تا حوالهٔ خروج با کالای واقعی صادر شود.
app.MapPut("/api/partrequests/{id:int}/substitute", async (int id, SubstitutePartRequestInput req, WorkshopDbContext db) =>
{
    var pr = await db.PartRequests.Include(x => x.Part).FirstOrDefaultAsync(x => x.Id == id);
    if (pr is null) return Results.NotFound();
    if (pr.Status is not (PartRequestStatus.Pending or PartRequestStatus.Approved))
        return Results.BadRequest(new { message = "فقط درخواست در انتظار یا تأییدشده قابل تغییر به جانشین است." });
    if (req.ProductId <= 0) return Results.BadRequest(new { message = "کالای جانشین انتخاب نشده است." });
    if (!await db.TotallProducts.AnyAsync(p => p.Id == req.ProductId && p.IsActive))
        return Results.BadRequest(new { message = "کالای جانشین در کاتالوگ ERP فعال نیست." });

    // موجودی و مشخصات آینهٔ کارگاه باید تازه باشد؛ وگرنه حوالهٔ خروج با ماندهٔ قدیمی رد می‌شود.
    await ErpCatalogSync.SyncProductAsync(db, req.ProductId);
    var target = await db.Parts.FirstOrDefaultAsync(p => p.TotallProductId == req.ProductId);
    if (target is null) return Results.BadRequest(new { message = "کالای جانشین در کاتالوگ قطعات کارگاه بازتاب نشد." });
    if (target.Id == pr.PartId) return Results.BadRequest(new { message = "همین قطعه انتخاب شده است." });

    var previousName = pr.Part?.Name ?? "—";
    pr.PartId = target.Id;
    pr.UnitPrice = target.SalePrice;
    pr.RequestNote = string.IsNullOrWhiteSpace(pr.RequestNote)
        ? $"جانشین «{previousName}» با «{target.Name}»"
        : $"{pr.RequestNote} · جانشین «{previousName}» با «{target.Name}»";
    pr.WarehouseNote = string.IsNullOrWhiteSpace(pr.WarehouseNote)
        ? $"جانشین انتخاب شد: {target.Name}"
        : $"{pr.WarehouseNote} | جانشین: {target.Name}";
    await db.SaveChangesAsync();
    var dto = ToPartRequest(await LoadPartRequestAsync(db, id));
    return Results.Ok(new { request = dto, stock = target.StockQuantity, requested = pr.Quantity });
});

// تصمیم انبار: تأیید یا رد — باز هم موجودی کم نمی‌شود
app.MapPut("/api/partrequests/{id:int}/decision", async (int id, WarehouseDecisionRequest req, WorkshopDbContext db) =>
{
    var pr = await db.PartRequests.FirstOrDefaultAsync(x => x.Id == id);
    if (pr is null) return Results.NotFound();
    if (pr.Status != PartRequestStatus.Pending)
        return Results.BadRequest(new { message = "فقط درخواست «در انتظار» قابل تصمیم‌گیری است." });
    pr.Status = req.Approve ? PartRequestStatus.Approved : PartRequestStatus.Rejected;
    pr.WarehouseNote = req.Note; pr.DecidedAt = DateTime.UtcNow;
    await db.SaveChangesAsync();
    return Results.Ok(ToPartRequest(await LoadPartRequestAsync(db, id)));
});

// تحویل قطعه به ایستگاه: اینجاست که موجودی کسر و قیمت برای فاکتور قفل می‌شود
app.MapPut("/api/partrequests/{id:int}/deliver", async (int id, HttpRequest request, WorkshopDbContext db, IConfiguration config) =>
{
    var req = request.ContentLength > 0
        ? await request.ReadFromJsonAsync<PartRequestDeliveryInput>() ?? new PartRequestDeliveryInput()
        : new PartRequestDeliveryInput();
    req.SerialNumbers ??= new List<string>();
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var pr = await db.PartRequests.Include(x => x.Part).FirstOrDefaultAsync(x => x.Id == id);
    if (pr is null) return Results.NotFound();
    if (pr.Status != PartRequestStatus.Approved)
        return Results.BadRequest(new { message = "فقط درخواست تأییدشده قابل تحویل است." });
    if (pr.Part!.StockQuantity < pr.Quantity)
        return Results.BadRequest(new { message = $"موجودی کافی نیست (موجود: {pr.Part.StockQuantity}). ابتدا انبار را تعدیل کنید." });
    var serials = req.SerialNumbers.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();
    if (serials.Count != serials.Distinct(StringComparer.OrdinalIgnoreCase).Count())
        return Results.BadRequest(new { message = "شماره سریال تکراری است." });
    if (pr.Part.TrackBatch && string.IsNullOrWhiteSpace(req.BatchNumber))
        return Results.BadRequest(new { message = "شماره بچ برای این کالا الزامی است." });
    if (pr.Part.TrackSerial && serials.Count != pr.Quantity)
        return Results.BadRequest(new { message = $"برای تحویل این کالای سریال‌دار، دقیقاً {pr.Quantity} شماره سریال وارد کنید." });
    if (!pr.Part.TrackSerial && serials.Count > 0)
        return Results.BadRequest(new { message = "این کالا سریال‌دار نیست." });
    if (pr.Part.TrackExpiry && !req.ExpiryDate.HasValue)
        return Results.BadRequest(new { message = "تاریخ انقضا برای این کالا الزامی است." });
    if ((pr.Part.TrackBatch || pr.Part.TrackSerial || pr.Part.TrackExpiry)
        && !(config.GetValue("Inventory:EnableDocumentPosting", false) && config.GetValue("Inventory:CutoverCompleted", false)))
        return Results.Conflict(new { message = "تحویل کالای رهگیری‌شده نیازمند فعال بودن ثبت سند انبار است." });
    if (config.GetValue("Inventory:EnableDocumentPosting", false) && config.GetValue("Inventory:CutoverCompleted", false))
    {
        var warehouseId = await db.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).FirstAsync();
        var (doc, createError) = await InventoryDocumentService.CreateAsync(db, new InventoryDocumentInput
        {
            DocumentTypeId = 3, SourceWarehouseId = warehouseId, Reference = $"PART-REQUEST-{pr.Id}",
            Note = $"تحویل درخواست قطعه {pr.Id}",
            Lines = pr.Part.TrackSerial
                ? serials.Select(serial => new InventoryDocumentLineInput
                {
                    PartId = pr.PartId, PartRequestId = pr.Id, Quantity = 1, SalePriceSnapshot = pr.Part.SalePrice,
                    UnitCost = 0, BatchNumber = req.BatchNumber, SerialNumber = serial, ExpiryDate = req.ExpiryDate
                }).ToList()
                : new List<InventoryDocumentLineInput>
                {
                    new() { PartId = pr.PartId, PartRequestId = pr.Id, Quantity = pr.Quantity, SalePriceSnapshot = pr.Part.SalePrice,
                        UnitCost = 0, BatchNumber = req.BatchNumber, ExpiryDate = req.ExpiryDate }
                }
        }, "Warehouse workflow");
        if (createError is not null) { await tx.RollbackAsync(); return Results.BadRequest(new { message = createError }); }
        try
        {
            var postError = await InventoryDocumentService.PostAsync(db, doc!.Id, "Warehouse workflow");
            if (postError is not null) { await tx.RollbackAsync(); return Results.BadRequest(new { message = postError }); }
            pr.UnitPrice = pr.Part.SalePrice;
            pr.Status = PartRequestStatus.Delivered; pr.DeliveredAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.Ok(ToPartRequest(await LoadPartRequestAsync(db, id)));
        }
        catch (InventoryPostingException ex) { await tx.RollbackAsync(); return Results.BadRequest(new { message = ex.Message }); }
    }
    pr.Part.StockQuantity -= pr.Quantity;
    pr.UnitPrice = pr.Part.SalePrice;
    pr.Status = PartRequestStatus.Delivered; pr.DeliveredAt = DateTime.UtcNow;
    db.InventoryTransactions.Add(new InventoryTransaction
    {
        PartId = pr.PartId, QuantityChange = -pr.Quantity, BalanceAfter = pr.Part.StockQuantity,
        TransactionType = "IssueToStation", PartRequestId = pr.Id, Note = $"تحویل به ایستگاه (درخواست {pr.Id})"
    });
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    return Results.Ok(ToPartRequest(await LoadPartRequestAsync(db, id)));
});

// ثبت مصرف واقعی توسط ایستگاه — فقط تا سقف تحویل‌شده منهای برگشتی
app.MapPost("/api/partrequests/{id:int}/consume", async (int id, QuantityRequest req, WorkshopDbContext db) =>
{
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var pr = await db.PartRequests.FirstOrDefaultAsync(x => x.Id == id);
    if (pr is null) return Results.NotFound();
    if (pr.Status != PartRequestStatus.Delivered) return Results.BadRequest(new { message = "مصرف فقط بعد از تحویل قابل ثبت است." });
    var available = pr.Quantity - pr.ConsumedQuantity - pr.ReturnedQuantity;
    if (req.Quantity <= 0 || req.Quantity > available)
        return Results.BadRequest(new { message = $"تعداد مصرف نامعتبر است (قابل مصرف: {available})." });
    pr.ConsumedQuantity += req.Quantity;
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    return Results.Ok(ToPartRequest(await LoadPartRequestAsync(db, id)));
});

// برگشت قطعه مصرف‌نشده به انبار — موجودی برمی‌گردد
app.MapPost("/api/partrequests/{id:int}/return", async (int id, QuantityRequest req, WorkshopDbContext db, IConfiguration config) =>
{
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var pr = await db.PartRequests.Include(x => x.Part).FirstOrDefaultAsync(x => x.Id == id);
    if (pr is null) return Results.NotFound();
    if (pr.Status != PartRequestStatus.Delivered) return Results.BadRequest(new { message = "برگشت فقط بعد از تحویل قابل ثبت است." });
    var available = pr.Quantity - pr.ConsumedQuantity - pr.ReturnedQuantity;
    if (req.Quantity <= 0 || req.Quantity > available)
        return Results.BadRequest(new { message = $"تعداد برگشت نامعتبر است (قابل برگشت: {available})." });
    req.SerialNumbers ??= new List<string>();
    var returnSerials = req.SerialNumbers.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();
    if (returnSerials.Count != returnSerials.Distinct(StringComparer.OrdinalIgnoreCase).Count())
        return Results.BadRequest(new { message = "شماره سریال تکراری است." });
    if (pr.Part!.TrackBatch && string.IsNullOrWhiteSpace(req.BatchNumber))
        return Results.BadRequest(new { message = "شماره بچ برای این کالا الزامی است." });
    if (pr.Part.TrackSerial && returnSerials.Count != req.Quantity)
        return Results.BadRequest(new { message = $"برای برگشت کالای سریال‌دار، دقیقاً {req.Quantity} شماره سریال وارد کنید." });
    if (pr.Part.TrackSerial)
    {
        var deliveredSerials = await db.InventoryLedgerEntries.AsNoTracking()
            .Where(e => e.DocumentLine != null && e.DocumentLine.PartRequestId == pr.Id && e.QuantityChange < 0
                && e.DocumentLine.SerialNumber != null)
            .Select(e => e.DocumentLine!.SerialNumber!).ToListAsync();
        if (returnSerials.Any(serial => !deliveredSerials.Contains(serial, StringComparer.OrdinalIgnoreCase)))
            return Results.BadRequest(new { message = "فقط سریال‌هایی که برای همین درخواست تحویل شده‌اند قابل برگشت‌اند." });
    }
    if (pr.Part.TrackExpiry && !req.ExpiryDate.HasValue)
        return Results.BadRequest(new { message = "تاریخ انقضا برای این کالا الزامی است." });
    if ((pr.Part.TrackBatch || pr.Part.TrackSerial || pr.Part.TrackExpiry)
        && !(config.GetValue("Inventory:EnableDocumentPosting", false) && config.GetValue("Inventory:CutoverCompleted", false)))
        return Results.Conflict(new { message = "برگشت کالای رهگیری‌شده نیازمند فعال بودن ثبت سند انبار است." });
    if (config.GetValue("Inventory:EnableDocumentPosting", false) && config.GetValue("Inventory:CutoverCompleted", false))
    {
        var warehouseId = await db.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).FirstAsync();
        var historicalCost = await db.InventoryLedgerEntries.AsNoTracking()
            .Where(e => e.DocumentLine != null && e.DocumentLine.PartRequestId == pr.Id && e.QuantityChange < 0)
            .OrderBy(e => e.Id).Select(e => (decimal?)e.UnitCost).FirstOrDefaultAsync();
        var currentAverage = await db.InventoryStocks.Where(s => s.PartId == pr.PartId && s.WarehouseId == warehouseId)
            .Select(s => s.Quantity == 0 ? 0 : s.InventoryValue / s.Quantity).FirstOrDefaultAsync();
        var returnCost = historicalCost ?? currentAverage;
        var (doc, createError) = await InventoryDocumentService.CreateAsync(db, new InventoryDocumentInput
        {
            DocumentTypeId = 6, DestinationWarehouseId = warehouseId, Reference = $"PART-REQUEST-{pr.Id}",
            Note = $"برگشت از ایستگاه برای درخواست {pr.Id}",
            Lines = pr.Part.TrackSerial
                ? returnSerials.Select(serial => new InventoryDocumentLineInput
                {
                    PartId = pr.PartId, PartRequestId = pr.Id, Quantity = 1, UnitCost = returnCost,
                    SalePriceSnapshot = pr.UnitPrice, BatchNumber = req.BatchNumber, SerialNumber = serial, ExpiryDate = req.ExpiryDate
                }).ToList()
                : new List<InventoryDocumentLineInput>
                {
                    new() { PartId = pr.PartId, PartRequestId = pr.Id, Quantity = req.Quantity, UnitCost = returnCost,
                        SalePriceSnapshot = pr.UnitPrice, BatchNumber = req.BatchNumber, ExpiryDate = req.ExpiryDate }
                }
        }, "Warehouse workflow");
        if (createError is not null) { await tx.RollbackAsync(); return Results.BadRequest(new { message = createError }); }
        try
        {
            var postError = await InventoryDocumentService.PostAsync(db, doc!.Id, "Warehouse workflow");
            if (postError is not null) { await tx.RollbackAsync(); return Results.BadRequest(new { message = postError }); }
            pr.ReturnedQuantity += req.Quantity;
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.Ok(ToPartRequest(await LoadPartRequestAsync(db, id)));
        }
        catch (InventoryPostingException ex) { await tx.RollbackAsync(); return Results.BadRequest(new { message = ex.Message }); }
    }
    pr.ReturnedQuantity += req.Quantity;
    pr.Part!.StockQuantity += req.Quantity;
    db.InventoryTransactions.Add(new InventoryTransaction
    {
        PartId = pr.PartId, QuantityChange = req.Quantity, BalanceAfter = pr.Part.StockQuantity,
        TransactionType = "Return", PartRequestId = pr.Id, Note = $"برگشت از ایستگاه (درخواست {pr.Id})"
    });
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    return Results.Ok(ToPartRequest(await LoadPartRequestAsync(db, id)));
});

// ---------------- کنترل کیفیت، فاکتور و تحویل (گام ۴) ----------------
app.MapGet("/api/receptions/{id:int}/qc", async (int id, WorkshopDbContext db) =>
    Results.Ok((await db.QualityControls.AsNoTracking().Where(q => q.ReceptionId == id)
        .OrderByDescending(q => q.InspectedAt).ToListAsync()).Select(ToQc).ToList()));

// ثبت نتیجه QC: قبول = آماده تحویل | رد = برگشت به تعمیر (ارجاع مجدد به ایستگاه ممکن است)
app.MapPost("/api/receptions/{id:int}/qc", async (int id, SubmitQcRequest req, WorkshopDbContext db, ISmsSender sms) =>
{
    var reception = await db.Receptions.Include(r => r.ReceivedByCustomer).FirstOrDefaultAsync(r => r.Id == id);
    if (reception is null) return Results.NotFound();
    if (reception.Status != ReceptionStatus.QualityControl)
        return Results.BadRequest(new { message = "فقط خودروی «در صف کنترل کیفیت» قابل بازرسی است." });
    if (string.IsNullOrWhiteSpace(req.InspectorName))
        return Results.BadRequest(new { message = "نام کارشناس QC الزامی است." });
    if (req.Approved && req.Checklist.Count > 0 && req.Checklist.Values.Any(v => !v))
        return Results.BadRequest(new { message = "با وجود مورد تأییدنشده در چک‌لیست، قبول QC ممکن نیست؛ یا موارد را رفع کنید یا QC را رد کنید." });
    if (req.Approved && await HasPendingStationChecklistQcAsync(db, id))
        return Results.BadRequest(new { message = "ابتدا کارشناس QC باید چک‌لیست همهٔ ایستگاه‌ها را جداگانه تأیید کند." });

    var qc = new QualityControl
    {
        ReceptionId = id, InspectorName = req.InspectorName,
        Result = req.Approved ? QcResult.Approved : QcResult.Rejected,
        ChecklistJson = JsonSerializer.Serialize(req.Checklist), Notes = req.Notes
    };
    db.QualityControls.Add(qc);
    reception.Status = req.Approved ? ReceptionStatus.ReadyForDelivery : ReceptionStatus.InProgress;
    await db.SaveChangesAsync();
    if (req.Approved && reception.ReceivedByCustomer is not null)
    {
        try
        {
            var phone = KavenegarSmsSender.NormalizeIranianMobile(reception.ReceivedByCustomer.Mobile);
            await SendSmsTextAndLogAsync(db, sms, phone,
                $"اتوپرو: خودروی شما با موفقیت کنترل کیفیت شد و آمادهٔ تحویل است. شماره پذیرش {reception.ReceptionNumber}.",
                "آماده تحویل", id, null);
        }
        catch (InvalidOperationException) { }
    }
    return Results.Created($"/api/receptions/{id}/qc/{qc.Id}", ToQc(qc));
});

// ---------------- تنظیمات پیامک و گزارش ارسال ----------------
app.MapGet("/api/admin/sms-settings", async (WorkshopDbContext db, IConfiguration config) =>
{
    var s = await db.SmsGatewaySettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1);
    return Results.Ok(new SmsGatewaySettingsDto
    {
        Enabled = s?.Enabled ?? false, SenderNumber = s?.SenderNumber ?? "",
        VerifyTemplate = s?.VerifyTemplate ?? config["Sms:Kavenegar:VerifyTemplate"] ?? "",
        EstimateReminderHours = s?.EstimateReminderHours ?? 24, UpdatedAt = s?.UpdatedAt ?? DateTime.UtcNow,
        ApiKeyConfigured = !string.IsNullOrWhiteSpace(config["Sms:Kavenegar:ApiKey"])
    });
});

app.MapPut("/api/admin/sms-settings", async (SaveSmsGatewaySettingsRequest req, WorkshopDbContext db, IConfiguration config, IWebHostEnvironment env) =>
{
    if (req.SenderNumber?.Length > 30 || req.VerifyTemplate?.Length > 100 || req.EstimateReminderHours is < 2 or > 168)
        return Results.BadRequest(new { message = "شماره فرستنده، نام الگو یا فاصله یادآوری معتبر نیست." });
    var consoleMode = env.IsDevelopment() && string.Equals(config["Sms:Provider"], "Console", StringComparison.OrdinalIgnoreCase);
    if (req.Enabled && !consoleMode && (string.IsNullOrWhiteSpace(req.SenderNumber) || string.IsNullOrWhiteSpace(req.VerifyTemplate) || string.IsNullOrWhiteSpace(config["Sms:Kavenegar:ApiKey"])))
        return Results.BadRequest(new { message = "برای فعال‌سازی، شماره فرستنده، نام الگوی تأییدشده و API Key سرور لازم است." });
    var s = await db.SmsGatewaySettings.FirstOrDefaultAsync(x => x.Id == 1);
    if (s is null) { s = new SmsGatewaySettings { Id = 1 }; db.SmsGatewaySettings.Add(s); }
    s.Enabled = req.Enabled; s.SenderNumber = req.SenderNumber?.Trim() ?? "";
    s.VerifyTemplate = req.VerifyTemplate?.Trim() ?? ""; s.EstimateReminderHours = req.EstimateReminderHours;
    s.UpdatedAt = DateTime.UtcNow;
    await db.SaveChangesAsync();
    return Results.Ok(new SmsGatewaySettingsDto
    {
        Enabled = s.Enabled, SenderNumber = s.SenderNumber, VerifyTemplate = s.VerifyTemplate,
        EstimateReminderHours = s.EstimateReminderHours, UpdatedAt = s.UpdatedAt,
        ApiKeyConfigured = !string.IsNullOrWhiteSpace(config["Sms:Kavenegar:ApiKey"])
    });
});

app.MapGet("/api/admin/sms-deliveries", async (WorkshopDbContext db) =>
    Results.Ok(await db.SmsDeliveryLogs.AsNoTracking().OrderByDescending(x => x.AttemptedAt).Take(200)
        .Select(x => new SmsDeliveryLogDto
        {
            Id = x.Id, ReceptionId = x.ReceptionId, EstimateId = x.EstimateId, MessageType = x.MessageType,
            MaskedPhone = x.MaskedPhone, Success = x.Success, ProviderMessageId = x.ProviderMessageId,
            ErrorMessage = x.ErrorMessage, AttemptedAt = x.AttemptedAt
        }).ToListAsync()));

app.MapPost("/api/admin/sms-settings/test", async (SmsTestRequest req, WorkshopDbContext db, ISmsSender sms) =>
{
    string phone;
    try { phone = KavenegarSmsSender.NormalizeIranianMobile(req.Mobile); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { message = ex.Message }); }
    var (sent, _, error) = await SendSmsTextAndLogAsync(db, sms, phone,
        "پیام آزمایشی سامانه اتوپرو؛ تنظیمات پیامک فعال است.", "آزمایش تنظیمات", null, null);
    return sent ? Results.Ok(new { message = "پیام آزمایشی برای شمارهٔ واردشده ارسال شد." })
        : Results.BadRequest(new { message = error ?? "ارسال پیامک ناموفق بود." });
});

// ---------------- برآورد تعمیر، لینک تأیید و امضای الکترونیکی مشتری ----------------
app.MapGet("/api/receptions/{id:int}/estimate", async (int id, WorkshopDbContext db) =>
{
    if (!await db.Receptions.AnyAsync(r => r.Id == id)) return Results.NotFound();
    var estimate = await db.RepairEstimates.AsNoTracking().Include(e => e.Lines)
        .FirstOrDefaultAsync(e => e.ReceptionId == id && e.IsCurrent);
    return estimate is null ? Results.NotFound() : Results.Ok(await LoadEstimateAsync(db, estimate.Id));
});

app.MapGet("/api/receptions/{id:int}/estimates/history", async (int id, WorkshopDbContext db) =>
{
    var ids = await db.RepairEstimates.AsNoTracking().Where(e => e.ReceptionId == id)
        .OrderByDescending(e => e.Revision).Select(e => e.Id).ToListAsync();
    var items = new List<RepairEstimateDto>();
    foreach (var estimateId in ids) items.Add(await LoadEstimateAsync(db, estimateId));
    return Results.Ok(items);
});

app.MapPost("/api/receptions/{id:int}/estimate", async (int id, SaveEstimateRequest req, WorkshopDbContext db) =>
{
    var reception = await db.Receptions.FirstOrDefaultAsync(r => r.Id == id);
    if (reception is null) return Results.NotFound();
    if (reception.Status is ReceptionStatus.Delivered or ReceptionStatus.Cancelled)
        return Results.BadRequest(new { message = "برای پذیرش بسته‌شده نمی‌توان برآورد ساخت." });
    req.Lines ??= new();
    var estimate = await db.RepairEstimates.Include(e => e.Lines)
        .FirstOrDefaultAsync(e => e.ReceptionId == id && e.IsCurrent);
    // ردیف‌های ساخته‌شده از DVI در ویرایشگر دستی برآورد حذف/بازنویسی نمی‌شوند.
    var dviSourceLines = estimate?.Lines.Where(l => l.DviInspectionItemId is not null).ToList() ?? new();
    if ((req.Lines.Count == 0 && dviSourceLines.Count == 0) || req.Lines.Count + dviSourceLines.Count > 50)
        return Results.BadRequest(new { message = "برآورد باید بین ۱ تا ۵۰ ردیف داشته باشد." });
    if (req.Lines.Any(l => l.PartId is <= 0))
        return Results.BadRequest(new { message = "شناسه کالای انتخاب‌شده معتبر نیست." });

    // اگر کالا انتخاب شده باشد، نام و قیمت فروش را از خود کاتالوگ می‌خوانیم؛
    // ارسال قیمت جعلی از سمت مرورگر تاثیری روی مبلغ ثبت‌شده ندارد.
    var partIds = req.Lines.Where(l => l.PartId is not null).Select(l => l.PartId!.Value).Distinct().ToList();
    var parts = partIds.Count == 0
        ? new List<Part>()
        : await db.Parts.AsNoTracking().Where(p => partIds.Contains(p.Id)).ToListAsync();
    if (parts.Count != partIds.Count || parts.Any(p => !p.IsActive))
        return Results.BadRequest(new { message = "یکی از کالاهای انتخاب‌شده در انبار پیدا نشد یا غیرفعال است." });
    foreach (var line in req.Lines)
    {
        if (line.PartId is int partId)
        {
            var part = parts.Single(p => p.Id == partId);
            if (part.SalePrice is < 0 or > 1000000000000m)
                return Results.BadRequest(new { message = "قیمت فروش یکی از کالاها معتبر نیست." });
            line.PartId = part.Id;
            line.Category = "قطعه";
            line.Title = part.Name;
            line.UnitPrice = part.SalePrice;
        }
        if (string.IsNullOrWhiteSpace(line.Title) || line.Title.Length > 200 || (line.Category?.Length ?? 0) > 40 || line.Quantity is < 1 or > 1000 || line.UnitPrice is < 0 or > 1000000000000m)
            return Results.BadRequest(new { message = "شرح، تعداد یا قیمت یکی از ردیف‌ها معتبر نیست." });
    }
    if (req.Discount < 0 || req.TaxPercent is < 0 or > 100 || (req.Title?.Length ?? 0) > 120 || (req.Note?.Length ?? 0) > 1000)
        return Results.BadRequest(new { message = "عنوان، تخفیف یا مالیات معتبر نیست." });
    var subtotal = req.Lines.Sum(l => l.Quantity * l.UnitPrice) + dviSourceLines.Sum(l => l.Quantity * l.UnitPrice);
    if (req.Discount > subtotal) return Results.BadRequest(new { message = "تخفیف نمی‌تواند از جمع برآورد بیشتر باشد." });

    if (estimate is not null && estimate.Status == EstimateStatus.Sent && estimate.ExpiresAt <= DateTime.UtcNow)
        estimate.Status = EstimateStatus.Expired;
    var cloneDviLines = false;
    if (estimate is not null && (estimate.Status is EstimateStatus.Rejected or EstimateStatus.Expired or EstimateStatus.Approved))
    {
        estimate.IsCurrent = false;
        estimate = new RepairEstimate { ReceptionId = id, Revision = estimate.Revision + 1 };
        db.RepairEstimates.Add(estimate);
        cloneDviLines = true;
    }
    else if (estimate is not null && estimate.Status != EstimateStatus.Draft)
        return Results.BadRequest(new { message = "تا وقتی برآورد منتظر پاسخ است یا تأیید شده، تغییر مبلغ ممکن نیست. برای پاسخ‌نداده‌ها ابتدا منتظر پاسخ/انقضا بمانید." });
    else if (estimate is null)
    {
        var previous = await db.RepairEstimates.AsNoTracking().Where(e => e.ReceptionId == id)
            .OrderByDescending(e => e.Revision).Select(e => (int?)e.Revision).FirstOrDefaultAsync();
        estimate = new RepairEstimate { ReceptionId = id, Revision = (previous ?? 0) + 1 };
        db.RepairEstimates.Add(estimate);
    }
    else
    {
        // فقط ردیف‌های دستی قبلی حذف می‌شوند؛ ردیف‌های DVI tracked باقی می‌مانند.
        db.RepairEstimateLines.RemoveRange(estimate.Lines.Where(l => l.DviInspectionItemId is null));
    }
    // هر ویرایش مبلغ/شرح، امضای حضوری نسخهٔ قبلی را باطل می‌کند.
    if (estimate.InPersonSignatureAttachedAt is not null)
    {
        estimate.InPersonSignatureImageBase64 = null;
        estimate.InPersonSignatureContentType = null;
        estimate.InPersonSignatureSha256 = null;
        estimate.InPersonSignatureFileName = null;
        estimate.InPersonSignatureAttachedAt = null;
    }
    estimate.Title = string.IsNullOrWhiteSpace(req.Title) ? "برآورد هزینه تعمیر" : req.Title.Trim();
    estimate.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
    estimate.Discount = req.Discount;
    estimate.TaxPercent = req.TaxPercent;
    var manualLines = req.Lines.Select(l => new RepairEstimateLine
    {
        PartId = l.PartId,
        Category = string.IsNullOrWhiteSpace(l.Category) ? "اجرت" : l.Category.Trim(),
        Title = l.Title.Trim(), Quantity = l.Quantity, UnitPrice = l.UnitPrice
    }).ToList();
    if (cloneDviLines)
    {
        var clonedDviLines = dviSourceLines.Select(l => new RepairEstimateLine
        {
            DviInspectionItemId = l.DviInspectionItemId, PartId = l.PartId, Category = l.Category,
            Title = l.Title, Quantity = l.Quantity, UnitPrice = l.UnitPrice
        }).ToList();
        estimate.Lines = manualLines.Concat(clonedDviLines).ToList();
    }
    else estimate.Lines = manualLines.Concat(dviSourceLines).ToList();
    await db.SaveChangesAsync();
    if (cloneDviLines)
    {
        // در نسخهٔ جدید، پیوند بند DVI به شناسهٔ ردیف تازه به‌روز می‌شود.
        foreach (var line in estimate.Lines.Where(l => l.DviInspectionItemId is not null))
        {
            var item = await db.DviInspectionItems.FirstOrDefaultAsync(x => x.Id == line.DviInspectionItemId);
            if (item is not null)
            {
                item.EstimateLineId = line.Id;
                item.Disposition = DviDisposition.Included;
            }
        }
        await db.SaveChangesAsync();
    }
    return Results.Ok(await LoadEstimateAsync(db, estimate.Id));
});

app.MapPost("/api/receptions/{id:int}/estimate/in-person-signature", async (int id, EstimateInPersonSignatureRequest req, WorkshopDbContext db) =>
{
    var estimate = await db.RepairEstimates.FirstOrDefaultAsync(e => e.ReceptionId == id && e.IsCurrent);
    if (estimate is null) return Results.NotFound();
    if (!TryDecodeSignatureImage(req.SignatureDataUrl, out var image, out var contentType))
        return Results.BadRequest(new { message = "تصویر امضا معتبر نیست؛ PNG، JPG یا WebP تا حداکثر ۲ مگابایت ارسال کنید." });
    var fileName = string.IsNullOrWhiteSpace(req.FileName) ? "signature" : Path.GetFileName(req.FileName.Replace('\\', '/'));
    if (fileName.Length > 255) fileName = fileName[..255];
    estimate.InPersonSignatureImageBase64 = Convert.ToBase64String(image);
    estimate.InPersonSignatureContentType = contentType;
    estimate.InPersonSignatureSha256 = Convert.ToHexString(SHA256.HashData(image));
    estimate.InPersonSignatureFileName = fileName;
    estimate.InPersonSignatureAttachedAt = DateTime.UtcNow;
    await db.SaveChangesAsync();
    return Results.Ok(await LoadEstimateAsync(db, estimate.Id));
});

app.MapPost("/api/estimates/{id:int}/send", async (int id, WorkshopDbContext db, ISmsSender sms, IConfiguration config, IWebHostEnvironment env) =>
{
    var estimate = await db.RepairEstimates.Include(e => e.Lines).FirstOrDefaultAsync(e => e.Id == id);
    if (estimate is null) return Results.NotFound();
    if (!estimate.IsCurrent || (estimate.Status is EstimateStatus.Approved or EstimateStatus.Rejected))
        return Results.BadRequest(new { message = "برآوردی که مشتری درباره‌اش تصمیم گرفته دوباره ارسال نمی‌شود." });
    if (estimate.Lines.Count == 0) return Results.BadRequest(new { message = "ابتدا ردیف‌های هزینه را ثبت کنید." });
    var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
    estimate.PublicTokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    estimate.Status = EstimateStatus.Sent;
    estimate.SentAt = DateTime.UtcNow;
    estimate.ExpiresAt = DateTime.UtcNow.AddDays(7);
    estimate.RespondedAt = null;
    estimate.RespondedName = null;
    estimate.RespondedMobile = null;
    estimate.ResponseNote = null;
    estimate.SignaturePngBase64 = null;
    estimate.SignatureSha256 = null;
    estimate.SignatureConsent = null;
    estimate.SignatureIp = null;
    estimate.SignatureUserAgent = null;
    estimate.OtpCodeHash = null; estimate.OtpSalt = null; estimate.OtpExpiresAt = null;
    estimate.OtpSentAt = null; estimate.OtpWindowStartedAt = null; estimate.OtpSendCount = 0;
    estimate.OtpAttempts = 0; estimate.OtpVerifiedAt = null; estimate.OtpProofHash = null; estimate.OtpProofExpiresAt = null;
    await db.SaveChangesAsync();
    var customerMobile = await db.Receptions.AsNoTracking().Where(r => r.Id == estimate.ReceptionId)
        .Select(r => r.ReceivedByCustomer!.Mobile).FirstOrDefaultAsync();
    var baseUrl = config["PublicBaseUrl"]?.TrimEnd('/');
    var smsSent = false;
    string? smsMessage = null;
    if (!string.IsNullOrWhiteSpace(baseUrl) && !string.IsNullOrWhiteSpace(customerMobile))
    {
        try
        {
            var phone = KavenegarSmsSender.NormalizeIranianMobile(customerMobile);
            var link = $"{baseUrl}/estimate/{token}";
            var text = $"اتوپرو: برآورد تعمیر {estimate.ReceptionId} آماده است. برای مشاهده و تأیید امن: {link} (اعتبار ۷ روز)";
            var send = await SendSmsTextAndLogAsync(db, sms, phone, text, "لینک برآورد", estimate.ReceptionId, estimate.Id);
            smsSent = send.Sent; smsMessage = send.Error;
        }
        catch (InvalidOperationException ex) { smsMessage = ex.Message; }
    }
    else smsMessage = "نشانی عمومی وب در تنظیمات PublicBaseUrl تنظیم نشده؛ پیوند را دستی ارسال کنید.";
    var simulated = env.IsDevelopment() && string.Equals(config["Sms:Provider"], "Console", StringComparison.OrdinalIgnoreCase);
    return Results.Ok(new SendEstimateResult { Token = token, ExpiresAt = estimate.ExpiresAt.Value, SmsSent = smsSent,
        SmsSimulated = simulated, SmsMessage = smsMessage });
});

app.MapGet("/api/public/estimates/{token}", async (string token, WorkshopDbContext db) =>
{
    var estimate = await FindEstimateByTokenAsync(db, token);
    if (estimate is null || estimate.Status == EstimateStatus.Draft || estimate.Reception?.ReceivedByCustomer is null)
        return Results.NotFound();
    string masked;
    try { masked = ConsoleSmsSender.MaskPhone(KavenegarSmsSender.NormalizeIranianMobile(estimate.Reception.ReceivedByCustomer.Mobile)); }
    catch { masked = "شماره ثبت‌شده نامعتبر"; }
    var status = estimate.Status == EstimateStatus.Sent && estimate.ExpiresAt <= DateTime.UtcNow
        ? EstimateStatus.Expired : estimate.Status;
    var canRespond = estimate.IsCurrent && status == EstimateStatus.Sent && estimate.ExpiresAt > DateTime.UtcNow;
    return Results.Ok(new PublicEstimateGateDto { Status = status, MaskedMobile = masked, ExpiresAt = estimate.ExpiresAt, CanRespond = canRespond });
});

app.MapPost("/api/public/estimates/{token}/otp/send", async (string token, WorkshopDbContext db, ISmsSender sms, IConfiguration config, IWebHostEnvironment env, ILogger<Program> logger) =>
{
    var estimate = await FindEstimateByTokenAsync(db, token);
    if (estimate is null || estimate.Status == EstimateStatus.Draft || estimate.Reception?.ReceivedByCustomer is null)
        return Results.NotFound();
    var now = DateTime.UtcNow;
    if (estimate.OtpSentAt is not null && now - estimate.OtpSentAt.Value < TimeSpan.FromSeconds(Math.Clamp(config.GetValue("Otp:CooldownSeconds", 60), 30, 300)))
        return Results.BadRequest(new { message = "برای ارسال مجدد کد، کمی صبر کنید." });
    if (estimate.OtpWindowStartedAt is null || now - estimate.OtpWindowStartedAt.Value >= TimeSpan.FromHours(1))
    { estimate.OtpWindowStartedAt = now; estimate.OtpSendCount = 0; }
    if (estimate.OtpSendCount >= Math.Clamp(config.GetValue("Otp:MaxSendsPerHour", 3), 1, 5))
        return Results.BadRequest(new { message = "سقف ارسال کد برای این پیوند تمام شده است؛ یک ساعت دیگر یا با تعمیرگاه تماس بگیرید." });

    string receptor;
    try { receptor = KavenegarSmsSender.NormalizeIranianMobile(estimate.Reception.ReceivedByCustomer.Mobile); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { message = ex.Message }); }
    var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
    var salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    estimate.OtpSalt = salt;
    estimate.OtpCodeHash = HashOtp(code, salt);
    estimate.OtpExpiresAt = now.AddMinutes(Math.Clamp(config.GetValue("Otp:CodeLifetimeMinutes", 5), 2, 10));
    estimate.OtpSentAt = now;
    estimate.OtpAttempts = 0;
    estimate.OtpSendCount++;
    estimate.OtpProofHash = null;
    estimate.OtpProofExpiresAt = null;
    await db.SaveChangesAsync();

    string? providerMessageId;
    try { providerMessageId = await sms.SendOtpAsync(receptor, code); }
    catch (Exception ex)
    {
        logger.LogError("OTP delivery failed for estimate {EstimateId}; {ErrorType}", estimate.Id, ex.GetType().Name);
        db.SmsDeliveryLogs.Add(new SmsDeliveryLog { ReceptionId = estimate.ReceptionId, EstimateId = estimate.Id,
            MessageType = "کد تأیید OTP", MaskedPhone = ConsoleSmsSender.MaskPhone(receptor), Success = false,
            ErrorMessage = SafeSmsError(ex), AttemptedAt = DateTime.UtcNow });
        estimate.OtpCodeHash = null; estimate.OtpSalt = null; estimate.OtpExpiresAt = null;
        await db.SaveChangesAsync();
        return Results.Json(new { message = "ارسال پیامک ناموفق بود؛ تنظیمات پنل پیامک را بررسی کنید یا بعداً تلاش کنید." }, statusCode: StatusCodes.Status502BadGateway);
    }
    var maskedMobile = ConsoleSmsSender.MaskPhone(receptor);
    db.SmsDeliveryLogs.Add(new SmsDeliveryLog { ReceptionId = estimate.ReceptionId, EstimateId = estimate.Id,
        MessageType = "کد تأیید OTP", MaskedPhone = maskedMobile, Success = true,
        ProviderMessageId = providerMessageId, AttemptedAt = DateTime.UtcNow });
    await db.SaveChangesAsync();
    return Results.Ok(new SendEstimateOtpResult { MaskedMobile = maskedMobile, DebugCode = env.IsDevelopment() ? code : null });
});

app.MapPost("/api/public/estimates/{token}/otp/verify", async (string token, VerifyEstimateOtpRequest req, WorkshopDbContext db, IConfiguration config) =>
{
    var estimate = await FindEstimateByTokenAsync(db, token);
    if (estimate is null || estimate.Status == EstimateStatus.Draft) return Results.NotFound();
    if (estimate.OtpCodeHash is null || estimate.OtpSalt is null || estimate.OtpExpiresAt <= DateTime.UtcNow)
        return Results.BadRequest(new { message = "کد منقضی شده یا درخواست کد نداده‌اید؛ کد تازه بگیرید." });
    if (estimate.OtpAttempts >= Math.Clamp(config.GetValue("Otp:MaxAttempts", 5), 3, 8))
        return Results.BadRequest(new { message = "تعداد تلاش ناموفق بیش از حد مجاز است؛ کد تازه بگیرید." });
    var code = new string(IranianPlate.NormalizeDigits(req.Code ?? "").Where(char.IsAsciiDigit).ToArray());
    var suppliedHash = HashOtp(code, estimate.OtpSalt);
    var expectedBytes = Convert.FromHexString(estimate.OtpCodeHash);
    var suppliedBytes = Convert.FromHexString(suppliedHash);
    if (code.Length != 6 || !CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes))
    {
        estimate.OtpAttempts++;
        if (estimate.OtpAttempts >= Math.Clamp(config.GetValue("Otp:MaxAttempts", 5), 3, 8))
        { estimate.OtpCodeHash = null; estimate.OtpSalt = null; estimate.OtpExpiresAt = null; }
        await db.SaveChangesAsync();
        return Results.BadRequest(new { message = "کد تأیید نادرست است." });
    }
    var proof = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
    estimate.OtpProofHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(proof)));
    estimate.OtpProofExpiresAt = DateTime.UtcNow.AddMinutes(Math.Clamp(config.GetValue("Otp:ProofLifetimeMinutes", 15), 5, 30));
    estimate.OtpVerifiedAt = DateTime.UtcNow;
    estimate.OtpCodeHash = null; estimate.OtpSalt = null; estimate.OtpExpiresAt = null;
    await db.SaveChangesAsync();
    var verifiedMobile = KavenegarSmsSender.NormalizeIranianMobile(estimate.Reception?.ReceivedByCustomer?.Mobile ?? "");
    return Results.Ok(new VerifyEstimateOtpResult { VerificationToken = proof, VerifiedMobile = verifiedMobile, Estimate = await LoadPublicEstimateAsync(db, estimate) });
});

app.MapPost("/api/public/estimates/{token}/response", async (string token, EstimateCustomerResponse req, HttpContext context, WorkshopDbContext db, ISmsSender sms) =>
{
    var estimate = await FindEstimateByTokenAsync(db, token);
    if (estimate is null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(req.VerificationToken) || estimate.OtpProofHash is null || estimate.OtpProofExpiresAt <= DateTime.UtcNow)
        return Results.Unauthorized();
    var suppliedProofHash = SHA256.HashData(Encoding.UTF8.GetBytes(req.VerificationToken));
    var expectedProofHash = Convert.FromHexString(estimate.OtpProofHash);
    if (!CryptographicOperations.FixedTimeEquals(expectedProofHash, suppliedProofHash)) return Results.Unauthorized();
    if (!estimate.IsCurrent || estimate.Status != EstimateStatus.Sent)
        return Results.BadRequest(new { message = "این نسخه دیگر برای ثبت پاسخ فعال نیست." });
    if (estimate.ExpiresAt <= DateTime.UtcNow)
    {
        estimate.Status = EstimateStatus.Expired;
        await db.SaveChangesAsync();
        return Results.BadRequest(new { message = "مهلت این برآورد پایان یافته است؛ از تعمیرگاه لینک تازه بگیرید." });
    }
    if (string.IsNullOrWhiteSpace(req.FullName) || req.FullName.Trim().Length > 120 || string.IsNullOrWhiteSpace(req.Mobile) || req.Mobile.Trim().Length > 30)
        return Results.BadRequest(new { message = "نام و شماره تماس معتبر لازم است." });
    if (!req.Approved && string.IsNullOrWhiteSpace(req.Note))
        return Results.BadRequest(new { message = "برای رد برآورد، لطفاً دلیل را بنویسید." });
    string verifiedMobile;
    try
    {
        verifiedMobile = KavenegarSmsSender.NormalizeIranianMobile(req.Mobile);
        var registeredMobile = KavenegarSmsSender.NormalizeIranianMobile(estimate.Reception?.ReceivedByCustomer?.Mobile ?? "");
        if (!string.Equals(verifiedMobile, registeredMobile, StringComparison.Ordinal))
            return Results.BadRequest(new { message = "شمارهٔ واردشده با شماره‌ای که کد تأیید به آن ارسال شد مطابقت ندارد." });
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { message = ex.Message }); }

    string? signatureBase64 = null;
    string? signatureHash = null;
    if (req.Approved)
    {
        if (!req.ConsentAccepted) return Results.BadRequest(new { message = "برای تأیید، پذیرش متن رضایت و شرایط لازم است." });
        const string prefix = "data:image/png;base64,";
        if (string.IsNullOrWhiteSpace(req.SignatureDataUrl) || !req.SignatureDataUrl.StartsWith(prefix, StringComparison.Ordinal) || req.SignatureDataUrl.Length > 600_000)
            return Results.BadRequest(new { message = "امضای الکترونیکی معتبر ثبت نشده یا اندازه آن بیش از حد مجاز است." });
        try
        {
            var png = Convert.FromBase64String(req.SignatureDataUrl[prefix.Length..]);
            var pngHeader = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (png.Length < 100 || png.Length > 450_000 || !png.Take(8).SequenceEqual(pngHeader))
                return Results.BadRequest(new { message = "تصویر امضا معتبر نیست." });
            signatureBase64 = Convert.ToBase64String(png);
            signatureHash = Convert.ToHexString(SHA256.HashData(png));
        }
        catch (FormatException) { return Results.BadRequest(new { message = "تصویر امضا معتبر نیست." }); }
    }

    estimate.Status = req.Approved ? EstimateStatus.Approved : EstimateStatus.Rejected;
    estimate.RespondedAt = DateTime.UtcNow;
    estimate.RespondedName = req.FullName.Trim();
    estimate.RespondedMobile = verifiedMobile;
    estimate.ResponseNote = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim()[..Math.Min(1000, req.Note.Trim().Length)];
    estimate.SignaturePngBase64 = signatureBase64;
    estimate.SignatureSha256 = signatureHash;
    estimate.SignatureConsent = req.Approved ? "اینجانب برآورد هزینه و شرح خدمات را مطالعه و تأیید می‌کنم و اجازه شروع تعمیرات مندرج در این برآورد را می‌دهم." : null;
    estimate.SignatureIp = context.Connection.RemoteIpAddress?.ToString();
    var userAgent = context.Request.Headers["User-Agent"].ToString();
    estimate.SignatureUserAgent = userAgent[..Math.Min(500, userAgent.Length)];
    estimate.OtpProofHash = null; estimate.OtpProofExpiresAt = null;
    await db.SaveChangesAsync();
    var confirmation = req.Approved
        ? $"اتوپرو: تأیید برآورد شما برای پذیرش {estimate.ReceptionId} ثبت شد."
        : $"اتوپرو: رد برآورد شما برای پذیرش {estimate.ReceptionId} ثبت شد. تعمیرگاه برای هماهنگی با شما تماس می‌گیرد.";
    await SendSmsTextAndLogAsync(db, sms, verifiedMobile, confirmation, "تأیید/رد برآورد", estimate.ReceptionId, estimate.Id);
    return Results.Ok(await LoadPublicEstimateAsync(db, estimate));
});

// ساخت فاکتور از خدمات انجام‌شده + قطعات مصرف‌شده (قیمت قفل‌شده هنگام تحویل)
app.MapPost("/api/receptions/{id:int}/invoice", async (int id, CreateInvoiceRequest req, WorkshopDbContext db) =>
{
    var reception = await db.Receptions.Include(r => r.Invoice).FirstOrDefaultAsync(r => r.Id == id);
    if (reception is null) return Results.NotFound();
    if (reception.Status != ReceptionStatus.ReadyForDelivery)
        return Results.BadRequest(new { message = "فاکتور فقط برای خودروی «آماده تحویل» (بعد از تأیید QC) صادر می‌شود." });
    if (await HasPendingStationChecklistQcAsync(db, id))
        return Results.BadRequest(new { message = "تا تأیید QC چک‌لیست همهٔ ایستگاه‌ها، فاکتور صادر نمی‌شود." });
    if (reception.Invoice is not null)
        return Results.BadRequest(new { message = "برای این پذیرش قبلا فاکتور صادر شده است." });
    if (req.Discount < 0 || req.TaxPercent < 0)
        return Results.BadRequest(new { message = "تخفیف و مالیات نمی‌توانند منفی باشند." });

    var invoice = new Invoice
    {
        ReceptionId = id, Discount = req.Discount, TaxPercent = req.TaxPercent,
        InvoiceNumber = $"INV-{DateTime.UtcNow:yyyy}-{(await db.Invoices.CountAsync()) + 1:D4}"
    };

    // فقط ایستگاه‌های «انجام‌شده» و قطعات حواله‌شده و مصرف‌شدهٔ همان ایستگاه‌ها وارد فاکتور می‌شوند.
    var services = await db.ServiceRecords.AsNoTracking()
        .Include(s => s.WorkOrder!).ThenInclude(o => o.WorkStation)
        .Where(s => s.WorkOrder!.ReceptionId == id && s.WorkOrder!.Status == WorkOrderStatus.Done)
        .OrderBy(s => s.PerformedAt).ToListAsync();
    foreach (var s in services)
        invoice.Lines.Add(new InvoiceLine
        {
            LineType = InvoiceLineType.Service, Title = $"{s.ServiceTitle} ({s.WorkOrder?.WorkStation?.Name})",
            Quantity = 1, UnitPrice = s.LaborCost, ServiceRecordId = s.Id
        });

    var consumedParts = await db.PartRequests.AsNoTracking().Include(pr => pr.Part)
        .Where(pr => pr.WorkOrder!.ReceptionId == id && pr.WorkOrder!.Status == WorkOrderStatus.Done
            && pr.Status == PartRequestStatus.Delivered && pr.ConsumedQuantity > 0)
        .ToListAsync();
    foreach (var pr in consumedParts)
        invoice.Lines.Add(new InvoiceLine
        {
            LineType = InvoiceLineType.Part, Title = pr.Part?.Name ?? "قطعه",
            Quantity = pr.ConsumedQuantity, UnitPrice = pr.UnitPrice, PartRequestId = pr.Id
        });

    if (invoice.Lines.Count == 0)
        return Results.BadRequest(new { message = "هیچ خدمت یا قطعه مصرف‌شده‌ای برای صدور فاکتور وجود ندارد." });
    if (req.Discount > invoice.Lines.Sum(l => l.Quantity * l.UnitPrice))
        return Results.BadRequest(new { message = "تخفیف نمی‌تواند از جمع فاکتور بیشتر باشد." });

    db.Invoices.Add(invoice);
    await db.SaveChangesAsync();
    return Results.Created($"/api/invoices/{invoice.Id}", await LoadInvoiceAsync(db, invoice.Id));
});

app.MapGet("/api/receptions/{id:int}/invoice", async (int id, WorkshopDbContext db) =>
{
    var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.ReceptionId == id);
    return invoice is null ? Results.NotFound() : Results.Ok(await LoadInvoiceAsync(db, invoice.Id));
});

app.MapGet("/api/invoices", async (WorkshopDbContext db) =>
{
    var ids = await db.Invoices.AsNoTracking().OrderByDescending(i => i.IssuedAt).Select(i => i.Id).Take(200).ToListAsync();
    var result = new List<InvoiceDto>();
    foreach (var invId in ids) result.Add(await LoadInvoiceAsync(db, invId));
    return Results.Ok(result);
});

app.MapGet("/api/invoices/{id:int}", async (int id, WorkshopDbContext db) =>
    await db.Invoices.AnyAsync(i => i.Id == id)
        ? Results.Ok(await LoadInvoiceAsync(db, id)) : Results.NotFound());

// صورت‌کار چاپی فاکتور: گروه‌بندی بر اساس ایستگاه + شمارهٔ حوالهٔ هر قطعه
app.MapGet("/api/invoices/{id:int}/statement", async (int id, WorkshopDbContext db, IConfiguration config) =>
{
    var statement = await BuildInvoiceStatementAsync(db, config, id);
    return statement is null ? Results.NotFound() : Results.Ok(statement);
});

app.MapPut("/api/invoices/{id:int}/payment", async (int id, WorkshopDbContext db) =>
{
    var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id);
    if (invoice is null) return Results.NotFound();
    invoice.IsPaid = true;
    await db.SaveChangesAsync();
    return Results.Ok(await LoadInvoiceAsync(db, id));
});

// تحویل نهایی: نیازمند فاکتور صادرشده؛ زمان خروج ثبت و پرونده بسته می‌شود
app.MapPost("/api/receptions/{id:int}/deliver", async (int id, WorkshopDbContext db, ISmsSender sms) =>
{
    var reception = await db.Receptions.Include(r => r.ReceivedByCustomer).FirstOrDefaultAsync(r => r.Id == id);
    if (reception is null) return Results.NotFound();
    if (reception.Status != ReceptionStatus.ReadyForDelivery)
        return Results.BadRequest(new { message = "خودرو هنوز «آماده تحویل» نیست." });
    if (await HasPendingStationChecklistQcAsync(db, id))
        return Results.BadRequest(new { message = "تا تأیید QC چک‌لیست همهٔ ایستگاه‌ها، تحویل خودرو ممکن نیست." });
    var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.ReceptionId == id);
    if (invoice is null)
        return Results.BadRequest(new { message = "قبل از تحویل باید فاکتور صادر شود." });
    if (!invoice.IsPaid)
        return Results.BadRequest(new { message = "تسویهٔ کامل فاکتور پیش‌شرط تحویل خودرو است." });
    reception.Status = ReceptionStatus.Delivered;
    reception.ExitAt = DateTime.UtcNow;
    await db.SaveChangesAsync();
    if (reception.ReceivedByCustomer is not null)
    {
        try
        {
            var phone = KavenegarSmsSender.NormalizeIranianMobile(reception.ReceivedByCustomer.Mobile);
            await SendSmsTextAndLogAsync(db, sms, phone,
                $"اتوپرو: خودروی شما تحویل شد. با تشکر از اعتمادتان؛ شماره پذیرش {reception.ReceptionNumber}.",
                "تحویل خودرو", id, null);
        }
        catch (InvalidOperationException) { }
    }
    return Results.Ok(new { reception.Id, reception.Status, reception.ExitAt });
});

// ---------------- کاربران و ورود (فاز ۲) ----------------
app.MapPost("/api/auth/login", async (LoginRequest req, WorkshopDbContext db) =>
{
    var user = await db.AppUsers.FirstOrDefaultAsync(u => u.Username == req.Username.Trim());
    if (user is null || !user.IsActive || !Passwords.Verify(req.Password, user.PasswordHash))
        return Results.BadRequest(new { message = "نام کاربری یا رمز عبور نادرست است." });
    user.LastLoginAt = DateTime.UtcNow;
    await db.SaveChangesAsync();
    return Results.Ok(ToUser(user));
});

app.MapGet("/api/users", async (WorkshopDbContext db) =>
    Results.Ok((await db.AppUsers.AsNoTracking().OrderBy(u => u.Id).ToListAsync()).Select(ToUser).ToList()));

app.MapPost("/api/users", async (CreateUserRequest req, WorkshopDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.FullName))
        return Results.BadRequest(new { message = "نام کاربری و نام کامل الزامی است." });
    if (req.Password.Length < 6) return Results.BadRequest(new { message = "رمز عبور باید حداقل ۶ نویسه باشد." });
    if (await db.AppUsers.AnyAsync(u => u.Username == req.Username.Trim()))
        return Results.BadRequest(new { message = "این نام کاربری قبلا گرفته شده است." });
    var user = new AppUser
    {
        Username = req.Username.Trim(), FullName = req.FullName.Trim(), Role = req.Role,
        PasswordHash = Passwords.Hash(req.Password)
    };
    db.AppUsers.Add(user);
    await db.SaveChangesAsync();
    return Results.Created($"/api/users/{user.Id}", ToUser(user));
});

app.MapPut("/api/users/{id:int}/set-active", async (int id, SetActiveRequest req, WorkshopDbContext db) =>
{
    var user = await db.AppUsers.FirstOrDefaultAsync(u => u.Id == id);
    if (user is null) return Results.NotFound();
    if (!req.IsActive && user.Role == UserRole.Admin
        && await db.AppUsers.CountAsync(u => u.Role == UserRole.Admin && u.IsActive) <= 1)
        return Results.BadRequest(new { message = "آخرین مدیر سیستم را نمی‌توان غیرفعال کرد." });
    user.IsActive = req.IsActive;
    await db.SaveChangesAsync();
    return Results.Ok(ToUser(user));
});

app.MapPost("/api/users/{id:int}/reset-password", async (int id, ResetPasswordRequest req, WorkshopDbContext db) =>
{
    var user = await db.AppUsers.FirstOrDefaultAsync(u => u.Id == id);
    if (user is null) return Results.NotFound();
    if (req.NewPassword.Length < 6) return Results.BadRequest(new { message = "رمز عبور باید حداقل ۶ نویسه باشد." });
    user.PasswordHash = Passwords.Hash(req.NewPassword);
    await db.SaveChangesAsync();
    return Results.Ok(ToUser(user));
});

// ---------------- تعاریف داینامیک: اقلام همراه، ایستگاه‌ها، تکنسین‌ها ----------------
app.MapGet("/api/settings/accompanying-items", async (WorkshopDbContext db) =>
    Results.Ok(await db.AccompanyingItems.AsNoTracking().OrderBy(i => i.SortOrder)
        .Select(i => new NamedDefDto { Id = i.Id, Name = i.Name, IsActive = i.IsActive, SortOrder = i.SortOrder }).ToListAsync()));

app.MapPost("/api/settings/accompanying-items", async (NamedDefInput req, WorkshopDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(req.Name)) return Results.BadRequest(new { message = "نام قلم الزامی است." });
    var item = new AccompanyingItemDef { Name = req.Name.Trim(), SortOrder = await db.AccompanyingItems.CountAsync() };
    db.AccompanyingItems.Add(item); await db.SaveChangesAsync();
    return Results.Created($"/api/settings/accompanying-items/{item.Id}",
        new NamedDefDto { Id = item.Id, Name = item.Name, IsActive = item.IsActive, SortOrder = item.SortOrder });
});

app.MapPut("/api/settings/accompanying-items/{id:int}/toggle", async (int id, WorkshopDbContext db) =>
{
    var item = await db.AccompanyingItems.FirstOrDefaultAsync(i => i.Id == id);
    if (item is null) return Results.NotFound();
    item.IsActive = !item.IsActive; await db.SaveChangesAsync();
    return Results.Ok(new NamedDefDto { Id = item.Id, Name = item.Name, IsActive = item.IsActive, SortOrder = item.SortOrder });
});

app.MapPost("/api/workstations", async (WorkStationInput req, WorkshopDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(req.Name)) return Results.BadRequest(new { message = "نام ایستگاه الزامی است." });
    var s = new WorkStation { Name = req.Name.Trim(), Description = req.Description };
    db.WorkStations.Add(s); await db.SaveChangesAsync();
    return Results.Created($"/api/workstations/{s.Id}", new { s.Id });
});

app.MapPut("/api/workstations/{id:int}", async (int id, WorkStationInput req, WorkshopDbContext db) =>
{
    var s = await db.WorkStations.FirstOrDefaultAsync(x => x.Id == id);
    if (s is null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(req.Name)) return Results.BadRequest(new { message = "نام ایستگاه الزامی است." });
    s.Name = req.Name.Trim(); s.Description = req.Description; await db.SaveChangesAsync();
    return Results.Ok(new { s.Id, s.Name });
});

app.MapPut("/api/workstations/{id:int}/toggle", async (int id, WorkshopDbContext db) =>
{
    var s = await db.WorkStations.FirstOrDefaultAsync(x => x.Id == id);
    if (s is null) return Results.NotFound();
    s.IsActive = !s.IsActive; await db.SaveChangesAsync();
    return Results.Ok(new { s.Id, s.IsActive });
});

static TechnicianDto ToTechnician(Technician x) => new()
{
    Id = x.Id, FullName = x.FullName, Mobile = x.Mobile, PhotoFileName = x.PhotoFileName,
    WorkStationId = x.WorkStationId, WorkStationName = x.WorkStation?.Name ?? "",
    Username = x.Username, IsActive = x.IsActive
};

app.MapGet("/api/technicians", async (int? stationId, WorkshopDbContext db) =>
{
    var q = db.Technicians.AsNoTracking().Include(x => x.WorkStation).AsQueryable();
    if (stationId is not null) q = q.Where(x => x.WorkStationId == stationId);
    var list = await q.OrderBy(x => x.WorkStationId).ThenBy(x => x.FullName).ToListAsync();
    return Results.Ok(list.Select(ToTechnician).ToList());
});

app.MapPost("/api/technicians", async (TechnicianInput req, WorkshopDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(req.FullName)) return Results.BadRequest(new { message = "نام تکنسین الزامی است." });
    if (!await db.WorkStations.AnyAsync(s => s.Id == req.WorkStationId)) return Results.BadRequest(new { message = "ایستگاه انتخاب نشده است." });
    var tech = new Technician { FullName = req.FullName.Trim(), Mobile = req.Mobile, PhotoFileName = req.PhotoFileName, WorkStationId = req.WorkStationId, Username = req.Username };
    db.Technicians.Add(tech); await db.SaveChangesAsync();
    tech.WorkStation = await db.WorkStations.FindAsync(req.WorkStationId);
    return Results.Created($"/api/technicians/{tech.Id}", ToTechnician(tech));
});

app.MapPut("/api/technicians/{id:int}", async (int id, TechnicianInput req, WorkshopDbContext db) =>
{
    var tech = await db.Technicians.FirstOrDefaultAsync(x => x.Id == id);
    if (tech is null) return Results.NotFound();
    tech.FullName = req.FullName.Trim(); tech.Mobile = req.Mobile; tech.PhotoFileName = req.PhotoFileName;
    tech.WorkStationId = req.WorkStationId; tech.Username = req.Username;
    await db.SaveChangesAsync();
    tech.WorkStation = await db.WorkStations.FindAsync(req.WorkStationId);
    return Results.Ok(ToTechnician(tech));
});

app.MapPut("/api/technicians/{id:int}/toggle", async (int id, WorkshopDbContext db) =>
{
    var tech = await db.Technicians.FirstOrDefaultAsync(x => x.Id == id);
    if (tech is null) return Results.NotFound();
    tech.IsActive = !tech.IsActive; await db.SaveChangesAsync();
    return Results.Ok(new { tech.Id, tech.IsActive });
});

// آپلود عکس عمومی (مثلا عکس تکنسین)
app.MapPost("/api/uploads/image", async (HttpRequest request) =>
{
    if (!request.HasFormContentType) return Results.BadRequest(new { message = "فایل ارسال نشده است." });
    var form = await request.ReadFormAsync();
    var file = form.Files.FirstOrDefault();
    if (file is null || file.Length == 0) return Results.BadRequest(new { message = "فایل خالی است." });
    if (file.Length > 5 * 1024 * 1024) return Results.BadRequest(new { message = "حجم عکس باید کمتر از ۵ مگابایت باشد." });
    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp") || !file.ContentType.StartsWith("image/"))
        return Results.BadRequest(new { message = "فقط فایل تصویری مجاز است." });
    var stored = $"{Guid.NewGuid():N}{ext}";
    await using (var stream = System.IO.File.Create(Path.Combine(imagesRoot, stored))) await file.CopyToAsync(stream);
    return Results.Ok(new { url = $"/uploads/images/{stored}", fileName = stored });
});

// ---------------- کسری قطعه و فرایند خرید ----------------
static ShortageDto ToShortage(PartShortageCase c) => new()
{
    Id = c.Id, PartRequestId = c.PartRequestId, ReceptionId = c.ReceptionId,
    ReceptionNumber = c.Reception?.ReceptionNumber ?? "",
    PlateNumber = c.Reception?.Vehicle?.PlateNumber ?? "",
    VehicleTitle = c.Reception?.Vehicle is null ? "" : $"{c.Reception.Vehicle.Brand} {c.Reception.Vehicle.Model}".Trim(),
    OwnerName = c.Reception?.ReceivedByCustomer?.FullName ?? "",
    OwnerMobile = c.Reception?.ReceivedByCustomer?.Mobile ?? "",
    WorkStationName = c.PartRequest?.WorkOrder?.WorkStation?.Name ?? "",
    PartId = c.PartId, PartName = c.Part?.Name ?? "", PartCode = c.Part?.Code ?? "",
    MissingQuantity = c.MissingQuantity, CurrentStock = c.Part?.StockQuantity ?? 0,
    Decision = c.Decision, DecisionNote = c.DecisionNote, Status = c.Status,
    SupplierName = c.SupplierName, ExpectedArrivalDate = c.ExpectedArrivalDate,
    PurchasedQuantity = c.PurchasedQuantity, ReceivedQuantity = c.ReceivedQuantity,
    CreatedAt = c.CreatedAt, ArrivedAt = c.ArrivedAt, CustomerNotifiedAt = c.CustomerNotifiedAt,
    PurchaseOrderedAt = c.PurchaseOrderedAt, DeclinedAt = c.DeclinedAt, DeclineNote = c.DeclineNote,
    SmsPhone = c.SmsPhone, SmsText = c.SmsText
};

static async Task<PartShortageCase?> LoadShortageAsync(WorkshopDbContext db, int id) =>
    await db.PartShortages.Include(c => c.Part).Include(c => c.Reception!).ThenInclude(r => r.Vehicle)
        .Include(c => c.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .Include(c => c.PartRequest!).ThenInclude(pr => pr.WorkOrder!).ThenInclude(o => o.WorkStation)
        .FirstOrDefaultAsync(c => c.Id == id);

static async Task NotifyAsync(WorkshopDbContext db, string title, string message, string role, int shortageId)
{
    db.AppNotifications.Add(new AppNotification
    { Title = title, Message = message, ForRole = role, RelatedType = "Shortage", RelatedId = shortageId });
    await Task.CompletedTask;
}

app.MapGet("/api/shortages", async (ShortageStatus? status, string? q, WorkshopDbContext db) =>
{
    var query = db.PartShortages.AsNoTracking().Include(c => c.Part).Include(c => c.Reception!).ThenInclude(r => r.Vehicle)
        .Include(c => c.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .Include(c => c.PartRequest!).ThenInclude(pr => pr.WorkOrder!).ThenInclude(o => o.WorkStation)
        .AsQueryable();
    if (status is not null) query = query.Where(c => c.Status == status);
    if (!string.IsNullOrWhiteSpace(q))
        query = query.Where(c => c.Part!.Name.Contains(q) || c.Reception!.Vehicle!.PlateNumber.Contains(q));
    var list = await query.OrderByDescending(c => c.CreatedAt).Take(200).ToListAsync();
    return Results.Ok(list.Select(ToShortage).ToList());
});

// ساخت پرونده کسری از روی یک درخواست قطعه (وقتی انبار موجودی کافی ندارد)
app.MapPost("/api/partrequests/{id:int}/shortage", async (int id, CreateShortageInput req, WorkshopDbContext db) =>
{
    var pr = await db.PartRequests.Include(x => x.Part).Include(x => x.WorkOrder)
        .FirstOrDefaultAsync(x => x.Id == id);
    if (pr is null) return Results.NotFound();
    if (pr.Status is PartRequestStatus.Delivered or PartRequestStatus.Rejected or PartRequestStatus.Cancelled)
        return Results.BadRequest(new { message = "برای این درخواست دیگر پرونده کسری ساخته نمی‌شود." });
    if (await db.PartShortages.AnyAsync(c => c.PartRequestId == id && c.Status != ShortageStatus.Resolved && c.Status != ShortageStatus.Cancelled))
        return Results.BadRequest(new { message = "برای این درخواست قبلا پرونده کسری باز است." });
    var missing = req.MissingQuantity ?? Math.Max(1, pr.Quantity - (pr.Part?.StockQuantity ?? 0));
    var shortage = new PartShortageCase
    {
        PartRequestId = id, ReceptionId = pr.WorkOrder!.ReceptionId, WorkOrderId = pr.WorkOrderId,
        PartId = pr.PartId, MissingQuantity = Math.Max(1, missing)
    };
    db.PartShortages.Add(shortage);
    await NotifyAsync(db, "پرونده کسری قطعه ساخته شد", $"قطعه {pr.Part?.Name} برای پذیرش نیاز به خرید دارد.", "WarehouseKeeper", 0);
    await db.SaveChangesAsync();
    return Results.Created($"/api/shortages/{shortage.Id}", ToShortage((await LoadShortageAsync(db, shortage.Id))!));
});

// تصمیم مشتری: ماندن خودرو در مجموعه یا ترخیص موقت
app.MapPut("/api/shortages/{id:int}/decision", async (int id, ShortageDecisionInput req, WorkshopDbContext db) =>
{
    var shortage = await db.PartShortages.Include(c => c.Reception).FirstOrDefaultAsync(c => c.Id == id);
    if (shortage is null) return Results.NotFound();
    if (req.Decision == ShortageDecision.PendingCustomer)
        return Results.BadRequest(new { message = "تصمیم مشتری باید مشخص شود: ماندن خودرو یا ترخیص موقت." });
    shortage.Decision = req.Decision; shortage.DecisionNote = req.Note;
    shortage.CustomerContactedAt = DateTime.UtcNow;
    shortage.Status = shortage.PurchasedQuantity > 0 ? ShortageStatus.WaitingPurchase : ShortageStatus.AwaitingCustomerDecision;
    if (shortage.Reception is not null)
    {
        if (req.Decision == ShortageDecision.StayInWorkshop) shortage.Reception.Status = ReceptionStatus.WaitingForPart;
        else { shortage.Reception.Status = ReceptionStatus.ReleasedPendingPart; shortage.Reception.ExitAt ??= DateTime.UtcNow; }
    }
    await NotifyAsync(db, "تصمیم مشتری برای کسری قطعه ثبت شد",
        req.Decision == ShortageDecision.StayInWorkshop ? "خودرو در مجموعه می‌ماند تا قطعه برسد." : "خودرو موقت ترخیص شد؛ بعد از رسیدن قطعه با مشتری تماس بگیرید.",
        "Receptionist", id);
    await db.SaveChangesAsync();
    return Results.Ok(ToShortage((await LoadShortageAsync(db, id))!));
});

// ثبت سفارش خرید
app.MapPut("/api/shortages/{id:int}/order", async (int id, ShortageOrderInput req, WorkshopDbContext db) =>
{
    var shortage = await db.PartShortages.FirstOrDefaultAsync(c => c.Id == id);
    if (shortage is null) return Results.NotFound();
    shortage.SupplierName = req.SupplierName; shortage.ExpectedArrivalDate = req.ExpectedArrivalDate;
    shortage.PurchasedQuantity = Math.Max(shortage.MissingQuantity, req.Quantity);
    shortage.PurchaseOrderedAt = DateTime.UtcNow;
    if (shortage.Status == ShortageStatus.AwaitingCustomerDecision && shortage.Decision != ShortageDecision.PendingCustomer)
        shortage.Status = ShortageStatus.WaitingPurchase;
    else if (shortage.Decision != ShortageDecision.PendingCustomer) shortage.Status = ShortageStatus.WaitingPurchase;
    // سفارش ثبت شد -> بازرگانی باید آن را در فهرست درخواست‌های خود ببیند
    var ordered = await LoadShortageAsync(db, id);
    await NotifyAsync(db, "سفارش خرید جدید برای بازرگانی",
        $"درخواست #{shortage.PartRequestId} · کالا {ordered?.Part?.Name} ({ordered?.Part?.Code}) · تعداد {shortage.PurchasedQuantity}" +
        (string.IsNullOrWhiteSpace(shortage.SupplierName) ? " · تأمین‌کننده تعیین نشده" : $" · تأمین‌کننده {shortage.SupplierName}"), "Purchasing", id);
    await db.SaveChangesAsync();
    return Results.Ok(ToShortage((await LoadShortageAsync(db, id))!));
});

// انصراف مشتری: خرید لغو می‌شود، درخواست قطعه بسته می‌شود و پرونده از فهرست فعال بازرگانی خارج می‌گردد
app.MapPut("/api/shortages/{id:int}/customer-decline", async (int id, ShortageDeclineInput req, WorkshopDbContext db) =>
{
    var shortage = await db.PartShortages.Include(c => c.Part).Include(c => c.PartRequest)
        .Include(c => c.Reception).FirstOrDefaultAsync(c => c.Id == id);
    if (shortage is null) return Results.NotFound();
    if (shortage.Status is ShortageStatus.CustomerDeclined)
        return Results.BadRequest(new { message = "این پرونده قبلا با انصراف مشتری بسته شده است." });
    if (shortage.Status is ShortageStatus.PartArrived or ShortageStatus.CustomerNotified)
        return Results.BadRequest(new { message = "قطعه رسیده است؛ امکان ثبت انصراف نیست. کالا را مرجوع یا پرونده را ببندید." });
    if (shortage.Status is ShortageStatus.Resolved or ShortageStatus.Cancelled)
        return Results.BadRequest(new { message = "این پرونده بسته شده است." });

    shortage.Decision = ShortageDecision.CustomerDeclined;
    shortage.DecisionNote = string.IsNullOrWhiteSpace(req.Note) ? shortage.DecisionNote : req.Note.Trim();
    shortage.DeclineNote = shortage.DecisionNote;
    shortage.DeclinedAt = DateTime.UtcNow;
    shortage.CustomerContactedAt ??= DateTime.UtcNow;
    shortage.Status = ShortageStatus.CustomerDeclined;
    shortage.ResolvedAt = DateTime.UtcNow;

    if (shortage.PartRequest is not null)
    {
        shortage.PartRequest.Status = PartRequestStatus.Cancelled;
        shortage.PartRequest.WarehouseNote = string.IsNullOrWhiteSpace(req.Note)
            ? "مشتری منصرف شد؛ خرید و تأمین لغو گردید."
            : $"مشتری منصرف شد؛ خرید و تأمین لغو گردید. علت: {req.Note!.Trim()}";
        shortage.PartRequest.DecidedAt ??= DateTime.UtcNow;
    }
    if (shortage.Reception is not null)
    {
        if (shortage.Reception.Status == ReceptionStatus.WaitingForPart)
            shortage.Reception.Status = ReceptionStatus.InProgress; // خودرو از صف انتظار قطعه خارج می‌شود
    }

    var plate = (await db.Receptions.Include(r => r.Vehicle).Where(r => r.Id == shortage.ReceptionId)
        .Select(r => r.Vehicle!.PlateNumber).FirstOrDefaultAsync()) ?? "";
    var partTitle = shortage.Part?.Name ?? "";
    await NotifyAsync(db, "مشتری از خرید کسری منصرف شد",
        $"کالا {partTitle} برای خودرو {plate} (درخواست #{shortage.PartRequestId}) لغو شد؛ سفارش را از فهرست خرید حذف کنید.", "Purchasing", id);
    await NotifyAsync(db, "انصراف مشتری از کسری قطعه",
        $"کالا {partTitle} برای خودرو {plate} لغو شد؛ درخواست قطعه بسته شد.", "WarehouseKeeper", id);
    await NotifyAsync(db, "انصراف مشتری از کسری قطعه",
        $"مشتری خودرو {plate} از خرید قطعه منصرف شد؛ برنامهٔ تحویل/تعمیر را به‌روز کنید.", "Receptionist", id);
    await db.SaveChangesAsync();
    return Results.Ok(ToShortage((await LoadShortageAsync(db, id))!));
});

// فهرست درخواست‌های خرید برای بازرگانی (فقط سفارش‌های ثبت‌شده و باز)
app.MapGet("/api/purchasing/requests", async (bool? includeClosed, string? q, WorkshopDbContext db) =>
{
    var query = db.PartShortages.AsNoTracking().Include(c => c.Part).Include(c => c.Reception!).ThenInclude(r => r.Vehicle)
        .Include(c => c.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .Include(c => c.PartRequest!).ThenInclude(pr => pr.WorkOrder!).ThenInclude(o => o.WorkStation)
        .Where(c => c.PurchaseOrderedAt != null).AsQueryable();
    if (includeClosed != true)
        query = query.Where(c => c.Status != ShortageStatus.Resolved && c.Status != ShortageStatus.Cancelled
            && c.Status != ShortageStatus.CustomerDeclined);
    if (!string.IsNullOrWhiteSpace(q))
        query = query.Where(c => c.Part!.Name.Contains(q) || c.Part!.Code.Contains(q)
            || c.Reception!.Vehicle!.PlateNumber.Contains(q) || (c.SupplierName != null && c.SupplierName.Contains(q)));
    var list = await query.OrderBy(c => c.ExpectedArrivalDate ?? DateTime.MaxValue).ThenByDescending(c => c.CreatedAt)
        .Take(500).ToListAsync();
    return Results.Ok(list.Select(ToShortage).ToList());
});

// رسید خرید: موجودی زیاد می‌شود؛ کامل شد -> هشدارها + آماده‌سازی پیامک
app.MapPost("/api/shortages/{id:int}/receive", async (int id, ShortageReceiveInput req, WorkshopDbContext db) =>
{
    var shortage = await db.PartShortages.Include(c => c.Part).Include(c => c.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .Include(c => c.Reception!).ThenInclude(r => r.Vehicle).FirstOrDefaultAsync(c => c.Id == id);
    if (shortage is null) return Results.NotFound();
    if (req.Quantity <= 0) return Results.BadRequest(new { message = "تعداد رسید باید بیشتر از صفر باشد." });
    shortage.Part!.StockQuantity += req.Quantity;
    shortage.ReceivedQuantity += req.Quantity;
    db.InventoryTransactions.Add(new InventoryTransaction
    {
        PartId = shortage.PartId, QuantityChange = req.Quantity, BalanceAfter = shortage.Part.StockQuantity,
        TransactionType = "PurchaseReceipt", Note = $"رسید خرید پرونده کسری {id}"
    });
    if (shortage.ReceivedQuantity >= shortage.MissingQuantity)
    {
        shortage.Status = ShortageStatus.PartArrived; shortage.ArrivedAt = DateTime.UtcNow;
        var plate = shortage.Reception?.Vehicle?.PlateNumber ?? "";
        if (shortage.Decision == ShortageDecision.StayInWorkshop && shortage.Reception is not null)
            shortage.Reception.Status = ReceptionStatus.InProgress; // برگشت خودکار به گردش تعمیر
        if (shortage.Decision == ShortageDecision.ReleaseTemporary)
        {
            shortage.SmsPhone = shortage.Reception?.ReceivedByCustomer?.Mobile;
            shortage.SmsText = $"سلام، قطعه خودروی شما ({plate}) به تعمیرگاه رسید. لطفا برای نوبت تکمیل تعمیر تماس بگیرید. - اتوپرو";
        }
        await NotifyAsync(db, "قطعه کسری رسید", $"قطعه {shortage.Part.Name} برای خودرو {plate} رسید و آماده ادامه کار است.", "WarehouseKeeper", id);
        await NotifyAsync(db, "قطعه کسری رسید", $"قطعه {shortage.Part.Name} برای خودرو {plate} رسید.", "Technician", id);
        await NotifyAsync(db, "قطعه کسری رسید", shortage.Decision == ShortageDecision.ReleaseTemporary
            ? $"قطعه خودرو {plate} رسید؛ با مشتری برای نوبت جدید تماس بگیرید (پیامک آماده است)."
            : $"قطعه خودرو {plate} رسید؛ خودرو به گردش تعمیر برگشت.", "Receptionist", id);
    }
    await db.SaveChangesAsync();
    return Results.Ok(ToShortage((await LoadShortageAsync(db, id))!));
});

app.MapPut("/api/shortages/{id:int}/notify-customer", async (int id, WorkshopDbContext db) =>
{
    var shortage = await db.PartShortages.FirstOrDefaultAsync(c => c.Id == id);
    if (shortage is null) return Results.NotFound();
    shortage.CustomerNotifiedAt = DateTime.UtcNow;
    if (shortage.Status == ShortageStatus.PartArrived) shortage.Status = ShortageStatus.CustomerNotified;
    await db.SaveChangesAsync();
    return Results.Ok(ToShortage((await LoadShortageAsync(db, id))!));
});

app.MapPut("/api/shortages/{id:int}/resolve", async (int id, WorkshopDbContext db) =>
{
    var shortage = await db.PartShortages.FirstOrDefaultAsync(c => c.Id == id);
    if (shortage is null) return Results.NotFound();
    shortage.Status = ShortageStatus.Resolved; shortage.ResolvedAt = DateTime.UtcNow;
    await db.SaveChangesAsync();
    return Results.Ok(ToShortage((await LoadShortageAsync(db, id))!));
});

// هشدارهای داخل برنامه بر اساس نقش کاربر
app.MapGet("/api/notifications", async (HttpContext ctx, WorkshopDbContext db) =>
{
    var role = ctx.Request.Headers["X-Acting-Role"].ToString();
    var query = db.AppNotifications.AsNoTracking().AsQueryable();
    if (!string.IsNullOrWhiteSpace(role)) query = query.Where(n => n.ForRole == role || n.ForRole == "All" || role == "Admin");
    var list = await query.OrderByDescending(n => n.CreatedAt).Take(100).ToListAsync();
    return Results.Ok(list.Select(n => new NotificationDto
    {
        Id = n.Id, Title = n.Title, Message = n.Message, ForRole = n.ForRole,
        RelatedType = n.RelatedType, RelatedId = n.RelatedId, IsRead = n.IsRead, CreatedAt = n.CreatedAt
    }).ToList());
});

app.MapPut("/api/notifications/{id:long}/read", async (long id, WorkshopDbContext db) =>
{
    var n = await db.AppNotifications.FirstOrDefaultAsync(x => x.Id == id);
    if (n is null) return Results.NotFound();
    n.IsRead = true; await db.SaveChangesAsync();
    return Results.Ok(new { n.Id, n.IsRead });
});

// ---------------- گزارش‌های مدیریتی (فاز ۲ - گام ۲) ----------------
app.MapGet("/api/reports/summary", async (DateTime? from, DateTime? to, WorkshopDbContext db) =>
{
    var toDate = (to ?? DateTime.UtcNow).Date.AddDays(1).AddTicks(-1);
    var fromDate = (from ?? DateTime.UtcNow.AddDays(-30)).Date;
    if (fromDate > toDate) return Results.BadRequest(new { message = "بازه تاریخی نامعتبر است." });

    var invoices = await db.Invoices.AsNoTracking().Include(i => i.Lines)
        .Where(i => i.IssuedAt >= fromDate && i.IssuedAt <= toDate).ToListAsync();
    var invoiceDtos = new List<InvoiceDto>();
    foreach (var inv in invoices) invoiceDtos.Add(await LoadInvoiceAsync(db, inv.Id));

    var services = await db.ServiceRecords.AsNoTracking()
        .Include(s => s.WorkOrder!).ThenInclude(o => o.WorkStation)
        .Where(s => s.PerformedAt >= fromDate && s.PerformedAt <= toDate).ToListAsync();
    var workOrders = await db.WorkOrders.AsNoTracking().Include(o => o.WorkStation)
        .Where(o => o.ReceivedAt == null || (o.ReceivedAt >= fromDate.AddDays(-365) && o.ReceivedAt <= toDate))
        .ToListAsync();

    var consumed = await db.PartRequests.AsNoTracking().Include(pr => pr.Part)
        .Where(pr => pr.Status == PartRequestStatus.Delivered && pr.ConsumedQuantity > 0
                  && pr.DeliveredAt != null && pr.DeliveredAt >= fromDate && pr.DeliveredAt <= toDate)
        .ToListAsync();

    var allPartRequests = await db.PartRequests.AsNoTracking()
        .Where(pr => pr.RequestedAt >= fromDate && pr.RequestedAt <= toDate).ToListAsync();
    var parts = await db.Parts.AsNoTracking().ToListAsync();

    var report = new ReportDto
    {
        From = fromDate, To = toDate,
        ReceptionsInRange = await db.Receptions.CountAsync(r => r.EntryAt >= fromDate && r.EntryAt <= toDate),
        DeliveredInRange = await db.Receptions.CountAsync(r => r.ExitAt != null && r.ExitAt >= fromDate && r.ExitAt <= toDate),
        ReceptionsByStatus = (await db.Receptions.AsNoTracking().ToListAsync())
            .GroupBy(r => r.Status.ToString()).ToDictionary(g => g.Key, g => g.Count()),
        InvoiceCount = invoiceDtos.Count,
        InvoiceSubTotal = invoiceDtos.Sum(i => i.SubTotal),
        InvoiceDiscount = invoiceDtos.Sum(i => i.Discount),
        InvoiceTax = invoiceDtos.Sum(i => i.TaxAmount),
        InvoiceGrandTotal = invoiceDtos.Sum(i => i.GrandTotal),
        PaidInvoices = invoiceDtos.Count(i => i.IsPaid),
        PaidAmount = invoiceDtos.Where(i => i.IsPaid).Sum(i => i.GrandTotal),
        UnpaidAmount = invoiceDtos.Where(i => !i.IsPaid).Sum(i => i.GrandTotal),
        ServicesLaborTotal = services.Sum(s => s.LaborCost),
        PartsConsumedAmount = consumed.Sum(pr => pr.ConsumedQuantity * pr.UnitPrice),
        Stations = services.GroupBy(s => s.WorkOrder?.WorkStation?.Name ?? "نامشخص")
            .Select(g => new StationReportDto
            {
                StationName = g.Key,
                Services = g.Count(),
                TotalLabor = g.Sum(s => s.LaborCost),
                TotalMinutes = g.Sum(s => s.DurationMinutes),
                WorkOrders = g.Select(s => s.WorkOrderId).Distinct().Count(),
                DoneWorkOrders = workOrders.Count(o => o.WorkStation != null && o.WorkStation.Name == g.Key && o.Status == WorkOrderStatus.Done)
            }).OrderByDescending(s => s.TotalLabor).ToList(),
        TopParts = consumed.GroupBy(pr => pr.Part!)
            .Select(g => new PartConsumptionDto
            {
                PartName = g.Key.Name, PartCode = g.Key.Code,
                Consumed = g.Sum(pr => pr.ConsumedQuantity),
                Amount = g.Sum(pr => pr.ConsumedQuantity * pr.UnitPrice),
                CurrentStock = g.Key.StockQuantity
            }).OrderByDescending(x => x.Consumed).Take(10).ToList(),
        LowStock = parts.Where(p => p.StockQuantity <= p.MinStockLevel)
            .Select(p => new LowStockDto { PartName = p.Name, PartCode = p.Code, Stock = p.StockQuantity })
            .OrderBy(p => p.Stock).ToList(),
        PartRequestsTotal = allPartRequests.Count,
        PartRequestsByStatus = allPartRequests.GroupBy(pr => pr.Status.ToString()).ToDictionary(g => g.Key, g => g.Count()),
        InventoryValue = parts.Sum(p => p.StockQuantity * p.SalePrice)
    };
    return Results.Ok(report);
});

// ---------------- مشاهده رویدادها (فاز ۲ - گام ۳) ----------------
app.MapGet("/api/audit-logs", async (string? username, string? q, int? take, WorkshopDbContext db) =>
{
    var query = db.AuditLogs.AsNoTracking().AsQueryable();
    if (!string.IsNullOrWhiteSpace(username)) query = query.Where(a => a.Username == username);
    if (!string.IsNullOrWhiteSpace(q))
        query = query.Where(a => a.Action.Contains(q) || a.Description.Contains(q) || a.EntityType.Contains(q)
                              || (a.FullName != null && a.FullName.Contains(q)));
    var list = await query.OrderByDescending(a => a.CreatedAt).Take(Math.Clamp(take ?? 200, 1, 1000)).ToListAsync();
    return Results.Ok(list.Select(a => new AuditLogDto
    {
        Id = a.Id, Username = a.Username, FullName = a.FullName, Role = a.Role, Action = a.Action,
        EntityType = a.EntityType, EntityId = a.EntityId, Description = a.Description,
        Success = a.Success, CreatedAt = a.CreatedAt
    }).ToList());
});

app.MapGet("/api/dashboard", async (WorkshopDbContext db) =>
{
    var all = await db.Receptions.AsNoTracking().Include(r => r.Vehicle).Include(r => r.ReceivedByCustomer).Include(r => r.DamageMarkers)
        .OrderByDescending(r => r.EntryAt).Take(100).ToListAsync();
    var board = new Dictionary<string, List<ReceptionSummaryDto>>();
    foreach (ReceptionStatus s in Enum.GetValues<ReceptionStatus>())
        board[s.ToString()] = all.Where(r => r.Status == s).Take(20).Select(ToSummary).ToList();
    return Results.Ok(new DashboardDto
    {
        TotalVehicles = await db.Vehicles.CountAsync(),
        ActiveReceptions = all.Count(r => r.Status is ReceptionStatus.Received or ReceptionStatus.InProgress),
        InQualityControl = all.Count(r => r.Status == ReceptionStatus.QualityControl),
        ReadyForDelivery = all.Count(r => r.Status == ReceptionStatus.ReadyForDelivery),
        Recent = all.Take(8).Select(ToSummary).ToList(), Board = board
    });
});

app.MapJobEndpoints();
app.MapDviEndpoints();
app.MapCustomerPortalEndpoints();

app.MapInventoryProductAttributeEndpoints();
app.MapInventoryCategoryTreeEndpoints();
app.MapTotallInventoryCatalogEndpoints();
app.MapTotallInventoryProductEndpoints();
app.MapTotallInventoryProductExcelEndpoints();
app.MapTotallInventoryWarehouseEndpoints();
app.MapTotallInventoryDocumentEndpoints();
app.MapTotallInventoryReportingEndpoints();
app.MapTotallInventorySettingsEndpoints();
app.MapTotallInventoryPartyEndpoints();
app.MapTotallProductUnificationEndpoints();
app.MapTotallPartRequestDeliveryEndpoints();

app.Run();

// ---------- helpers ----------
static async Task<bool> HasPendingStationChecklistQcAsync(WorkshopDbContext db, int receptionId)
{
    var orders = await db.WorkOrders.AsNoTracking()
        .Where(x => x.ReceptionId == receptionId)
        .Select(x => new { x.Status, x.ChecklistQcStatus, x.StationChecklistJson })
        .ToListAsync();
    return orders.Any(x => ReadStationChecklist(x.StationChecklistJson).Count > 0
        && (x.Status != WorkOrderStatus.Done || x.ChecklistQcStatus != WorkOrderChecklistQcStatus.Approved));
}

static async Task<(string Username, string? FullName, string? Role)> ResolveChecklistAuditActorAsync(
    WorkshopDbContext db, HttpContext ctx, string? fallbackName)
{
    var actorName = ctx.Request.Headers["X-Acting-User"].ToString().Trim();
    var role = ctx.Request.Headers["X-Acting-Role"].ToString().Trim();
    if (string.IsNullOrWhiteSpace(actorName))
        return ("مستقیم/API", string.IsNullOrWhiteSpace(fallbackName) ? "فراخوان مستقیم API" : fallbackName, null);
    var user = await db.AppUsers.AsNoTracking().FirstOrDefaultAsync(x => x.Username == actorName);
    return (actorName, user?.FullName ?? actorName, string.IsNullOrWhiteSpace(role) ? user?.Role.ToString() : role);
}

static void AddChecklistAuditEntry(WorkshopDbContext db, int workOrderId,
    (string Username, string? FullName, string? Role) actor, string action, string description, DateTime? createdAt = null)
{
    db.AuditLogs.Add(new AuditLog
    {
        Username = actor.Username, FullName = actor.FullName, Role = actor.Role,
        Action = action, EntityType = "WorkOrderChecklist", EntityId = workOrderId.ToString(),
        Description = description, Success = true, CreatedAt = createdAt ?? DateTime.UtcNow
    });
}

static string ChecklistResultLabel(WorkChecklistResult result) => result switch
{
    WorkChecklistResult.Pass => "قبول",
    WorkChecklistResult.Fail => "مردود",
    WorkChecklistResult.NotApplicable => "قابل‌اعمال نیست",
    _ => "بررسی‌نشده"
};

static (string Action, string EntityType, string? EntityId) DescribeAudit(string method, string path)
{
    var seg = path.Split('/', StringSplitOptions.RemoveEmptyEntries); // ["api", ...]
    string? IdAfter(string name)
    {
        var i = Array.IndexOf(seg, name);
        return i >= 0 && i + 1 < seg.Length ? seg[i + 1] : null;
    }
    return (method, path) switch
    {
        ("POST", var p) when p.Contains("/workorders") && p.Contains("/partrequests") => ("درخواست قطعه از انبار", "PartRequest", null),
        ("PUT", var p) when p.Contains("/decision") => ("تصمیم انبار روی درخواست قطعه", "PartRequest", IdAfter("partrequests")),
        ("PUT", var p) when p.Contains("/deliver") && p.Contains("partrequests") => ("تحویل قطعه به ایستگاه", "PartRequest", IdAfter("partrequests")),
        ("POST", var p) when p.Contains("/consume") => ("ثبت مصرف قطعه", "PartRequest", IdAfter("partrequests")),
        ("POST", var p) when p.Contains("/return") => ("برگشت قطعه به انبار", "PartRequest", IdAfter("partrequests")),
        ("POST", var p) when p.EndsWith("/estimate/in-person-signature") => ("اتصال امضای حضوری به برآورد", "RepairEstimate", IdAfter("receptions")),
        ("POST", var p) when p.StartsWith("/api/public/estimates/") && p.Contains("/otp/send") => ("ارسال کد تأیید برآورد", "RepairEstimate", null),
        ("POST", var p) when p.StartsWith("/api/public/estimates/") && p.Contains("/otp/verify") => ("تأیید شماره مشتری برای برآورد", "RepairEstimate", null),
        ("POST", var p) when p.StartsWith("/api/public/estimates/") && p.EndsWith("/response") => ("ثبت پاسخ مشتری به برآورد", "RepairEstimate", null),
        ("POST", var p) when p.Contains("/estimates/") && p.EndsWith("/send") => ("ارسال پیوند برآورد برای مشتری", "RepairEstimate", IdAfter("estimates")),
        ("POST", var p) when p.EndsWith("/estimate") => ("ثبت/ویرایش پیش‌نویس برآورد", "RepairEstimate", IdAfter("receptions")),
        ("POST", var p) when p.EndsWith("/jobs") => ("ساخت کار Job View", "WorkshopJob", IdAfter("receptions")),
        ("PUT", var p) when p.Contains("/jobs/") && p.EndsWith("/defer") => ("موکول‌کردن کار Job View", "WorkshopJob", IdAfter("jobs")),
        ("POST", var p) when p.Contains("/jobs/") && p.EndsWith("/transfer") => ("انتقال کار موکول‌شده Job View", "WorkshopJob", IdAfter("jobs")),
        ("POST", var p) when p.Contains("/jobs/") && p.EndsWith("/sync-actuals") => ("همگام‌سازی مقادیر واقعی Job View", "WorkshopJob", IdAfter("jobs")),
        ("PUT", var p) when p.Contains("/jobs/") => ("ویرایش کار و سود Job View", "WorkshopJob", IdAfter("jobs")),
        ("POST", var p) when p.Contains("/workorders") && p.Contains("/services") => ("ثبت خدمت انجام‌شده", "WorkOrder", IdAfter("workorders")),
        ("PUT", var p) when p.Contains("/workorders") && p.Contains("/services") => ("ویرایش خدمت انجام‌شده", "WorkOrderService", IdAfter("services")),
        ("DELETE", var p) when p.Contains("/workorders") && p.Contains("/services") => ("حذف خدمت انجام‌شده", "WorkOrderService", IdAfter("services")),
        ("POST", var p) when p.Contains("/workorders") => ("ارجاع خودرو به ایستگاه", "WorkOrder", null),
        ("PUT", var p) when p.Contains("/workorders") => ("تغییر وضعیت کار ایستگاه", "WorkOrder", IdAfter("workorders")),
        ("POST", var p) when p.EndsWith("/qc") => ("ثبت نتیجه کنترل کیفیت", "QualityControl", IdAfter("receptions")),
        ("POST", var p) when p.EndsWith("/invoice") => ("صدور فاکتور", "Invoice", IdAfter("receptions")),
        ("PUT", var p) when p.Contains("/payment") => ("ثبت پرداخت فاکتور", "Invoice", IdAfter("invoices")),
        ("POST", var p) when p.EndsWith("/deliver") => ("تحویل خودرو به مشتری", "Reception", IdAfter("receptions")),
        ("PUT", var p) when p.Contains("/status") => ("تغییر وضعیت پذیرش", "Reception", IdAfter("receptions")),
        ("POST", var p) when p.Contains("/transfer-ownership") => ("انتقال مالکیت خودرو", "Vehicle", IdAfter("vehicles")),
        ("POST", var p) when p.Contains("/markers") => ("افزودن نقطه آسیب سه‌بعدی", "DamageMarker", IdAfter("receptions")),
        ("DELETE", var p) when p.Contains("/markers") => ("حذف نقطه آسیب", "DamageMarker", IdAfter("markers")),
        ("POST", var p) when p.EndsWith("/receptions") => ("ثبت پذیرش جدید", "Reception", null),
        ("POST", var p) when p.Contains("/stock-adjustment") => ("تعدیل موجودی انبار", "Part", IdAfter("parts")),
        ("POST", var p) when p.EndsWith("/parts") => ("تعریف قطعه جدید", "Part", null),
        ("POST", var p) when p.EndsWith("/users") => ("ساخت کاربر جدید", "AppUser", null),
        ("PUT", var p) when p.Contains("/set-active") => ("فعال/غیرفعال‌کردن کاربر", "AppUser", IdAfter("users")),
        ("POST", var p) when p.Contains("/reset-password") => ("تغییر رمز عبور کاربر", "AppUser", IdAfter("users")),
        ("POST", var p) when p.Contains("/auth/login") => ("ورود به سیستم", "Auth", null),
        _ => ($"عملیات {method}", seg.Length > 1 ? seg[1] : "", null)
    };
}

/// <summary>
/// دیتابیس‌هایی که با نسخه‌های اولیه (EnsureCreated) ساخته شده‌اند جدول دارند ولی
/// تاریخچه Migration ندارند و Migrate روی «Customers already exists» می‌ترکد.
/// اینجا فقط Migrationهایی «اعمال‌شده» علامت می‌خورند که اثرشان واقعا در دیتابیس هست
/// (InitialCreate با وجود Customers، قیمت تحویل با وجود ستون UnitPrice، کاربران با وجود AppUsers)
/// تا بقیه Migrationها به‌صورت عادی اعمال شوند. روی دیتابیس سالم هیچ اثری ندارد.
/// </summary>
static async Task BaselineExistingDatabaseAsync(WorkshopDbContext db)
{
    var conn = db.Database.GetDbConnection();
    await conn.OpenAsync();
    try
    {
        async Task<bool> ExistsAsync(string sql)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            return (int)(await cmd.ExecuteScalarAsync() ?? 0) > 0;
        }
        async Task ExecAsync(string sql)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            await cmd.ExecuteNonQueryAsync();
        }

        if (!await ExistsAsync("SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME='Customers'"))
            return; // دیتابیس خالی است؛ Migration عادی همه‌چیز را می‌سازد

        await ExecAsync("""
            IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
            CREATE TABLE [__EFMigrationsHistory] (
                [MigrationId] nvarchar(150) NOT NULL,
                [ProductVersion] nvarchar(32) NOT NULL,
                CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId]));
            """);

        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToHashSet();
        var all = db.Database.GetMigrations().ToList();
        string? IdOf(string suffix) => all.FirstOrDefault(m => m.EndsWith("_" + suffix, StringComparison.Ordinal));

        var toBaseline = new List<string>();
        if (IdOf("InitialCreate") is { } init) toBaseline.Add(init);
        if (await ExistsAsync("SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='PartRequests' AND COLUMN_NAME='UnitPrice'")
            && IdOf("PartRequestPricingAndReturns") is { } pricing) toBaseline.Add(pricing);
        if (await ExistsAsync("SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME='AppUsers'")
            && IdOf("AddAppUsers") is { } users) toBaseline.Add(users);

        foreach (var migrationId in toBaseline.Where(m => !applied.Contains(m)))
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO [__EFMigrationsHistory] ([MigrationId],[ProductVersion]) VALUES (@id,'8.0.8')";
            var param = cmd.CreateParameter(); param.ParameterName = "@id"; param.Value = migrationId;
            cmd.Parameters.Add(param);
            await cmd.ExecuteNonQueryAsync();
            Console.WriteLine($"[AutoMigrate] Baseline: migration '{migrationId}' marked as applied (existing EnsureCreated database).");
        }
    }
    finally { await conn.CloseAsync(); }
}

static InventoryDocumentDto ToInventoryDocumentDto(InventoryDocument d, int? reversedByDocumentId = null) => new()
{
    Id = d.Id, Number = d.Number, Kind = d.Kind, Status = d.Status, DocumentDate = d.DocumentDate,
    SourceWarehouseId = d.SourceWarehouseId, SourceWarehouseName = d.SourceWarehouse?.Name,
    DestinationWarehouseId = d.DestinationWarehouseId, DestinationWarehouseName = d.DestinationWarehouse?.Name,
    Reference = d.Reference, Note = d.Note, ReversalOfDocumentId = d.ReversalOfDocumentId,
    ReversedByDocumentId = reversedByDocumentId,
    CreatedBy = d.CreatedBy, CreatedAt = d.CreatedAt, PostedBy = d.PostedBy, PostedAt = d.PostedAt,
    Lines = d.Lines.OrderBy(l => l.Id).Select(l => new InventoryDocumentLineDto
    {
        Id = l.Id, PartId = l.PartId, PartCode = l.Part?.Code ?? "", PartName = l.Part?.Name ?? "", PartRequestId = l.PartRequestId,
        Quantity = l.Quantity, UnitCost = l.UnitCost, SalePriceSnapshot = l.SalePriceSnapshot,
        BatchNumber = l.BatchNumber, SerialNumber = l.SerialNumber, ExpiryDate = l.ExpiryDate, Note = l.Note
    }).ToList()
};

static async Task<InventoryDocumentDto?> LoadInventoryDocumentDtoAsync(WorkshopDbContext db, int id)
{
    var doc = await db.InventoryDocuments.AsNoTracking().Include(d => d.DocumentType).Include(d => d.SourceWarehouse)
        .Include(d => d.DestinationWarehouse).Include(d => d.Lines).ThenInclude(l => l.Part).FirstOrDefaultAsync(d => d.Id == id);
    if (doc is null) return null;
    var reversedBy = await db.InventoryDocuments.AsNoTracking()
        .Where(d => d.ReversalOfDocumentId == id && d.Status != InventoryDocumentStatus.Voided)
        .OrderByDescending(d => d.Id).Select(d => (int?)d.Id).FirstOrDefaultAsync();
    return ToInventoryDocumentDto(doc, reversedBy);
}

static string? CleanPartText(string? value, int maxLength)
    => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(value.Trim().Length, maxLength)];

static string? ValidatePartCatalogInput(PartInput input)
{
    if (input.UnitFactor is <= 0) return "ضریب تبدیل واحد فرعی باید بزرگ‌تر از صفر باشد.";
    if (!string.IsNullOrWhiteSpace(input.SecondUnit) && input.UnitFactor is null) return "برای واحد فرعی، ضریب تبدیل الزامی است.";
    if (input.MinStockLevel < 0 || input.ReorderPoint is < 0 || input.MaxStock < 0 || input.MinOrderQty < 0)
        return "نقطه سفارش، حداقل/حداکثر موجودی و حداقل سفارش نمی‌توانند منفی باشند.";
    if (input.ShelfLifeDays is < 0 || input.Weight is < 0 || input.Length is < 0 || input.Width is < 0 || input.Height is < 0)
        return "مدت اعتبار و ابعاد/وزن نمی‌توانند منفی باشند.";
    return null;
}

static PartDto ToPart(Part p) => new()
{
    Id = p.Id, Code = p.Code, Name = p.Name, Category = p.Category, Brand = p.Brand, FitsFor = p.FitsFor,
    Location = p.Location, Unit = p.Unit, EnName = p.EnName, SecondUnit = p.SecondUnit, UnitFactor = p.UnitFactor,
    Model = p.Model, PartNumber = p.PartNumber, Barcode = p.Barcode,
    PurchasePrice = p.PurchasePrice, SalePrice = p.SalePrice,
    MinStockLevel = p.MinStockLevel, ReorderPoint = p.ReorderPoint, MaxStock = p.MaxStock, MinOrderQty = p.MinOrderQty,
    TrackBatch = p.TrackBatch, TrackSerial = p.TrackSerial, TrackExpiry = p.TrackExpiry, ShelfLifeDays = p.ShelfLifeDays,
    Weight = p.Weight, Length = p.Length, Width = p.Width, Height = p.Height,
    Description = p.Description, Note = p.Note, IsActive = p.IsActive, StockQuantity = p.StockQuantity,
    CategoryId = p.CategoryId, TotallProductId = p.TotallProductId
};

static UserDto ToUser(AppUser u) => new()
{
    Id = u.Id, Username = u.Username, FullName = u.FullName, Role = u.Role,
    IsActive = u.IsActive, CreatedAt = u.CreatedAt, LastLoginAt = u.LastLoginAt
};

static QcDto ToQc(QualityControl q) => new()
{
    Id = q.Id, ReceptionId = q.ReceptionId, InspectorName = q.InspectorName, Result = q.Result,
    Checklist = string.IsNullOrWhiteSpace(q.ChecklistJson)
        ? new() : JsonSerializer.Deserialize<Dictionary<string, bool>>(q.ChecklistJson) ?? new(),
    Notes = q.Notes, InspectedAt = q.InspectedAt
};

/// <summary>
/// ساخت مدل چاپ فاکتور: صورت‌کار به تفکیک ایستگاه، قطعات حواله‌شده و مصرف‌شده،
/// جمع‌بندی مالی و هویت تعمیرگاه (از بخش «Workshop» در تنظیمات برنامه).
/// </summary>
static async Task<InvoiceStatementDto?> BuildInvoiceStatementAsync(WorkshopDbContext db, IConfiguration config, int invoiceId)
{
    var inv = await db.Invoices.AsNoTracking().Include(i => i.Lines)
        .Include(i => i.Reception!).ThenInclude(r => r.Vehicle)
        .Include(i => i.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .FirstOrDefaultAsync(i => i.Id == invoiceId);
    if (inv is null) return null;

    var reception = inv.Reception;
    var orders = await db.WorkOrders.AsNoTracking()
        .Include(o => o.WorkStation)
        .Include(o => o.Services)
        .Include(o => o.PartRequests).ThenInclude(p => p.Part)
        .Where(o => o.ReceptionId == inv.ReceptionId)
        .OrderBy(o => o.Id)
        .ToListAsync();

    var requestIds = orders.SelectMany(o => o.PartRequests).Select(p => p.Id).ToList();
    var issueDocs = new List<(int PartRequestId, string Number, DateTime Date)>();
    if (requestIds.Count > 0)
    {
        var rows = await db.TotallInvDocLines.AsNoTracking()
            .Where(l => l.PartRequestId != null && requestIds.Contains(l.PartRequestId.Value)
                && l.Doc!.Status == AutoWorkshop.Domain.TotallInventory.InvDocStatus.Confirmed)
            .Select(l => new { PartRequestId = l.PartRequestId!.Value, l.Doc!.Number, l.Doc!.Date })
            .ToListAsync();
        issueDocs = rows.GroupBy(r => r.PartRequestId)
            .Select(g => (g.Key, g.First().Number, g.First().Date)).ToList();
    }

    var qc = await db.QualityControls.AsNoTracking().Where(q => q.ReceptionId == inv.ReceptionId)
        .OrderByDescending(q => q.InspectedAt).FirstOrDefaultAsync();

    var ws = config.GetSection("Workshop");
    var statement = new InvoiceStatementDto
    {
        InvoiceId = inv.Id,
        InvoiceNumber = inv.InvoiceNumber,
        TrackingCode = $"AP-{inv.Id * 7919 % 100000:D5}",
        IssuedAt = inv.IssuedAt,
        EntryAt = reception?.EntryAt,
        DeliveredAt = reception?.ExitAt,
        ReceptionNumber = reception?.ReceptionNumber ?? "",
        PlateNumber = reception?.Vehicle?.PlateNumber ?? "",
        VehicleTitle = reception?.Vehicle is null ? "" : $"{reception.Vehicle.Brand} {reception.Vehicle.Model}".Trim(),
        VehicleColor = reception?.Vehicle?.Color ?? "",
        Vin = reception?.Vehicle?.Vin ?? "",
        MileageIn = reception?.MileageKm,
        OwnerName = reception?.ReceivedByCustomer?.FullName ?? "",
        OwnerMobile = reception?.ReceivedByCustomer?.Mobile ?? "",
        OwnerNationalCode = reception?.ReceivedByCustomer?.NationalCode,
        OwnerAddress = reception?.ReceivedByCustomer?.Address,
        Workshop = new WorkshopIdentityDto
        {
            Name = ws["Name"] ?? "اتوپرو",
            Tagline = ws["Tagline"] ?? "تعمیرگاه تخصصی خودرو",
            Address = ws["Address"] ?? "",
            Phone = ws["Phone"] ?? "",
            Mobile = ws["Mobile"] ?? "",
            EconomicCode = ws["EconomicCode"] ?? "",
            GuildId = ws["GuildId"] ?? "",
            TaxFileNumber = ws["TaxFileNumber"] ?? "",
            WarrantyText = ws["WarrantyText"] ?? "",
            PortalBaseUrl = ws["PortalBaseUrl"] ?? ""
        },
        HasQcApproval = qc?.Result == QcResult.Approved,
        QcInspector = qc?.InspectorName,
        QcInspectedAt = qc?.InspectedAt,
        Discount = inv.Discount,
        TaxPercent = inv.TaxPercent,
        IsPaid = inv.IsPaid
    };

    foreach (var order in orders)
    {
        if (order.Status != WorkOrderStatus.Done)
        {
            statement.PendingStations.Add(new InvoicePendingStationDto
            {
                Name = order.WorkStation?.Name ?? "—",
                Status = order.Status switch
                {
                    WorkOrderStatus.Waiting => "در انتظار دریافت",
                    WorkOrderStatus.Received => "دریافت‌شده",
                    WorkOrderStatus.InProgress => "در حال انجام",
                    WorkOrderStatus.Returned => "برگشت‌خورده",
                    _ => order.Status.ToString()
                }
            });
            continue;
        }

        var station = new InvoiceStationDto
        {
            WorkOrderId = order.Id,
            Name = order.WorkStation?.Name ?? "ایستگاه",
            TechnicianName = order.TechnicianName,
            StartedAt = order.StartedAt,
            CompletedAt = order.CompletedAt,
            QcApproved = order.ChecklistQcStatus == WorkOrderChecklistQcStatus.Approved
        };
        station.DurationMinutes = order.Services.Sum(s => s.DurationMinutes);
        foreach (var service in order.Services.OrderBy(s => s.PerformedAt))
            station.Labor.Add(new InvoiceStationLineDto
            {
                Title = service.ServiceTitle,
                Unit = "خدمت",
                Quantity = 1,
                UnitPrice = service.LaborCost,
                Note = service.Description
            });
        foreach (var pr in order.PartRequests.Where(p => p.Status == PartRequestStatus.Delivered && p.ConsumedQuantity > 0))
        {
            var doc = issueDocs.FirstOrDefault(d => d.PartRequestId == pr.Id);
            station.Parts.Add(new InvoiceStationLineDto
            {
                Title = pr.Part?.Name ?? "قطعه",
                Code = pr.Part?.Code,
                Unit = string.IsNullOrWhiteSpace(pr.Part?.Unit) ? "عدد" : pr.Part!.Unit!,
                Quantity = pr.ConsumedQuantity,
                UnitPrice = pr.UnitPrice,
                IssuedQuantity = pr.Quantity,
                ConsumedQuantity = pr.ConsumedQuantity,
                ReturnedQuantity = pr.ReturnedQuantity,
                IssueDocNumber = doc.Number,
                IssueDocDate = doc.Date == default ? null : doc.Date
            });
        }
        if (station.Labor.Count == 0 && station.Parts.Count == 0) continue;
        statement.Stations.Add(station);
    }

    statement.LaborTotal = inv.Lines.Where(l => l.LineType == InvoiceLineType.Service).Sum(l => l.Quantity * l.UnitPrice);
    statement.PartsTotal = inv.Lines.Where(l => l.LineType == InvoiceLineType.Part).Sum(l => l.Quantity * l.UnitPrice);
    statement.SubTotal = inv.Lines.Sum(l => l.Quantity * l.UnitPrice);
    statement.NetTotal = statement.SubTotal - statement.Discount;
    statement.TaxAmount = Math.Round(statement.NetTotal * statement.TaxPercent / 100m, 0);
    statement.GrandTotal = statement.NetTotal + statement.TaxAmount;
    statement.PaidAmount = inv.IsPaid ? statement.GrandTotal : 0;
    statement.Balance = statement.GrandTotal - statement.PaidAmount;
    statement.AmountInWords = PersianNumberWords.ToWords(statement.GrandTotal);
    return statement;
}

static async Task<InvoiceDto> LoadInvoiceAsync(WorkshopDbContext db, int invoiceId)
{
    var inv = await db.Invoices.AsNoTracking().Include(i => i.Lines)
        .Include(i => i.Reception!).ThenInclude(r => r.Vehicle)
        .Include(i => i.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .FirstAsync(i => i.Id == invoiceId);
    var dto = new InvoiceDto
    {
        Id = inv.Id, InvoiceNumber = inv.InvoiceNumber, ReceptionId = inv.ReceptionId,
        ReceptionNumber = inv.Reception?.ReceptionNumber ?? "",
        PlateNumber = inv.Reception?.Vehicle?.PlateNumber ?? "",
        VehicleTitle = inv.Reception?.Vehicle is null ? "" : $"{inv.Reception.Vehicle.Brand} {inv.Reception.Vehicle.Model}".Trim(),
        OwnerName = inv.Reception?.ReceivedByCustomer?.FullName ?? "",
        OwnerMobile = inv.Reception?.ReceivedByCustomer?.Mobile ?? "",
        IssuedAt = inv.IssuedAt, Discount = inv.Discount, TaxPercent = inv.TaxPercent, IsPaid = inv.IsPaid,
        ReceptionStatus = inv.Reception?.Status ?? ReceptionStatus.Received,
        Lines = inv.Lines.OrderBy(l => l.LineType).ThenBy(l => l.Id).Select(l => new InvoiceLineDto
        {
            Id = l.Id, LineType = l.LineType, Title = l.Title, Quantity = l.Quantity,
            UnitPrice = l.UnitPrice, LineTotal = l.Quantity * l.UnitPrice
        }).ToList()
    };
    dto.SubTotal = dto.Lines.Sum(l => l.LineTotal);
    dto.TaxAmount = Math.Round((dto.SubTotal - dto.Discount) * dto.TaxPercent / 100m);
    dto.GrandTotal = dto.SubTotal - dto.Discount + dto.TaxAmount;
    return dto;
}

static async Task<PartRequest> LoadPartRequestAsync(WorkshopDbContext db, int id) =>
    await db.PartRequests.AsNoTracking().Include(pr => pr.Part)
        .Include(pr => pr.WorkOrder!).ThenInclude(o => o.WorkStation)
        .Include(pr => pr.WorkOrder!).ThenInclude(o => o.Reception!).ThenInclude(r => r.Vehicle)
        .FirstAsync(pr => pr.Id == id);

static PartRequestDto ToPartRequest(PartRequest pr, WorkOrder? ctx = null)
{
    var wo = pr.WorkOrder ?? ctx;
    return new PartRequestDto
    {
        Id = pr.Id, WorkOrderId = pr.WorkOrderId,
        ReceptionId = wo?.ReceptionId ?? 0,
        ReceptionNumber = wo?.Reception?.ReceptionNumber ?? "",
        PlateNumber = wo?.Reception?.Vehicle?.PlateNumber ?? "",
        VehicleTitle = wo?.Reception?.Vehicle is null ? "" : $"{wo.Reception.Vehicle.Brand} {wo.Reception.Vehicle.Model}".Trim(),
        WorkStationName = wo?.WorkStation?.Name ?? "",
        WorkStationId = wo?.WorkStationId ?? 0,
        RequestedByName = pr.RequestedByName,
        PartId = pr.PartId, PartCode = pr.Part?.Code ?? "", PartName = pr.Part?.Name ?? "",
        Quantity = pr.Quantity, Priority = pr.Priority, RequestNote = pr.RequestNote, Status = pr.Status, WarehouseNote = pr.WarehouseNote,
        RequestedAt = pr.RequestedAt, DecidedAt = pr.DecidedAt, DeliveredAt = pr.DeliveredAt,
        ConsumedQuantity = pr.ConsumedQuantity, ReturnedQuantity = pr.ReturnedQuantity, UnitPrice = pr.UnitPrice
    };
}

static async Task EnsureWorkOrderChecklistSqlServerAsync(WorkshopDbContext db)
{
    await db.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID(N'dbo.WorkOrders', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.WorkOrders', N'StationChecklistJson') IS NULL
BEGIN
    ALTER TABLE dbo.WorkOrders ADD StationChecklistJson nvarchar(max) NOT NULL CONSTRAINT DF_WorkOrders_StationChecklistJson DEFAULT N'[]';
END;
IF OBJECT_ID(N'dbo.WorkOrders', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.WorkOrders', N'StationChecklistInitialized') IS NULL
BEGIN
    ALTER TABLE dbo.WorkOrders ADD StationChecklistInitialized bit NOT NULL CONSTRAINT DF_WorkOrders_StationChecklistInitialized DEFAULT 0;
END;
IF OBJECT_ID(N'dbo.WorkOrders', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.WorkOrders', N'ChecklistQcStatus') IS NULL
BEGIN
    ALTER TABLE dbo.WorkOrders ADD ChecklistQcStatus int NOT NULL CONSTRAINT DF_WorkOrders_ChecklistQcStatus DEFAULT 0;
END;
IF OBJECT_ID(N'dbo.WorkOrders', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.WorkOrders', N'ChecklistQcReviewedBy') IS NULL
BEGIN
    ALTER TABLE dbo.WorkOrders ADD ChecklistQcReviewedBy nvarchar(max) NULL;
END;
IF OBJECT_ID(N'dbo.WorkOrders', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.WorkOrders', N'ChecklistQcReviewedAt') IS NULL
BEGIN
    ALTER TABLE dbo.WorkOrders ADD ChecklistQcReviewedAt datetime2 NULL;
END;
IF OBJECT_ID(N'dbo.WorkOrders', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.WorkOrders', N'ChecklistQcReviewNote') IS NULL
BEGIN
    ALTER TABLE dbo.WorkOrders ADD ChecklistQcReviewNote nvarchar(max) NULL;
END;");
}

static List<WorkOrderChecklistItemDto> BuildStationChecklistSnapshot(string? templateJson)
{
    List<WorkStationChecklistTemplateItem> template;
    try { template = JsonSerializer.Deserialize<List<WorkStationChecklistTemplateItem>>(templateJson ?? "[]") ?? new(); }
    catch { template = new(); }
    return template.Take(100).Select((item, index) => new WorkOrderChecklistItemDto
    {
        Id = index + 1,
        Section = string.IsNullOrWhiteSpace(item.Section) ? "عمومی" : item.Section.Trim()[..Math.Min(80, item.Section.Trim().Length)],
        Title = string.IsNullOrWhiteSpace(item.Title) ? "مورد چک‌لیست" : item.Title.Trim()[..Math.Min(200, item.Title.Trim().Length)],
        IsRequired = item.IsRequired,
        SortOrder = index + 1,
        Result = WorkChecklistResult.NotChecked
    }).ToList();
}

static bool InitializeStationChecklistSnapshot(WorkOrder order, string? templateJson)
{
    if (order.StationChecklistInitialized) return false;
    order.StationChecklistJson = JsonSerializer.Serialize(BuildStationChecklistSnapshot(templateJson));
    order.StationChecklistInitialized = true;
    return true;
}

static List<WorkOrderChecklistItemDto> ReadStationChecklist(string? checklistJson)
{
    try { return JsonSerializer.Deserialize<List<WorkOrderChecklistItemDto>>(checklistJson ?? "[]") ?? new(); }
    catch { return new(); }
}

static WorkOrderDto ToWorkOrder(WorkOrder o) => new()
{
    Id = o.Id, ReceptionId = o.ReceptionId,
    ReceptionNumber = o.Reception?.ReceptionNumber ?? "",
    PlateNumber = o.Reception?.Vehicle?.PlateNumber ?? "",
    VehicleTitle = o.Reception?.Vehicle is null ? "" : $"{o.Reception.Vehicle.Brand} {o.Reception.Vehicle.Model}".Trim(),
    OwnerName = o.Reception?.ReceivedByCustomer?.FullName ?? "",
    ReceptionStatus = o.Reception?.Status ?? ReceptionStatus.Received,
    WorkStationId = o.WorkStationId, WorkStationName = o.WorkStation?.Name ?? "",
    TechnicianId = o.TechnicianId,
    Status = o.Status, ReceivedAt = o.ReceivedAt, StartedAt = o.StartedAt, CompletedAt = o.CompletedAt,
    TechnicianName = o.TechnicianName,
    ChecklistQcStatus = o.ChecklistQcStatus, ChecklistQcReviewedBy = o.ChecklistQcReviewedBy,
    ChecklistQcReviewedAt = o.ChecklistQcReviewedAt, ChecklistQcReviewNote = o.ChecklistQcReviewNote,
    StationChecklist = ReadStationChecklist(o.StationChecklistJson),
    PartRequests = (o.PartRequests ?? new()).OrderByDescending(pr => pr.RequestedAt).Select(pr => ToPartRequest(pr, o)).ToList(),
    Services = (o.Services ?? new()).OrderBy(s => s.PerformedAt).Select(s => new ServiceDto
    {
        Id = s.Id, ServiceTitle = s.ServiceTitle, Description = s.Description,
        LaborCost = s.LaborCost, DurationMinutes = s.DurationMinutes, PerformedAt = s.PerformedAt
    }).ToList()
};

static ReceptionSummaryDto ToSummary(Reception r) => new()
{
    Id = r.Id, ReceptionNumber = r.ReceptionNumber, VehicleId = r.VehicleId,
    PlateNumber = r.Vehicle?.PlateNumber ?? "",
    VehicleTitle = r.Vehicle is null ? "" : $"{r.Vehicle.Brand} {r.Vehicle.Model}".Trim(),
    OwnerName = r.ReceivedByCustomer?.FullName ?? "",
    EntryAt = r.EntryAt, Status = r.Status, MileageKm = r.MileageKm,
    MarkerCount = r.DamageMarkers?.Count ?? 0, Type = r.Type,
    RelatedReceptionId = r.RelatedReceptionId, RelatedReceptionNumber = r.RelatedReception?.ReceptionNumber,
    ComebackReason = r.ComebackReason, ComebackDescription = r.ComebackDescription
};

static async Task<VehicleSummaryDto> ToSummaryAsync(WorkshopDbContext db, Vehicle v)
{
    var owner = await db.VehicleOwnerships.AsNoTracking().Include(o => o.Customer)
        .FirstOrDefaultAsync(o => o.VehicleId == v.Id && o.ToDate == null);
    return new VehicleSummaryDto
    {
        Id = v.Id, PlateNumber = v.PlateNumber, Vin = v.Vin, Brand = v.Brand, Model = v.Model,
        ProductionYear = v.ProductionYear, Color = v.Color,
        CurrentOwnerName = owner?.Customer?.FullName, CurrentOwnerMobile = owner?.Customer?.Mobile,
        ReceptionCount = await db.Receptions.CountAsync(r => r.VehicleId == v.Id),
        LastEntryAt = await db.Receptions.Where(r => r.VehicleId == v.Id).MaxAsync(r => (DateTime?)r.EntryAt)
    };
}

static async Task SeedAsync(WorkshopDbContext db, bool seedDemoData, string? initialAdminPassword)
{
    // کاربران اولیه: فقط در توسعه (گذرواژه‌های نمایشی) یا با رمز مدیر اولیه از کانفیگ محیط واقعی
    if (!await db.AppUsers.AnyAsync())
    {
        if (seedDemoData)
        {
            db.AppUsers.AddRange(
                new AppUser { Username = "admin", FullName = "مدیر سیستم", Role = UserRole.Admin, PasswordHash = Passwords.Hash("Admin@123") },
                new AppUser { Username = "reception", FullName = "مسئول پذیرش", Role = UserRole.Receptionist, PasswordHash = Passwords.Hash("Reception@123") },
                new AppUser { Username = "tech", FullName = "تکنسین ایستگاه", Role = UserRole.Technician, PasswordHash = Passwords.Hash("Tech@123") },
                new AppUser { Username = "warehouse", FullName = "انباردار", Role = UserRole.WarehouseKeeper, PasswordHash = Passwords.Hash("Warehouse@123") },
                new AppUser { Username = "qc", FullName = "کارشناس کنترل کیفیت", Role = UserRole.QcInspector, PasswordHash = Passwords.Hash("Qc@123") },
                new AppUser { Username = "purchase", FullName = "کارشناس بازرگانی", Role = UserRole.Purchasing, PasswordHash = Passwords.Hash("Purchase@123") });
            await db.SaveChangesAsync();
        }
        else if (!string.IsNullOrWhiteSpace(initialAdminPassword))
        {
            db.AppUsers.Add(new AppUser { Username = "admin", FullName = "مدیر سیستم", Role = UserRole.Admin, PasswordHash = Passwords.Hash(initialAdminPassword) });
            await db.SaveChangesAsync();
        }
    }

    if (!await db.AccompanyingItems.AnyAsync())
    {
        var names = new[] { "زاپاس", "جک", "آچار چرخ", "سوییچ یدک", "کارت خودرو", "بیمه‌نامه", "ابزار شخصی", "بدون اقلام" };
        for (var i = 0; i < names.Length; i++) db.AccompanyingItems.Add(new AccompanyingItemDef { Name = names[i], SortOrder = i });
        await db.SaveChangesAsync();
    }

    if (!await db.WorkStations.AnyAsync())
    {
    db.WorkStations.AddRange(
        new WorkStation { Name = "مکانیکی" }, new WorkStation { Name = "برق و الکترونیک" },
        new WorkStation { Name = "جلوبندی و تعلیق" }, new WorkStation { Name = "صافکاری و نقاشی" },
        new WorkStation { Name = "سرویس دوره‌ای" });
    await db.SaveChangesAsync();
    }
    if (seedDemoData && !await db.Technicians.AnyAsync())
    {
        var mech = await db.WorkStations.FirstAsync(s => s.Name == "مکانیکی");
        var elec = await db.WorkStations.FirstAsync(s => s.Name.Contains("برق"));
        db.Technicians.AddRange(
            new Technician { FullName = "حسین محمدی", Mobile = "09121110001", WorkStationId = mech.Id, Username = "tech" },
            new Technician { FullName = "رضا احمدی", Mobile = "09121110002", WorkStationId = elec.Id });
        await db.SaveChangesAsync();
    }
    if (!seedDemoData) return; // در محیط واقعی قطعه/خودروی نمونه ساخته نمی‌شود
    // seed توسعه نباید با راه‌اندازی مجدد روی دیتابیس موجود، ردیف تکراری بسازد.
    if (!await db.Parts.AnyAsync())
    {
        db.Parts.AddRange(
            new Part { Code = "P-1001", Name = "لنت ترمز جلو", Category = "ترمز", Brand = "تکستار", FitsFor = "پژو ۲۰۶/۲۰۷", Location = "قفسه A-1", PurchasePrice = 1200000, SalePrice = 1850000, MinStockLevel = 6, StockQuantity = 24 },
            new Part { Code = "P-1002", Name = "فیلتر روغن", Category = "مصرفی", Brand = "سرکان", FitsFor = "عمومی", Location = "قفسه B-2", PurchasePrice = 180000, SalePrice = 320000, MinStockLevel = 10, StockQuantity = 60 },
            new Part { Code = "P-1003", Name = "شمع موتور", Category = "موتور", Brand = "NGK", FitsFor = "عمومی", Location = "قفسه B-1", PurchasePrice = 260000, SalePrice = 450000, MinStockLevel = 8, StockQuantity = 40 });
        await db.SaveChangesAsync();
        foreach (var part in await db.Parts.ToListAsync())
            db.InventoryTransactions.Add(new InventoryTransaction
            { PartId = part.Id, QuantityChange = part.StockQuantity, BalanceAfter = part.StockQuantity, TransactionType = "Initial", Note = "موجودی اولیه نمونه" });
        await db.SaveChangesAsync();
    }

    if (await db.Vehicles.AnyAsync()) return;
    var owner1 = new Customer { FullName = "علی رضایی", Mobile = "09123456789" };
    var prevOwner = new Customer { FullName = "مریم احمدی", Mobile = "09129876543" };
    var vehicle = new Vehicle { PlateNumber = "12 ب 345-67", Vin = "IRFC12345678901", Brand = "پژو", Model = "207", ProductionYear = 1401, Color = "سفید" };
    db.AddRange(owner1, prevOwner, vehicle);
    await db.SaveChangesAsync();
    db.VehicleOwnerships.AddRange(
        new VehicleOwnership { VehicleId = vehicle.Id, CustomerId = prevOwner.Id, FromDate = DateTime.UtcNow.AddYears(-2), ToDate = DateTime.UtcNow.AddMonths(-8), TransferNote = "خرید از نمایشگاه" },
        new VehicleOwnership { VehicleId = vehicle.Id, CustomerId = owner1.Id, FromDate = DateTime.UtcNow.AddMonths(-8) });
    var rec = new Reception
    {
        ReceptionNumber = "R-2025-0001", VehicleId = vehicle.Id, ReceivedByCustomerId = owner1.Id,
        EntryAt = DateTime.UtcNow.AddDays(-2), MileageKm = 45200, FuelLevelPercent = 40,
        CustomerDescription = "صدای تق‌تق هنگام دور زدن", Status = ReceptionStatus.InProgress,
        AccompanyingItems = "[\"زاپاس\",\"جک\",\"کارت خودرو\"]",
        Issues = { new VehicleIssue { Source = IssueSource.CustomerReported, Title = "صدا هنگام دور زدن" } },
        DamageMarkers =
        {
            new DamageMarker { X = 0.9, Y = 0.62, Z = 0.46, BodyPart = "در جلو راست", ViewName = "راست", DamageType = DamageType.Scratch, Severity = DamageSeverity.Medium, Description = "خط‌وخش سطحی" }
        }
    };
    db.Receptions.Add(rec);
    await db.SaveChangesAsync();
}

static bool TryDecodeSignatureImage(string? dataUrl, out byte[] image, out string contentType)
{
    image = Array.Empty<byte>();
    contentType = "";
    if (string.IsNullOrWhiteSpace(dataUrl) || dataUrl.Length > 3_500_000) return false;
    var comma = dataUrl.IndexOf(',');
    if (comma < 0 || !dataUrl.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return false;
    var header = dataUrl[..comma];
    var semicolon = header.IndexOf(';');
    if (semicolon < 0 || !header.EndsWith(";base64", StringComparison.OrdinalIgnoreCase)) return false;
    contentType = header["data:".Length..semicolon].ToLowerInvariant();
    if (contentType is not ("image/png" or "image/jpeg" or "image/webp")) return false;
    try { image = Convert.FromBase64String(dataUrl[(comma + 1)..]); }
    catch (FormatException) { return false; }
    if (image.Length < 100 || image.Length > 2 * 1024 * 1024) return false;
    var validHeader = contentType switch
    {
        "image/png" => image.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        "image/jpeg" => image.Length >= 3 && image[0] == 0xFF && image[1] == 0xD8 && image[2] == 0xFF,
        "image/webp" => image.Length >= 12 && image.Take(4).SequenceEqual(new byte[] { 82, 73, 70, 70 })
            && image.Skip(8).Take(4).SequenceEqual(new byte[] { 87, 69, 66, 80 }),
        _ => false
    };
    if (!validHeader) { image = Array.Empty<byte>(); contentType = ""; return false; }
    return true;
}

static string HashOtp(string code, string salt)
    => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(salt + ":" + code)));

static string SafeSmsError(Exception ex) => ex is InvalidOperationException
    ? ex.Message[..Math.Min(450, ex.Message.Length)] : "ارتباط با درگاه پیامک برقرار نشد (" + ex.GetType().Name + ").";

static async Task<(bool Sent, string? ProviderId, string? Error)> SendSmsTextAndLogAsync(
    WorkshopDbContext db, ISmsSender sms, string phone, string message, string messageType, int? receptionId, int? estimateId)
{
    var log = new SmsDeliveryLog
    {
        ReceptionId = receptionId, EstimateId = estimateId, MessageType = messageType,
        MaskedPhone = ConsoleSmsSender.MaskPhone(phone), AttemptedAt = DateTime.UtcNow
    };
    try
    {
        log.ProviderMessageId = await sms.SendTextAsync(phone, message);
        log.Success = true;
        db.SmsDeliveryLogs.Add(log);
        await db.SaveChangesAsync();
        return (true, log.ProviderMessageId, null);
    }
    catch (Exception ex)
    {
        log.Success = false; log.ErrorMessage = SafeSmsError(ex);
        db.SmsDeliveryLogs.Add(log);
        await db.SaveChangesAsync();
        return (false, null, log.ErrorMessage);
    }
}

static async Task EnsureEstimateSchemaAsync(WorkshopDbContext db, bool sqlite)
{
    var sql = sqlite ? @"
CREATE TABLE IF NOT EXISTS RepairEstimates (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, ReceptionId INTEGER NOT NULL,
 Revision INTEGER NOT NULL, IsCurrent INTEGER NOT NULL, Title TEXT NOT NULL, Note TEXT NULL, Discount NUMERIC NOT NULL, TaxPercent NUMERIC NOT NULL,
 Status INTEGER NOT NULL, PublicTokenHash TEXT NULL, CreatedAt TEXT NOT NULL, SentAt TEXT NULL,
 ExpiresAt TEXT NULL, RespondedAt TEXT NULL, RespondedName TEXT NULL, RespondedMobile TEXT NULL,
 ResponseNote TEXT NULL, SignaturePngBase64 TEXT NULL, SignatureSha256 TEXT NULL,
 SignatureConsent TEXT NULL, SignatureIp TEXT NULL, SignatureUserAgent TEXT NULL,
 InPersonSignatureImageBase64 TEXT NULL, InPersonSignatureContentType TEXT NULL,
 InPersonSignatureSha256 TEXT NULL, InPersonSignatureFileName TEXT NULL, InPersonSignatureAttachedAt TEXT NULL,
 CONSTRAINT UQ_RepairEstimates_Reception_Revision UNIQUE (ReceptionId, Revision),
 CONSTRAINT FK_RepairEstimates_Receptions_ReceptionId FOREIGN KEY (ReceptionId) REFERENCES Receptions(Id) ON DELETE CASCADE);
CREATE INDEX IF NOT EXISTS IX_RepairEstimates_PublicTokenHash ON RepairEstimates(PublicTokenHash);
CREATE TABLE IF NOT EXISTS RepairEstimateLines (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, RepairEstimateId INTEGER NOT NULL, PartId INTEGER NULL,
 Category TEXT NOT NULL, Title TEXT NOT NULL, Quantity INTEGER NOT NULL, UnitPrice NUMERIC NOT NULL,
 CONSTRAINT FK_RepairEstimateLines_RepairEstimates_RepairEstimateId FOREIGN KEY (RepairEstimateId) REFERENCES RepairEstimates(Id) ON DELETE CASCADE);
CREATE INDEX IF NOT EXISTS IX_RepairEstimateLines_RepairEstimateId ON RepairEstimateLines(RepairEstimateId);" : @"
IF OBJECT_ID(N'dbo.RepairEstimates', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.RepairEstimates (
  Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_RepairEstimates PRIMARY KEY,
  ReceptionId int NOT NULL, Revision int NOT NULL, IsCurrent bit NOT NULL,
  Title nvarchar(120) NOT NULL, Note nvarchar(1000) NULL,
  Discount decimal(18,0) NOT NULL, TaxPercent decimal(5,2) NOT NULL, Status int NOT NULL,
  PublicTokenHash nvarchar(64) NULL, CreatedAt datetime2 NOT NULL, SentAt datetime2 NULL,
  ExpiresAt datetime2 NULL, RespondedAt datetime2 NULL, RespondedName nvarchar(120) NULL,
  RespondedMobile nvarchar(30) NULL, ResponseNote nvarchar(1000) NULL,
  SignaturePngBase64 nvarchar(max) NULL, SignatureSha256 nvarchar(64) NULL,
  SignatureConsent nvarchar(2000) NULL, SignatureIp nvarchar(64) NULL, SignatureUserAgent nvarchar(500) NULL,
  InPersonSignatureImageBase64 nvarchar(max) NULL, InPersonSignatureContentType nvarchar(50) NULL,
  InPersonSignatureSha256 nvarchar(64) NULL, InPersonSignatureFileName nvarchar(255) NULL, InPersonSignatureAttachedAt datetime2 NULL,
  CONSTRAINT UQ_RepairEstimates_Reception_Revision UNIQUE (ReceptionId, Revision),
  CONSTRAINT FK_RepairEstimates_Receptions_ReceptionId FOREIGN KEY (ReceptionId) REFERENCES dbo.Receptions(Id) ON DELETE CASCADE);
 CREATE INDEX IX_RepairEstimates_PublicTokenHash ON dbo.RepairEstimates(PublicTokenHash);
END;
IF OBJECT_ID(N'dbo.RepairEstimateLines', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.RepairEstimateLines (
  Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_RepairEstimateLines PRIMARY KEY,
  RepairEstimateId int NOT NULL, PartId int NULL, Category nvarchar(40) NOT NULL, Title nvarchar(200) NOT NULL,
  Quantity int NOT NULL, UnitPrice decimal(18,0) NOT NULL,
  CONSTRAINT FK_RepairEstimateLines_RepairEstimates_RepairEstimateId FOREIGN KEY (RepairEstimateId) REFERENCES dbo.RepairEstimates(Id) ON DELETE CASCADE);
 CREATE INDEX IX_RepairEstimateLines_RepairEstimateId ON dbo.RepairEstimateLines(RepairEstimateId);
END;";
    await db.Database.ExecuteSqlRawAsync(sql);
}

static async Task EnsureWorkshopJobSchemaAsync(WorkshopDbContext db, bool sqlite)
{
    // EnsureCreated برای دیتابیس SQLite قدیمی جدول‌های جدید را اضافه نمی‌کند.
    // SQL Server از همان Migration رسمی AddWorkshopJobs استفاده می‌کند.
    if (!sqlite) return;
    await db.Database.ExecuteSqlRawAsync(@"
CREATE TABLE IF NOT EXISTS WorkshopJobs (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, ReceptionId INTEGER NOT NULL,
 WorkOrderId INTEGER NULL, RepairEstimateId INTEGER NULL, Title TEXT NOT NULL, Note TEXT NULL,
 Status INTEGER NOT NULL, DeferredReason TEXT NULL, SourceJobId INTEGER NULL,
 CreatedAt TEXT NOT NULL, DeferredAt TEXT NULL, TransferredAt TEXT NULL,
 CONSTRAINT FK_WorkshopJobs_Receptions_ReceptionId FOREIGN KEY (ReceptionId) REFERENCES Receptions(Id) ON DELETE RESTRICT,
 CONSTRAINT FK_WorkshopJobs_WorkOrders_WorkOrderId FOREIGN KEY (WorkOrderId) REFERENCES WorkOrders(Id) ON DELETE NO ACTION,
 CONSTRAINT FK_WorkshopJobs_RepairEstimates_RepairEstimateId FOREIGN KEY (RepairEstimateId) REFERENCES RepairEstimates(Id) ON DELETE NO ACTION,
 CONSTRAINT FK_WorkshopJobs_WorkshopJobs_SourceJobId FOREIGN KEY (SourceJobId) REFERENCES WorkshopJobs(Id) ON DELETE NO ACTION);
CREATE TABLE IF NOT EXISTS WorkshopJobLines (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, JobId INTEGER NOT NULL,
 SourceEstimateLineId INTEGER NULL, SourceServiceId INTEGER NULL, SourcePartRequestId INTEGER NULL, PartId INTEGER NULL,
 LineType INTEGER NOT NULL, Category TEXT NOT NULL, Title TEXT NOT NULL, Quantity INTEGER NOT NULL,
 UnitPrice NUMERIC NOT NULL, UnitCostPrice NUMERIC NOT NULL, ActualQuantity INTEGER NOT NULL,
 ActualUnitPrice NUMERIC NOT NULL, ActualUnitCostPrice NUMERIC NOT NULL,
 IsPriceLocked INTEGER NOT NULL, IsTransferredSnapshot INTEGER NOT NULL,
 CONSTRAINT FK_WorkshopJobLines_WorkshopJobs_JobId FOREIGN KEY (JobId) REFERENCES WorkshopJobs(Id) ON DELETE CASCADE);
CREATE INDEX IF NOT EXISTS IX_WorkshopJobs_ReceptionId ON WorkshopJobs(ReceptionId);
CREATE INDEX IF NOT EXISTS IX_WorkshopJobs_WorkOrderId ON WorkshopJobs(WorkOrderId);
CREATE INDEX IF NOT EXISTS IX_WorkshopJobs_RepairEstimateId ON WorkshopJobs(RepairEstimateId);
CREATE INDEX IF NOT EXISTS IX_WorkshopJobs_SourceJobId ON WorkshopJobs(SourceJobId);
CREATE INDEX IF NOT EXISTS IX_WorkshopJobLines_JobId ON WorkshopJobLines(JobId);
CREATE INDEX IF NOT EXISTS IX_WorkshopJobLines_SourcePartRequestId ON WorkshopJobLines(SourcePartRequestId);
CREATE INDEX IF NOT EXISTS IX_WorkshopJobLines_SourceServiceId ON WorkshopJobLines(SourceServiceId);");
}

// سازگاری کالا با مدل خودرو + پیوند جانشین: روی SQLite قدیمی (EnsureCreated) جدول‌ها دستی ساخته می‌شوند.
// روی SQL Server همین ساختار با migration رسمی اضافه می‌شود و این متد فقط نقش ترمیم idempotent را دارد.
static async Task EnsureProductCompatibilitySchemaAsync(WorkshopDbContext db, bool sqlite)
{
    if (sqlite)
    {
        await db.Database.ExecuteSqlRawAsync("""
CREATE TABLE IF NOT EXISTS TotallProductVehicleFits (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, ProductId INTEGER NOT NULL,
 CarKey TEXT NOT NULL, Note TEXT NULL,
 CONSTRAINT FK_TotallProductVehicleFits_TotallProducts_ProductId FOREIGN KEY (ProductId) REFERENCES TotallProducts(Id) ON DELETE CASCADE);
CREATE UNIQUE INDEX IF NOT EXISTS IX_TotallProductVehicleFits_ProductId_CarKey ON TotallProductVehicleFits(ProductId, CarKey);
CREATE INDEX IF NOT EXISTS IX_TotallProductVehicleFits_CarKey ON TotallProductVehicleFits(CarKey);
CREATE TABLE IF NOT EXISTS TotallProductSubstitutes (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, ProductId INTEGER NOT NULL,
 SubstituteProductId INTEGER NOT NULL, IsEquivalent INTEGER NOT NULL, Note TEXT NULL,
 CONSTRAINT FK_TotallProductSubstitutes_TotallProducts_ProductId FOREIGN KEY (ProductId) REFERENCES TotallProducts(Id) ON DELETE CASCADE);
CREATE UNIQUE INDEX IF NOT EXISTS IX_TotallProductSubstitutes_ProductId_SubstituteProductId ON TotallProductSubstitutes(ProductId, SubstituteProductId);
CREATE INDEX IF NOT EXISTS IX_TotallProductSubstitutes_SubstituteProductId ON TotallProductSubstitutes(SubstituteProductId);
""");
        return;
    }
    await db.Database.ExecuteSqlRawAsync("""
IF OBJECT_ID(N'dbo.TotallProductVehicleFits', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.TotallProductVehicleFits (
  Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_TotallProductVehicleFits PRIMARY KEY,
  ProductId int NOT NULL, CarKey nvarchar(60) NOT NULL, Note nvarchar(200) NULL,
  CONSTRAINT FK_TotallProductVehicleFits_TotallProducts_ProductId FOREIGN KEY (ProductId) REFERENCES dbo.TotallProducts(Id) ON DELETE CASCADE);
 CREATE UNIQUE INDEX IX_TotallProductVehicleFits_ProductId_CarKey ON dbo.TotallProductVehicleFits(ProductId, CarKey);
 CREATE INDEX IX_TotallProductVehicleFits_CarKey ON dbo.TotallProductVehicleFits(CarKey);
END;
IF OBJECT_ID(N'dbo.TotallProductSubstitutes', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.TotallProductSubstitutes (
  Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_TotallProductSubstitutes PRIMARY KEY,
  ProductId int NOT NULL, SubstituteProductId int NOT NULL, IsEquivalent bit NOT NULL, Note nvarchar(300) NULL,
  CONSTRAINT FK_TotallProductSubstitutes_TotallProducts_ProductId FOREIGN KEY (ProductId) REFERENCES dbo.TotallProducts(Id) ON DELETE CASCADE);
 CREATE UNIQUE INDEX IX_TotallProductSubstitutes_ProductId_SubstituteProductId ON dbo.TotallProductSubstitutes(ProductId, SubstituteProductId);
 CREATE INDEX IX_TotallProductSubstitutes_SubstituteProductId ON dbo.TotallProductSubstitutes(SubstituteProductId);
END;
""");
}

static async Task EnsureReceptionFollowUpSchemaAsync(WorkshopDbContext db, bool sqlite)
{
    if (sqlite)
    {
        var conn = db.Database.GetDbConnection();
        var wasOpen = conn.State == System.Data.ConnectionState.Open;
        if (!wasOpen) await conn.OpenAsync();
        try
        {
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var read = conn.CreateCommand())
            {
                read.CommandText = "PRAGMA table_info('Receptions')";
                await using var reader = await read.ExecuteReaderAsync();
                while (await reader.ReadAsync()) existing.Add(reader.GetString(1));
            }
            var columns = new Dictionary<string, string>
            {
                ["Type"] = "INTEGER NOT NULL DEFAULT 0",
                ["RelatedReceptionId"] = "INTEGER NULL",
                ["ComebackReason"] = "INTEGER NULL",
                ["ComebackDescription"] = "TEXT NULL"
            };
            foreach (var column in columns.Where(x => !existing.Contains(x.Key)))
            {
                await using var alter = conn.CreateCommand();
                alter.CommandText = $"ALTER TABLE Receptions ADD COLUMN {column.Key} {column.Value}";
                await alter.ExecuteNonQueryAsync();
            }
        }
        finally { if (!wasOpen) await conn.CloseAsync(); }
        await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_Receptions_RelatedReceptionId ON Receptions(RelatedReceptionId);");
        return;
    }

    // Idempotent fallback for existing SQL Server databases; the same change is also recorded as an EF migration.
    await db.Database.ExecuteSqlRawAsync(@"
IF COL_LENGTH('dbo.Receptions', 'Type') IS NULL
    ALTER TABLE dbo.Receptions ADD [Type] int NOT NULL CONSTRAINT DF_Receptions_Type DEFAULT (0);
IF COL_LENGTH('dbo.Receptions', 'RelatedReceptionId') IS NULL
    ALTER TABLE dbo.Receptions ADD RelatedReceptionId int NULL;
IF COL_LENGTH('dbo.Receptions', 'ComebackReason') IS NULL
    ALTER TABLE dbo.Receptions ADD ComebackReason int NULL;
IF COL_LENGTH('dbo.Receptions', 'ComebackDescription') IS NULL
    ALTER TABLE dbo.Receptions ADD ComebackDescription nvarchar(max) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Receptions_RelatedReceptionId' AND object_id = OBJECT_ID('dbo.Receptions'))
    CREATE INDEX IX_Receptions_RelatedReceptionId ON dbo.Receptions(RelatedReceptionId);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Receptions_Receptions_RelatedReceptionId')
    ALTER TABLE dbo.Receptions ADD CONSTRAINT FK_Receptions_Receptions_RelatedReceptionId
        FOREIGN KEY (RelatedReceptionId) REFERENCES dbo.Receptions(Id) ON DELETE NO ACTION;");
}

static async Task EnsureCustomerPortalSchemaAsync(WorkshopDbContext db, bool sqlite)
{
    // EnsureCreated روی دیتابیس SQLite قدیمی جدول‌های تازه را نمی‌سازد.
    // Migration رسمی SQL Server جداگانه/در اختیار تیم انتشار است؛ این اسکریپت فقط برای SQLite توسعه است.
    if (!sqlite) return;
    await db.Database.ExecuteSqlRawAsync(@"
CREATE TABLE IF NOT EXISTS CustomerPortalOtps (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, CustomerId INTEGER NOT NULL,
 OtpCodeHash TEXT NULL, OtpSalt TEXT NULL, OtpExpiresAt TEXT NULL, OtpSentAt TEXT NULL,
 OtpWindowStartedAt TEXT NULL, OtpSendCount INTEGER NOT NULL DEFAULT 0,
 OtpAttempts INTEGER NOT NULL DEFAULT 0, CreatedAt TEXT NOT NULL, UpdatedAt TEXT NULL,
 CONSTRAINT UQ_CustomerPortalOtps_CustomerId UNIQUE (CustomerId),
 CONSTRAINT FK_CustomerPortalOtps_Customers_CustomerId FOREIGN KEY (CustomerId) REFERENCES Customers(Id) ON DELETE NO ACTION);
CREATE TABLE IF NOT EXISTS CustomerPortalSessions (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, CustomerId INTEGER NOT NULL,
 TokenHash TEXT NOT NULL, CreatedAt TEXT NOT NULL, ExpiresAt TEXT NOT NULL,
 LastSeenAt TEXT NULL, RevokedAt TEXT NULL,
 CONSTRAINT FK_CustomerPortalSessions_Customers_CustomerId FOREIGN KEY (CustomerId) REFERENCES Customers(Id) ON DELETE NO ACTION);
CREATE INDEX IF NOT EXISTS IX_CustomerPortalSessions_TokenHash ON CustomerPortalSessions(TokenHash);
CREATE INDEX IF NOT EXISTS IX_CustomerPortalSessions_ExpiresAt ON CustomerPortalSessions(ExpiresAt);
CREATE TABLE IF NOT EXISTS ServiceAppointments (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, CustomerId INTEGER NOT NULL, VehicleId INTEGER NOT NULL,
 StartAt TEXT NOT NULL, EndAt TEXT NOT NULL, Title TEXT NOT NULL, Note TEXT NULL,
 Status INTEGER NOT NULL, CreatedAt TEXT NOT NULL, UpdatedAt TEXT NULL,
 CONSTRAINT FK_ServiceAppointments_Customers_CustomerId FOREIGN KEY (CustomerId) REFERENCES Customers(Id) ON DELETE NO ACTION,
 CONSTRAINT FK_ServiceAppointments_Vehicles_VehicleId FOREIGN KEY (VehicleId) REFERENCES Vehicles(Id) ON DELETE NO ACTION);
CREATE INDEX IF NOT EXISTS IX_ServiceAppointments_StartAt ON ServiceAppointments(StartAt);
CREATE INDEX IF NOT EXISTS IX_ServiceAppointments_CustomerId ON ServiceAppointments(CustomerId);");
}

static async Task EnsureShortageDeclineSchemaAsync(WorkshopDbContext db, bool sqlite)
{
    // ستون‌های «انصراف مشتری» در پروندهٔ کسری؛ هم SQLite (EnsureCreated) و هم SQL Server را پوشش می‌دهد.
    if (sqlite)
    {
        var conn = db.Database.GetDbConnection();
        var wasOpen = conn.State == System.Data.ConnectionState.Open;
        if (!wasOpen) await conn.OpenAsync();
        try
        {
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var read = conn.CreateCommand())
            {
                read.CommandText = "PRAGMA table_info('PartShortages')";
                await using var reader = await read.ExecuteReaderAsync();
                while (await reader.ReadAsync()) existing.Add(reader.GetString(1));
            }
            foreach (var column in new Dictionary<string, string>
                     { ["DeclinedAt"] = "TEXT NULL", ["DeclineNote"] = "TEXT NULL" }.Where(x => !existing.Contains(x.Key)))
            {
                await using var alter = conn.CreateCommand();
                alter.CommandText = $"ALTER TABLE PartShortages ADD COLUMN {column.Key} {column.Value}";
                await alter.ExecuteNonQueryAsync();
            }
        }
        finally { if (!wasOpen) await conn.CloseAsync(); }
        return;
    }

    await db.Database.ExecuteSqlRawAsync(@"
IF COL_LENGTH('dbo.PartShortages', 'DeclinedAt') IS NULL
    ALTER TABLE dbo.PartShortages ADD DeclinedAt datetime2 NULL;
IF COL_LENGTH('dbo.PartShortages', 'DeclineNote') IS NULL
    ALTER TABLE dbo.PartShortages ADD DeclineNote nvarchar(500) NULL;");
}

static async Task EnsureEstimateOtpColumnsAsync(WorkshopDbContext db)
{
    var conn = db.Database.GetDbConnection();
    // برخی میزبان‌ها (ازجمله تست‌های در-memory) اتصال اشتراکى می‌دهند؛ بستن آن
    // دیتابیس را از بین می‌برد. فقط اتصالی را ببند که خودمان باز کرده‌ایم.
    var wasOpen = conn.State == System.Data.ConnectionState.Open;
    if (!wasOpen) await conn.OpenAsync();
    try
    {
        async Task AddMissingColumns(string table, IReadOnlyDictionary<string, string> columns)
        {
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var read = conn.CreateCommand())
            {
                read.CommandText = $"PRAGMA table_info('{table}')";
                await using var reader = await read.ExecuteReaderAsync();
                while (await reader.ReadAsync()) existing.Add(reader.GetString(1));
            }
            foreach (var column in columns.Where(x => !existing.Contains(x.Key)))
            {
                await using var alter = conn.CreateCommand();
                alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column.Key} {column.Value}";
                await alter.ExecuteNonQueryAsync();
            }
        }

        await AddMissingColumns("RepairEstimates", new Dictionary<string, string>
        {
            ["OtpCodeHash"] = "TEXT NULL", ["OtpSalt"] = "TEXT NULL", ["OtpSentAt"] = "TEXT NULL",
            ["OtpExpiresAt"] = "TEXT NULL", ["OtpWindowStartedAt"] = "TEXT NULL",
            ["OtpSendCount"] = "INTEGER NOT NULL DEFAULT 0", ["OtpAttempts"] = "INTEGER NOT NULL DEFAULT 0",
            ["OtpVerifiedAt"] = "TEXT NULL", ["OtpProofHash"] = "TEXT NULL", ["OtpProofExpiresAt"] = "TEXT NULL",
            ["ReminderAttemptedAt"] = "TEXT NULL",
            ["InPersonSignatureImageBase64"] = "TEXT NULL", ["InPersonSignatureContentType"] = "TEXT NULL",
            ["InPersonSignatureSha256"] = "TEXT NULL", ["InPersonSignatureFileName"] = "TEXT NULL",
            ["InPersonSignatureAttachedAt"] = "TEXT NULL"
        });
        await AddMissingColumns("RepairEstimateLines", new Dictionary<string, string>
        {
            ["PartId"] = "INTEGER NULL"
        });
    }
    finally { if (!wasOpen) await conn.CloseAsync(); }
}

static async Task EnsureSmsSchemaAsync(WorkshopDbContext db)
{
    await db.Database.ExecuteSqlRawAsync(@"
CREATE TABLE IF NOT EXISTS SmsGatewaySettings (
 Id INTEGER NOT NULL PRIMARY KEY, Enabled INTEGER NOT NULL, SenderNumber TEXT NOT NULL,
 VerifyTemplate TEXT NOT NULL, EstimateReminderHours INTEGER NOT NULL, UpdatedAt TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS SmsDeliveryLogs (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, ReceptionId INTEGER NULL, EstimateId INTEGER NULL,
 MessageType TEXT NOT NULL, MaskedPhone TEXT NOT NULL, Success INTEGER NOT NULL,
 ProviderMessageId TEXT NULL, ErrorMessage TEXT NULL, AttemptedAt TEXT NOT NULL);
CREATE INDEX IF NOT EXISTS IX_SmsDeliveryLogs_AttemptedAt ON SmsDeliveryLogs(AttemptedAt);
CREATE INDEX IF NOT EXISTS IX_RepairEstimates_ExpiresAt ON RepairEstimates(ExpiresAt);");
}

static async Task<RepairEstimate?> FindEstimateByTokenAsync(WorkshopDbContext db, string token)
{
    if (string.IsNullOrWhiteSpace(token) || token.Length > 100) return null;
    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    return await db.RepairEstimates.Include(e => e.Lines).Include(e => e.Reception!).ThenInclude(r => r.Vehicle)
        .Include(e => e.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .FirstOrDefaultAsync(e => e.PublicTokenHash == hash);
}

static async Task<RepairEstimateDto> LoadEstimateAsync(WorkshopDbContext db, int id)
{
    var e = await db.RepairEstimates.AsNoTracking().Include(x => x.Lines)
        .Include(x => x.Reception!).ThenInclude(r => r.Vehicle)
        .Include(x => x.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .FirstAsync(x => x.Id == id);
    return new RepairEstimateDto
    {
        Id = e.Id, ReceptionId = e.ReceptionId, Revision = e.Revision, ReceptionNumber = e.Reception?.ReceptionNumber ?? "",
        PlateNumber = e.Reception?.Vehicle?.PlateNumber ?? "", VehicleTitle = $"{e.Reception?.Vehicle?.Brand} {e.Reception?.Vehicle?.Model}".Trim(),
        OwnerName = e.Reception?.ReceivedByCustomer?.FullName ?? "", OwnerMobile = e.Reception?.ReceivedByCustomer?.Mobile ?? "",
        Title = e.Title, Note = e.Note, Discount = e.Discount, TaxPercent = e.TaxPercent,
        Status = e.Status == EstimateStatus.Sent && e.ExpiresAt <= DateTime.UtcNow ? EstimateStatus.Expired : e.Status,
        CreatedAt = e.CreatedAt, SentAt = e.SentAt, ExpiresAt = e.ExpiresAt, RespondedAt = e.RespondedAt,
        RespondedName = e.RespondedName, RespondedMobile = e.RespondedMobile, ResponseNote = e.ResponseNote,
        SignatureDataUrl = e.SignaturePngBase64 is null ? null : "data:image/png;base64," + e.SignaturePngBase64,
        SignatureSha256 = e.SignatureSha256, SignatureConsent = e.SignatureConsent,
        SignatureIp = e.SignatureIp, SignatureUserAgent = e.SignatureUserAgent,
        InPersonSignatureDataUrl = e.InPersonSignatureImageBase64 is null ? null : $"data:{e.InPersonSignatureContentType ?? "image/png"};base64,{e.InPersonSignatureImageBase64}",
        InPersonSignatureSha256 = e.InPersonSignatureSha256, InPersonSignatureFileName = e.InPersonSignatureFileName,
        InPersonSignatureAttachedAt = e.InPersonSignatureAttachedAt,
        Lines = e.Lines.OrderBy(x => x.Id).Select(x => new EstimateLineDto { Id = x.Id, PartId = x.PartId, DviInspectionItemId = x.DviInspectionItemId, Category = x.Category, Title = x.Title, Quantity = x.Quantity, UnitPrice = x.UnitPrice }).ToList(),
        SubTotal = e.SubTotal, TaxAmount = e.TaxAmount, GrandTotal = e.GrandTotal
    };
}

static async Task<PublicEstimateDto> LoadPublicEstimateAsync(WorkshopDbContext db, RepairEstimate e)
{
    if (e.Reception is null || e.Lines.Count == 0)
        e = await db.RepairEstimates.AsNoTracking().Include(x => x.Lines)
            .Include(x => x.Reception!).ThenInclude(r => r.Vehicle)
            .Include(x => x.Reception!).ThenInclude(r => r.ReceivedByCustomer)
            .FirstAsync(x => x.Id == e.Id);
    var mobile = e.Reception?.ReceivedByCustomer?.Mobile ?? "";
    var masked = mobile.Length < 4 ? "••••" : new string('•', Math.Max(0, mobile.Length - 4)) + mobile[^4..];
    return new PublicEstimateDto
    {
        Revision = e.Revision, ReceptionNumber = e.Reception?.ReceptionNumber ?? "", PlateNumber = e.Reception?.Vehicle?.PlateNumber ?? "",
        VehicleTitle = $"{e.Reception?.Vehicle?.Brand} {e.Reception?.Vehicle?.Model}".Trim(),
        OwnerName = e.Reception?.ReceivedByCustomer?.FullName ?? "", MaskedMobile = masked,
        Title = e.Title, Note = e.Note, Status = e.Status, SentAt = e.SentAt ?? e.CreatedAt,
        ExpiresAt = e.ExpiresAt, RespondedAt = e.RespondedAt, RespondedName = e.RespondedName,
        ResponseNote = e.ResponseNote, Discount = e.Discount, TaxPercent = e.TaxPercent,
        Lines = e.Lines.OrderBy(x => x.Id).Select(x => new EstimateLineDto { PartId = x.PartId, DviInspectionItemId = x.DviInspectionItemId, Category = x.Category, Title = x.Title, Quantity = x.Quantity, UnitPrice = x.UnitPrice }).ToList(),
        SubTotal = e.SubTotal, TaxAmount = e.TaxAmount, GrandTotal = e.GrandTotal
    };
}

public record TransferOwnershipRequest(string NewOwnerFullName, string NewOwnerMobile, string? Note);
public record StatusChangeRequest(ReceptionStatus Status);

// برای تست‌های یکپارچه (WebApplicationFactory)
public partial class Program { }
