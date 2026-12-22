using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AutoWorkshop.Api.Services;
using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

/// <summary>
/// Endpointهای Portal مشتری و نوبت‌ها. توکن جلسه و OTP در دیتابیس فقط Hash می‌شوند.
/// وب‌سایت با کوکی HttpOnly توکن را به این endpointها می‌فرستد؛ کلید سرویس API همچنان لازم است.
/// </summary>
public static class CustomerPortalEndpoints
{
    private static readonly TimeZoneInfo TehranZone = GetTehranZone();

    public static IEndpointRouteBuilder MapCustomerPortalEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/portal/otp/send", SendOtpAsync);
        app.MapPost("/api/portal/otp/verify", VerifyOtpAsync);
        app.MapGet("/api/portal/session", GetSessionAsync);
        app.MapGet("/api/portal/overview", GetOverviewAsync);
        app.MapPost("/api/portal/appointments", CreateAppointmentAsync);
        app.MapPost("/api/portal/appointments/{id:int}/cancel", CancelAppointmentAsync);
        app.MapPost("/api/portal/logout", LogoutAsync);

        // مدیریت نوبت برای نقش‌های پذیرش/مدیر؛ وب نقش فعلی را در هدر می‌فرستد.
        app.MapGet("/api/appointments", ListAppointmentsAsync);
        app.MapPut("/api/appointments/{id:int}/status", SetAppointmentStatusAsync);
        return app;
    }

    private static async Task<IResult> SendOtpAsync(
        PortalOtpRequest req, WorkshopDbContext db, ISmsSender sms,
        IConfiguration config, IWebHostEnvironment env, ILogger<Program> logger)
    {
        var raw = req.Mobile?.Trim() ?? "";
        var customer = await FindCustomerAsync(db, raw);
        if (customer is null || !await IsPortalRegisteredAsync(db, customer.Id))
        {
            // پاسخ عمومی یکسان برای شماره‌های ثبت‌نشده و ثبت‌شده؛ Sent به معنای پذیرش
            // درخواست است، نه اینکه حتماً پیامک به یک شمارهٔ واقعی ارسال شده باشد.
            return Results.Ok(new SendPortalOtpResult { MaskedMobile = MaskForResponse(raw), Sent = true });
        }

        var receptor = NormalizeMobileOrNull(customer.Mobile) ?? NormalizeMobileOrNull(raw);
        if (receptor is null)
            return Results.BadRequest(new { message = "شمارهٔ همراه مشتری برای ارسال کد معتبر نیست." });

        var now = DateTime.UtcNow;
        var challenge = await db.CustomerPortalOtps.FirstOrDefaultAsync(x => x.CustomerId == customer.Id);
        if (challenge is null)
        {
            challenge = new CustomerPortalOtp { CustomerId = customer.Id, CreatedAt = now };
            db.CustomerPortalOtps.Add(challenge);
        }

        var cooldown = Math.Clamp(config.GetValue("Otp:CooldownSeconds", 60), 30, 300);
        if (challenge.OtpSentAt is not null && now - challenge.OtpSentAt.Value < TimeSpan.FromSeconds(cooldown))
            return Results.BadRequest(new { message = "برای ارسال مجدد کد، کمی صبر کنید." });
        if (challenge.OtpWindowStartedAt is null || now - challenge.OtpWindowStartedAt.Value >= TimeSpan.FromHours(1))
        {
            challenge.OtpWindowStartedAt = now;
            challenge.OtpSendCount = 0;
        }
        if (challenge.OtpSendCount >= Math.Clamp(config.GetValue("Otp:MaxSendsPerHour", 3), 1, 5))
            return Results.BadRequest(new { message = "سقف ارسال کد برای این شماره تمام شده است؛ یک ساعت دیگر تلاش کنید." });

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        challenge.OtpSalt = salt;
        challenge.OtpCodeHash = HashOtp(code, salt);
        challenge.OtpExpiresAt = now.AddMinutes(Math.Clamp(config.GetValue("Otp:CodeLifetimeMinutes", 5), 2, 10));
        challenge.OtpSentAt = now;
        challenge.OtpAttempts = 0;
        challenge.OtpSendCount++;
        challenge.UpdatedAt = now;
        await db.SaveChangesAsync();

        try
        {
            var providerMessageId = await sms.SendOtpAsync(receptor, code);
            db.SmsDeliveryLogs.Add(new SmsDeliveryLog
            {
                MessageType = "ورود به Portal مشتری", MaskedPhone = ConsoleSmsSender.MaskPhone(receptor),
                ProviderMessageId = providerMessageId, Success = true, AttemptedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError("Portal OTP delivery failed for customer {CustomerId}; {ErrorType}", customer.Id, ex.GetType().Name);
            db.SmsDeliveryLogs.Add(new SmsDeliveryLog
            {
                MessageType = "ورود به Portal مشتری", MaskedPhone = ConsoleSmsSender.MaskPhone(receptor),
                Success = false, ErrorMessage = SafeSmsError(ex), AttemptedAt = DateTime.UtcNow
            });
            challenge.OtpCodeHash = null;
            challenge.OtpSalt = null;
            challenge.OtpExpiresAt = null;
            await db.SaveChangesAsync();
            return Results.Json(new { message = "ارسال پیامک ناموفق بود؛ تنظیمات پیامک را بررسی کنید یا بعداً تلاش کنید." },
                statusCode: StatusCodes.Status502BadGateway);
        }

        return Results.Ok(new SendPortalOtpResult
        {
            MaskedMobile = ConsoleSmsSender.MaskPhone(receptor), Sent = true,
            DebugCode = env.IsDevelopment() && sms is ConsoleSmsSender ? code : null
        });
    }

    private static async Task<IResult> VerifyOtpAsync(
        PortalOtpVerifyRequest req, WorkshopDbContext db, IConfiguration config)
    {
        var customer = await FindCustomerAsync(db, req.Mobile?.Trim() ?? "");
        if (customer is null || !await IsPortalRegisteredAsync(db, customer.Id))
            return Results.BadRequest(new { message = "شماره یا کد تأیید معتبر نیست." });
        var challenge = await db.CustomerPortalOtps.FirstOrDefaultAsync(x => x.CustomerId == customer.Id);
        if (challenge?.OtpCodeHash is null || challenge.OtpSalt is null || challenge.OtpExpiresAt <= DateTime.UtcNow)
            return Results.BadRequest(new { message = "کد منقضی شده یا درخواست کد نداده‌اید؛ کد تازه بگیرید." });
        if (challenge.OtpAttempts >= Math.Clamp(config.GetValue("Otp:MaxAttempts", 5), 3, 8))
            return Results.BadRequest(new { message = "تعداد تلاش ناموفق بیش از حد مجاز است؛ کد تازه بگیرید." });

        var code = new string(IranianPlate.NormalizeDigits(req.Code ?? "").Where(char.IsAsciiDigit).ToArray());
        var suppliedHash = HashOtp(code, challenge.OtpSalt);
        var valid = code.Length == 6 && CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(challenge.OtpCodeHash), Convert.FromHexString(suppliedHash));
        if (!valid)
        {
            challenge.OtpAttempts++;
            if (challenge.OtpAttempts >= Math.Clamp(config.GetValue("Otp:MaxAttempts", 5), 3, 8))
            {
                challenge.OtpCodeHash = null;
                challenge.OtpSalt = null;
                challenge.OtpExpiresAt = null;
            }
            challenge.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.BadRequest(new { message = "کد تأیید نادرست است." });
        }

        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var session = new CustomerPortalSession
        {
            CustomerId = customer.Id,
            TokenHash = HashToken(token),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(Math.Clamp(config.GetValue("Portal:SessionHours", 8), 1, 24))
        };
        db.CustomerPortalSessions.Add(session);
        challenge.OtpCodeHash = null;
        challenge.OtpSalt = null;
        challenge.OtpExpiresAt = null;
        challenge.OtpAttempts = 0;
        challenge.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return Results.Ok(new VerifyPortalOtpResult
        {
            SessionToken = token, ExpiresAt = session.ExpiresAt, Customer = ToCustomerDto(customer)
        });
    }

    private static async Task<IResult> GetSessionAsync(HttpContext ctx, WorkshopDbContext db)
    {
        var session = await GetValidSessionAsync(ctx, db);
        if (session is null) return UnauthorizedPortal();
        return Results.Ok(ToSessionDto(session));
    }

    private static async Task<IResult> GetOverviewAsync(
        HttpContext ctx, WorkshopDbContext db, IConfiguration config)
    {
        var session = await GetValidSessionAsync(ctx, db);
        if (session is null) return UnauthorizedPortal();
        return Results.Ok(await BuildOverviewAsync(db, session.CustomerId, config));
    }

    private static async Task<IResult> LogoutAsync(HttpContext ctx, WorkshopDbContext db)
    {
        var session = await GetValidSessionAsync(ctx, db);
        if (session is null) return UnauthorizedPortal();
        session.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Results.Ok(new { revoked = true });
    }

    private static async Task<IResult> CreateAppointmentAsync(
        HttpContext ctx, CreatePortalAppointmentRequest req, WorkshopDbContext db, IConfiguration config)
    {
        var session = await GetValidSessionAsync(ctx, db);
        if (session is null) return UnauthorizedPortal();
        if (req.VehicleId <= 0)
            return Results.BadRequest(new { message = "خودرو را انتخاب کنید." });
        var ownsVehicle = await db.VehicleOwnerships.AsNoTracking().AnyAsync(o =>
            o.VehicleId == req.VehicleId && o.CustomerId == session.CustomerId && o.ToDate == null);
        if (!ownsVehicle)
            return Results.Json(new { message = "این خودرو در مالکیت جاری شما نیست." }, statusCode: StatusCodes.Status403Forbidden);

        var title = string.IsNullOrWhiteSpace(req.Title) ? "نوبت سرویس" : req.Title.Trim();
        if (title.Length > 200) title = title[..200];
        var note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        if (note?.Length > 1000) note = note[..1000];
        var start = NormalizeUtc(req.StartAt);
        var slotMinutes = GetSlotMinutes(config);
        var vehicle = await db.Vehicles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == req.VehicleId);
        if (vehicle is null) return Results.NotFound();

        // Serializable + بازبینی همپوشانی داخل همان تراکنش، از رزرو همزمان دو مشتری جلوگیری می‌کند.
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var slots = await GetAvailableSlotsAsync(db, config);
        if (!slots.Any(s => s.StartAt == start))
            return Results.BadRequest(new { message = "این بازه دیگر آزاد نیست یا در ساعات کاری نیست؛ یک بازهٔ دیگر انتخاب کنید." });
        var appointment = new ServiceAppointment
        {
            CustomerId = session.CustomerId, VehicleId = vehicle.Id,
            StartAt = start, EndAt = start.AddMinutes(slotMinutes),
            Title = title, Note = note, Status = AppointmentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        db.ServiceAppointments.Add(appointment);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Results.Created($"/api/portal/appointments/{appointment.Id}",
            ToAppointmentDto(appointment, vehicle, session.Customer, DateTime.UtcNow));
    }

    private static async Task<IResult> CancelAppointmentAsync(
        HttpContext ctx, int id, WorkshopDbContext db)
    {
        var session = await GetValidSessionAsync(ctx, db);
        if (session is null) return UnauthorizedPortal();
        var appointment = await db.ServiceAppointments.Include(a => a.Vehicle).Include(a => a.Customer)
            .FirstOrDefaultAsync(a => a.Id == id && a.CustomerId == session.CustomerId);
        if (appointment is null) return Results.NotFound();
        if (appointment.Status is not (AppointmentStatus.Pending or AppointmentStatus.Confirmed))
            return Results.BadRequest(new { message = "این نوبت قابل لغو نیست." });
        if (appointment.StartAt <= DateTime.UtcNow)
            return Results.BadRequest(new { message = "برای لغو نوبت گذشته با تعمیرگاه تماس بگیرید." });
        appointment.Status = AppointmentStatus.Cancelled;
        appointment.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Results.Ok(ToAppointmentDto(appointment, appointment.Vehicle, appointment.Customer, DateTime.UtcNow));
    }

    private static async Task<IResult> ListAppointmentsAsync(HttpContext ctx, WorkshopDbContext db)
    {
        if (!await IsStaffAsync(ctx, db)) return StaffForbidden();
        var list = await db.ServiceAppointments.AsNoTracking().Include(a => a.Vehicle).Include(a => a.Customer)
            .OrderByDescending(a => a.StartAt).ToListAsync();
        return Results.Ok(list.Select(a => ToAppointmentDto(a, a.Vehicle, a.Customer, DateTime.UtcNow)).ToList());
    }

    private static async Task<IResult> SetAppointmentStatusAsync(
        HttpContext ctx, int id, SetAppointmentStatusRequest req, WorkshopDbContext db)
    {
        if (!await IsStaffAsync(ctx, db)) return StaffForbidden();
        if (!Enum.IsDefined(req.Status))
            return Results.BadRequest(new { message = "وضعیت نوبت معتبر نیست." });
        var appointment = await db.ServiceAppointments.Include(a => a.Vehicle).Include(a => a.Customer)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (appointment is null) return Results.NotFound();
        if (appointment.Status is AppointmentStatus.Cancelled or AppointmentStatus.Completed)
            return Results.BadRequest(new { message = "وضعیت این نوبت بسته شده و قابل تغییر نیست." });
        if (req.Status == AppointmentStatus.Pending)
            return Results.BadRequest(new { message = "وضعیت در انتظار برای تغییر دستی معتبر نیست." });
        if (req.Status == AppointmentStatus.Completed && appointment.Status != AppointmentStatus.Confirmed)
            return Results.BadRequest(new { message = "ابتدا نوبت را تأیید کنید، سپس completion را ثبت کنید." });
        if (req.Status == AppointmentStatus.Confirmed && appointment.Status != AppointmentStatus.Pending)
            return Results.BadRequest(new { message = "این نوبت قبلاً تأیید شده است." });
        appointment.Status = req.Status;
        appointment.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Results.Ok(ToAppointmentDto(appointment, appointment.Vehicle, appointment.Customer, DateTime.UtcNow));
    }

    private static async Task<PortalOverviewDto> BuildOverviewAsync(
        WorkshopDbContext db, int customerId, IConfiguration config)
    {
        var customer = await db.Customers.AsNoTracking().FirstAsync(c => c.Id == customerId);
        var ownedIds = await db.VehicleOwnerships.AsNoTracking()
            .Where(o => o.CustomerId == customerId && o.ToDate == null)
            .Select(o => o.VehicleId).Distinct().ToListAsync();
        // سابقهٔ پذیرش‌هایی که به نام مشتری ثبت شده‌اند هم قابل مشاهده است؛ حتی اگر خودرو بعداً واگذار شده باشد.
        var receptions = await db.Receptions.AsNoTracking()
            .Include(r => r.Vehicle).Include(r => r.DamageMarkers).Include(r => r.QualityControls)
            .Include(r => r.WorkOrders).ThenInclude(w => w.WorkStation)
            .Include(r => r.WorkOrders).ThenInclude(w => w.Technician)
            .Include(r => r.WorkOrders).ThenInclude(w => w.Services)
            .Include(r => r.WorkOrders).ThenInclude(w => w.PartRequests).ThenInclude(pr => pr.Part)
            .Where(r => ownedIds.Contains(r.VehicleId) || r.ReceivedByCustomerId == customerId)
            .OrderByDescending(r => r.EntryAt).ToListAsync();
        var receptionIds = receptions.Select(r => r.Id).Distinct().ToList();
        var visibleVehicleIds = ownedIds.Concat(receptions.Select(r => r.VehicleId)).Distinct().ToList();
        var vehicles = await db.Vehicles.AsNoTracking().Where(v => visibleVehicleIds.Contains(v.Id)).ToListAsync();
        var estimates = await db.RepairEstimates.AsNoTracking().Include(e => e.Lines)
            .Include(e => e.Reception!).ThenInclude(r => r.Vehicle)
            .Where(e => e.Status != EstimateStatus.Draft && receptionIds.Contains(e.ReceptionId))
            .OrderByDescending(e => e.CreatedAt).ToListAsync();
        var invoices = await db.Invoices.AsNoTracking().Include(i => i.Lines)
            .Include(i => i.Reception!).ThenInclude(r => r.Vehicle)
            .Where(i => receptionIds.Contains(i.ReceptionId))
            .OrderByDescending(i => i.IssuedAt).ToListAsync();
        var appointments = await db.ServiceAppointments.AsNoTracking().Include(a => a.Vehicle).Include(a => a.Customer)
            .Where(a => a.CustomerId == customerId).OrderByDescending(a => a.StartAt).ToListAsync();

        var now = DateTime.UtcNow;
        var receptionDtos = receptions.Select(r => ToReceptionDto(r)).ToList();
        return new PortalOverviewDto
        {
            Customer = ToCustomerDto(customer), ServerTimeUtc = now,
            Vehicles = vehicles.Select(v => new PortalVehicleDto
            {
                Id = v.Id, PlateNumber = v.PlateNumber, Vin = v.Vin, Brand = v.Brand, Model = v.Model,
                ProductionYear = v.ProductionYear, Color = v.Color,
                LastMileageKm = receptionDtos.Where(r => r.VehicleId == v.Id).OrderByDescending(r => r.EntryAt).FirstOrDefault()?.MileageKm,
                ReceptionCount = receptionDtos.Count(r => r.VehicleId == v.Id), CanBook = ownedIds.Contains(v.Id)
            }).ToList(),
            Receptions = receptionDtos,
            Estimates = estimates.Select(ToEstimateDto).ToList(),
            Invoices = invoices.Select(ToInvoiceDto).ToList(),
            Appointments = appointments.Select(a => ToAppointmentDto(a, a.Vehicle, a.Customer, now)).ToList(),
            AvailableSlots = await GetAvailableSlotsAsync(db, config)
        };
    }

    private static async Task<Customer?> FindCustomerAsync(WorkshopDbContext db, string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var normalized = NormalizeMobileOrNull(raw);
        var customer = await db.Customers.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Mobile == raw || (normalized != null && c.Mobile == normalized));
        if (customer is not null || normalized is null) return customer;
        // داده‌های قدیمی ممکن است با ارقام فارسی یا +98 ذخیره شده باشند.
        var candidates = await db.Customers.AsNoTracking().ToListAsync();
        return candidates.FirstOrDefault(c => NormalizeMobileOrNull(c.Mobile) == normalized);
    }

    /// <summary>Portal فقط برای مشتری‌ای است که حداقل یک پذیرش به نام او ثبت شده یا خودروی او در پذیرش بوده است.</summary>
    private static async Task<bool> IsPortalRegisteredAsync(WorkshopDbContext db, int customerId)
    {
        if (await db.Receptions.AsNoTracking().AnyAsync(r => r.ReceivedByCustomerId == customerId)) return true;
        var ownedVehicleIds = db.VehicleOwnerships.AsNoTracking()
            .Where(o => o.CustomerId == customerId && o.ToDate == null).Select(o => o.VehicleId);
        return await db.Receptions.AsNoTracking().AnyAsync(r => ownedVehicleIds.Contains(r.VehicleId));
    }

    private static async Task<CustomerPortalSession?> GetValidSessionAsync(HttpContext ctx, WorkshopDbContext db)
    {
        var token = ctx.Request.Headers[CustomerPortalDefaults.SessionHeaderName].ToString();
        if (string.IsNullOrWhiteSpace(token) || token.Length > 200) return null;
        var hash = HashToken(token);
        return await db.CustomerPortalSessions.Include(s => s.Customer)
            .FirstOrDefaultAsync(s => s.TokenHash == hash && s.RevokedAt == null && s.ExpiresAt > DateTime.UtcNow);
    }

    private static IResult UnauthorizedPortal() =>
        Results.Json(new { message = "جلسهٔ مشتری معتبر نیست یا deactivated شده است." }, statusCode: StatusCodes.Status401Unauthorized);

    private static async Task<bool> IsStaffAsync(HttpContext ctx, WorkshopDbContext db)
    {
        // هدر نقش برای audit استفاده می‌شود؛ مجوز واقعی از کاربر فعال موجود در دیتابیس خوانده می‌شود.
        var username = ctx.Request.Headers["X-Acting-User"].ToString();
        if (string.IsNullOrWhiteSpace(username)) return false;
        var user = await db.AppUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Username == username && u.IsActive);
        return user?.Role is UserRole.Admin or UserRole.Receptionist;
    }

    private static IResult StaffForbidden() =>
        Results.Json(new { message = "فقط مدیر سیستم یا مسئول پذیرش می‌تواند نوبت‌ها را مدیریت کند." }, statusCode: StatusCodes.Status403Forbidden);

    private static PortalCustomerDto ToCustomerDto(Customer c) => new()
    {
        FullName = c.FullName, MaskedMobile = MaskForResponse(c.Mobile)
    };

    private static PortalSessionDto ToSessionDto(CustomerPortalSession s) => new()
    {
        CustomerId = s.CustomerId, FullName = s.Customer?.FullName ?? "",
        MaskedMobile = MaskForResponse(s.Customer?.Mobile ?? ""), ExpiresAt = s.ExpiresAt
    };

    private static PortalWorkOrderDto ToPortalWorkOrderDto(WorkOrder workOrder)
    {
        var checklist = ReadWorkOrderChecklist(workOrder.StationChecklistJson);
        return new PortalWorkOrderDto
        {
            Id = workOrder.Id, WorkStationName = workOrder.WorkStation?.Name ?? "",
            TechnicianName = workOrder.TechnicianName ?? workOrder.Technician?.FullName,
            Status = workOrder.Status, ChecklistQcStatus = workOrder.ChecklistQcStatus,
            HasStationChecklist = checklist.Count > 0, ChecklistQcReviewedAt = workOrder.ChecklistQcReviewedAt,
            ReceivedAt = workOrder.ReceivedAt, StartedAt = workOrder.StartedAt, CompletedAt = workOrder.CompletedAt,
            Services = (workOrder.Services ?? new()).OrderBy(s => s.PerformedAt).Select(s => new PortalServiceDto
            {
                ServiceTitle = s.ServiceTitle, Description = s.Description,
                DurationMinutes = s.DurationMinutes, PerformedAt = s.PerformedAt
            }).ToList(),
            ConsumedParts = (workOrder.PartRequests ?? new()).Where(pr => pr.ConsumedQuantity > 0)
                .Select(pr => new PortalConsumedPartDto { PartName = pr.Part?.Name ?? "قطعه", Quantity = pr.ConsumedQuantity }).ToList(),
            ApprovedChecklist = workOrder.ChecklistQcStatus == WorkOrderChecklistQcStatus.Approved
                ? checklist.Where(item => item.Result is WorkChecklistResult.Pass or WorkChecklistResult.NotApplicable)
                    .Select(item => new PortalChecklistItemDto { Title = item.Title, Result = item.Result }).ToList()
                : new()
        };
    }

    private static PortalReceptionDto ToReceptionDto(Reception r) => new()
    {
        Id = r.Id, VehicleId = r.VehicleId, ReceptionNumber = r.ReceptionNumber,
        PlateNumber = r.Vehicle?.PlateNumber ?? "",
        VehicleTitle = r.Vehicle is null ? "" : $"{r.Vehicle.Brand} {r.Vehicle.Model}".Trim(),
        EntryAt = r.EntryAt, ExitAt = r.ExitAt, Status = r.Status, MileageKm = r.MileageKm,
        CustomerDescription = r.CustomerDescription, AccompanyingItems = ParseAccompanyingItems(r.AccompanyingItems),
        WorkOrders = (r.WorkOrders ?? new()).OrderBy(w => w.Id).Select(ToPortalWorkOrderDto).ToList(),

        DamageMarkers = (r.DamageMarkers ?? new()).Select(m => new PortalDamageDto
        {
            BodyPart = m.BodyPart, DamageType = m.DamageType, Severity = m.Severity, Description = m.Description
        }).ToList(),
        QualityControls = (r.QualityControls ?? new()).OrderBy(q => q.InspectedAt).Select(q => new PortalQcDto
        {
            Result = q.Result, InspectedAt = q.InspectedAt
        }).ToList()
    };

    private static PortalEstimateDto ToEstimateDto(RepairEstimate e)
    {
        var lines = (e.Lines ?? new()).OrderBy(l => l.Id).Select(l => new PortalEstimateLineDto
        {
            Category = l.Category, Title = l.Title, Quantity = l.Quantity, UnitPrice = l.UnitPrice
        }).ToList();
        var subTotal = lines.Sum(l => l.LineTotal);
        var tax = Math.Round(Math.Max(0, subTotal - e.Discount) * e.TaxPercent / 100m, 0);
        return new PortalEstimateDto
        {
            Id = e.Id, ReceptionId = e.ReceptionId, ReceptionNumber = e.Reception?.ReceptionNumber ?? "",
            Revision = e.Revision, Title = e.Title, Note = e.Note,
            Status = e.Status == EstimateStatus.Sent && e.ExpiresAt <= DateTime.UtcNow ? EstimateStatus.Expired : e.Status,
            CreatedAt = e.CreatedAt, SentAt = e.SentAt, ExpiresAt = e.ExpiresAt,
            RespondedAt = e.RespondedAt, RespondedName = e.RespondedName,
            SubTotal = subTotal, Discount = e.Discount, TaxPercent = e.TaxPercent,
            TaxAmount = tax, GrandTotal = subTotal - e.Discount + tax, Lines = lines
        };
    }

    private static PortalInvoiceDto ToInvoiceDto(Invoice i)
    {
        var lines = (i.Lines ?? new()).OrderBy(l => l.LineType).ThenBy(l => l.Id).Select(l => new PortalInvoiceLineDto
        {
            LineType = l.LineType, Title = l.Title, Quantity = l.Quantity, UnitPrice = l.UnitPrice
        }).ToList();
        var subTotal = lines.Sum(l => l.LineTotal);
        var tax = Math.Round((subTotal - i.Discount) * i.TaxPercent / 100m);
        return new PortalInvoiceDto
        {
            Id = i.Id, ReceptionId = i.ReceptionId, ReceptionNumber = i.Reception?.ReceptionNumber ?? "",
            InvoiceNumber = i.InvoiceNumber, IssuedAt = i.IssuedAt, IsPaid = i.IsPaid,
            SubTotal = subTotal, Discount = i.Discount, TaxPercent = i.TaxPercent,
            TaxAmount = tax, GrandTotal = subTotal - i.Discount + tax, Lines = lines
        };
    }

    private static PortalAppointmentDto ToAppointmentDto(
        ServiceAppointment a, Vehicle? vehicle, Customer? customer, DateTime now) => new()
    {
        Id = a.Id, CustomerName = customer?.FullName ?? "", VehicleId = a.VehicleId,
        PlateNumber = vehicle?.PlateNumber ?? "",
        VehicleTitle = vehicle is null ? "" : $"{vehicle.Brand} {vehicle.Model}".Trim(),
        StartAt = a.StartAt, EndAt = a.EndAt, Title = a.Title, Note = a.Note, Status = a.Status,
        CreatedAt = a.CreatedAt,
        CanCancel = (a.Status is AppointmentStatus.Pending or AppointmentStatus.Confirmed) && a.StartAt > now
    };

    private static async Task<List<PortalSlotDto>> GetAvailableSlotsAsync(WorkshopDbContext db, IConfiguration config)
    {
        var now = DateTime.UtcNow;
        var days = Math.Clamp(config.GetValue("PortalBooking:DaysAhead", 7), 1, 30);
        var slotMinutes = GetSlotMinutes(config);
        var openHour = Math.Clamp(config.GetValue("PortalBooking:OpenHour", 9), 0, 23);
        var closeHour = Math.Clamp(config.GetValue("PortalBooking:CloseHour", 17), 1, 24);
        if (closeHour <= openHour) closeHour = 17;
        var tehranNow = TimeZoneInfo.ConvertTimeFromUtc(now, TehranZone);
        var firstDay = tehranNow.Date;
        var horizonUtc = ToUtc(firstDay.AddDays(days));
        var booked = await db.ServiceAppointments.AsNoTracking()
            .Where(a => a.Status != AppointmentStatus.Cancelled && a.EndAt > now && a.StartAt < horizonUtc)
            .Select(a => new { a.StartAt, a.EndAt }).ToListAsync();
        var slots = new List<PortalSlotDto>();
        for (var day = 0; day < days; day++)
        {
            var localDay = firstDay.AddDays(day);
            for (var local = localDay.AddHours(openHour); local < localDay.AddHours(closeHour); local = local.AddMinutes(slotMinutes))
            {
                var start = ToUtc(local);
                var end = start.AddMinutes(slotMinutes);
                if (start <= now || end > ToUtc(localDay.AddHours(closeHour))) continue;
                if (booked.Any(a => a.StartAt < end && a.EndAt > start)) continue;
                slots.Add(new PortalSlotDto { StartAt = start, EndAt = end });
            }
        }
        return slots;
    }

    private static int GetSlotMinutes(IConfiguration config) =>
        Math.Clamp(config.GetValue("PortalBooking:SlotMinutes", 60), 15, 240);

    private static DateTime NormalizeUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static DateTime ToUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), TehranZone);

    private static TimeZoneInfo GetTehranZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran"); }
        catch
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time"); }
            catch { return TimeZoneInfo.CreateCustomTimeZone("Asia/Tehran", TimeSpan.FromHours(3.5), "Asia/Tehran", "Asia/Tehran"); }
        }
    }

    private static string? NormalizeMobileOrNull(string? raw)
    {
        try { return KavenegarSmsSender.NormalizeIranianMobile(raw ?? ""); }
        catch (InvalidOperationException) { return null; }
    }

    private static string MaskForResponse(string raw)
    {
        var normalized = NormalizeMobileOrNull(raw);
        return ConsoleSmsSender.MaskPhone(normalized ?? raw);
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string HashOtp(string code, string salt) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(salt + ":" + code)));

    private static string SafeSmsError(Exception ex) => ex is InvalidOperationException
        ? ex.Message[..Math.Min(450, ex.Message.Length)]
        : "ارتباط با درگاه پیامک برقرار نشد (" + ex.GetType().Name + ").";

    private static List<WorkOrderChecklistItemDto> ReadWorkOrderChecklist(string? json)
    {
        try { return JsonSerializer.Deserialize<List<WorkOrderChecklistItemDto>>(json ?? "[]") ?? new(); }
        catch (JsonException) { return new(); }
    }

    private static List<string> ParseAccompanyingItems(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? new(); }
        catch (JsonException) { return json.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(); }
    }
}
