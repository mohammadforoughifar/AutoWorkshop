using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

/// <summary>DVI: چک‌لیست بازرسی، یافته‌های عکس‌دار، برآورد و خدمات ردشده/موکول‌شده.</summary>
public static class DviEndpoints
{
    public static void MapDviEndpoints(this WebApplication app)
    {
        app.MapGet("/api/workstations/{stationId:int}/checklist-template", async (int stationId, WorkshopDbContext db) =>
        {
            var station = await db.WorkStations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == stationId);
            if (station is null) return Results.Json((object?)null, statusCode: 404);
            try { return Results.Json((object)(System.Text.Json.JsonSerializer.Deserialize<List<WorkStationChecklistTemplateItem>>(station.WorkChecklistTemplateJson) ?? new()), statusCode: 200); }
            catch { return Results.Json((object)new List<WorkStationChecklistTemplateItem>(), statusCode: 200); }
        });

        app.MapPut("/api/workstations/{stationId:int}/checklist-template", async (int stationId, WorkStationChecklistTemplateRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var station = await db.WorkStations.FirstOrDefaultAsync(x => x.Id == stationId)
                    ?? throw new DviException(404, "ایستگاه یافت نشد.");
                if (req.Items is null || req.Items.Count > 100 || req.Items.Any(x => string.IsNullOrWhiteSpace(x.Title) || x.Title.Trim().Length > 200 || (x.Section?.Length ?? 0) > 80))
                    throw new DviException(400, "الگوی ایستگاه باید حداکثر ۱۰۰ بند معتبر داشته باشد.");
                station.WorkChecklistTemplateJson = System.Text.Json.JsonSerializer.Serialize(req.Items.Select(x => new WorkStationChecklistTemplateItem
                {
                    Section = string.IsNullOrWhiteSpace(x.Section) ? "عمومی" : x.Section.Trim(),
                    Title = x.Title.Trim(), IsRequired = x.IsRequired
                }).ToList());
                await db.SaveChangesAsync();
                return Results.Ok(req.Items);
            }));
        app.MapGet("/api/receptions/{id:int}/dvi", async (int id, WorkshopDbContext db) =>
        {
            if (!await db.Receptions.AsNoTracking().AnyAsync(r => r.Id == id)) return Results.NotFound();
            var inspection = await InspectionQuery(db).AsNoTracking()
                .OrderByDescending(i => i.Id).FirstOrDefaultAsync(i => i.ReceptionId == id);
            return inspection is null ? Results.NotFound() : Results.Ok(ToDto(inspection));
        });

        app.MapPost("/api/receptions/{id:int}/dvi", async (int id, CreateDviInspectionRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var reception = await db.Receptions.FirstOrDefaultAsync(r => r.Id == id)
                    ?? throw new DviException(404, "پذیرش یافت نشد.");
                EnsureOpen(reception);
                var latest = await db.DviInspections.AsNoTracking()
                    .OrderByDescending(i => i.Id).FirstOrDefaultAsync(i => i.ReceptionId == id);
                if (latest?.CompletedAt is null && latest is not null)
                    throw new DviException(400, "یک بازرسی فعال برای این پذیرش وجود دارد؛ ابتدا آن را کامل کنید.");
                ValidateInspectionHeader(req.InspectorName, req.Notes);
                var inputs = req.Items is { Count: > 0 } ? req.Items : DefaultItems();
                var inspection = new DviInspection
                {
                    ReceptionId = id,
                    InspectorName = req.InspectorName.Trim(),
                    Notes = Clean(req.Notes, 2000),
                    Items = await BuildNewItemsAsync(inputs, id, db)
                };
                db.DviInspections.Add(inspection);
                await db.SaveChangesAsync();
                return Results.Created($"/api/receptions/{id}/dvi", ToDto(await LoadInspectionAsync(db, inspection.Id)));
            }));

        app.MapPut("/api/dvi/inspections/{id:int}", async (int id, UpdateDviInspectionRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var inspection = await db.DviInspections.Include(i => i.Reception)
                    .Include(i => i.Items).ThenInclude(i => i.Services)
                    .FirstOrDefaultAsync(i => i.Id == id)
                    ?? throw new DviException(404, "بازرسی DVI یافت نشد.");
                EnsureOpen(inspection.Reception);
                ValidateInspectionHeader(req.InspectorName, req.Notes);
                if (req.Items is null || req.Items.Count == 0 || req.Items.Count > 100)
                    throw new DviException(400, "چک‌لیست باید بین ۱ تا ۱۰۰ بند داشته باشد.");
                if (req.Items.Select(x => x.Id).Where(x => x > 0).Distinct().Count()
                    != req.Items.Count(x => x.Id > 0))
                    throw new DviException(400, "یک بند چک‌لیست در درخواست تکرار شده است.");
                var receptionId = inspection.ReceptionId;
                var markerIds = req.Items.Select(x => x.DamageMarkerId).Where(x => x is not null).Select(x => x!.Value).Distinct().ToList();
                if (markerIds.Count > 0)
                {
                    var validMarkers = await db.DamageMarkers.AsNoTracking()
                        .Where(m => m.ReceptionId == receptionId && markerIds.Contains(m.Id)).Select(m => m.Id).ToListAsync();
                    if (validMarkers.Count != markerIds.Count)
                        throw new DviException(400, "یکی از نقاط آسیب متعلق به این پذیرش نیست.");
                }
                var incomingIds = req.Items.Where(x => x.Id > 0).Select(x => x.Id).ToHashSet();
                var missingLinked = inspection.Items.Where(x => !incomingIds.Contains(x.Id))
                    .Any(x => x.EstimateLineId is not null || x.Services.Count > 0);
                if (missingLinked)
                    throw new DviException(400, "بندی که به برآورد یا خدمت ردشده/موکول‌شده متصل است را نمی‌توان حذف کرد.");
                foreach (var old in inspection.Items.Where(x => !incomingIds.Contains(x.Id)).ToList())
                    db.DviInspectionItems.Remove(old);
                var now = DateTime.UtcNow;
                for (var index = 0; index < req.Items.Count; index++)
                {
                    var input = req.Items[index];
                    ValidateItem(input);
                    var item = input.Id > 0
                        ? inspection.Items.FirstOrDefault(x => x.Id == input.Id)
                        : null;
                    if (input.Id > 0 && item is null)
                        throw new DviException(400, "یکی از بندهای چک‌لیست متعلق به این بازرسی نیست.");
                    if (item is null)
                    {
                        item = new DviInspectionItem { InspectionId = inspection.Id, CreatedAt = now, UpdatedAt = now };
                        inspection.Items.Add(item);
                    }
                    item.Section = input.Section.Trim();
                    item.Title = input.Title.Trim();
                    item.Result = input.Result;
                    item.Notes = Clean(input.Notes, 2000);
                    item.SortOrder = input.SortOrder > 0 ? input.SortOrder : index + 1;
                    item.DamageMarkerId = input.DamageMarkerId is > 0 ? input.DamageMarkerId : null;
                    item.UpdatedAt = now;
                }
                inspection.InspectorName = req.InspectorName.Trim();
                inspection.Notes = Clean(req.Notes, 2000);
                inspection.UpdatedAt = now;
                await db.SaveChangesAsync();
                return Results.Ok(ToDto(await LoadInspectionAsync(db, inspection.Id)));
            }));

        app.MapPut("/api/dvi/items/{id:int}", async (int id, UpdateDviItemRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var item = await db.DviInspectionItems.Include(x => x.Inspection).ThenInclude(x => x!.Reception)
                    .FirstOrDefaultAsync(x => x.Id == id)
                    ?? throw new DviException(404, "بند DVI یافت نشد.");
                EnsureOpen(item.Inspection?.Reception);
                if (req.DamageMarkerId is > 0)
                {
                    var marker = await db.DamageMarkers.AsNoTracking()
                        .FirstOrDefaultAsync(m => m.Id == req.DamageMarkerId && m.ReceptionId == item.Inspection!.ReceptionId);
                    if (marker is null) throw new DviException(400, "نقطهٔ آسیب متعلق به این پذیرش نیست.");
                }
                item.Result = req.Result;
                item.Notes = Clean(req.Notes, 2000);
                item.DamageMarkerId = req.DamageMarkerId is > 0 ? req.DamageMarkerId : null;
                item.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();
                return Results.Ok(ToDto(await LoadInspectionAsync(db, item.InspectionId)));
            }));

        app.MapPut("/api/dvi/items/{id:int}/disposition", async (int id, DviDispositionRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var item = await db.DviInspectionItems.Include(x => x.Inspection).ThenInclude(x => x!.Reception)
                    .Include(x => x.Services)
                    .FirstOrDefaultAsync(x => x.Id == id)
                    ?? throw new DviException(404, "بند DVI یافت نشد.");
                EnsureOpen(item.Inspection?.Reception);
                var disposition = req.Disposition;
                if (disposition == DviDisposition.None)
                {
                    if (item.EstimateLineId is not null || item.Services.Count > 0)
                        throw new DviException(400, "برای بازگرداندن تصمیم، ابتدا پیوند برآورد یا خدمت را پاک کنید.");
                    item.Disposition = DviDisposition.None;
                    item.DispositionNote = null;
                }
                else if (disposition == DviDisposition.Included)
                {
                    if (item.EstimateLineId is null) throw new DviException(400, "ابتدا یافته را به ردیف برآورد اضافه کنید.");
                    if (item.Services.Count > 0) throw new DviException(400, "این یافته قبلا به عنوان خدمت ردشده/موکول‌شده ثبت شده است.");
                    item.Disposition = DviDisposition.Included;
                    item.DispositionNote = Clean(req.Reason, 1000);
                }
                else
                {
                    var reason = Clean(req.Reason, 1000);
                    if (string.IsNullOrWhiteSpace(reason))
                        throw new DviException(400, "برای ثبت خدمت ردشده یا موکول‌شده، دلیل را وارد کنید.");
                    var title = string.IsNullOrWhiteSpace(req.Title) ? item.Title : req.Title.Trim();
                    ValidateService(title, req.Category, req.Quantity, req.UnitPrice);
                    var service = item.Services.OrderByDescending(x => x.Id).FirstOrDefault();
                    if (service?.WorkshopJobId is not null)
                        throw new DviException(400, "برای این خدمت کار موکول‌شده ساخته شده است؛ تصمیم را تغییر ندهید.");
                    if (service is null)
                    {
                        service = new DviService { InspectionItemId = item.Id, EstimateLineId = item.EstimateLineId };
                        item.Services.Add(service);
                    }
                    service.Title = title;
                    service.Category = string.IsNullOrWhiteSpace(req.Category) ? "سایر" : req.Category.Trim();
                    service.Quantity = req.Quantity;
                    service.UnitPrice = req.UnitPrice;
                    service.Status = disposition == DviDisposition.Deferred ? DviServiceStatus.Deferred : DviServiceStatus.Rejected;
                    service.Reason = reason;
                    service.UpdatedAt = DateTime.UtcNow;
                    item.Result = DviResult.Fail;
                    item.Disposition = disposition;
                    item.DispositionNote = reason;
                }
                item.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();
                return Results.Ok(ToDto(await LoadInspectionAsync(db, item.InspectionId)));
            }));

        app.MapPost("/api/dvi/items/{id:int}/estimate-line", async (int id, DviEstimateLineRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var item = await db.DviInspectionItems.Include(x => x.Inspection).ThenInclude(x => x!.Reception)
                    .FirstOrDefaultAsync(x => x.Id == id)
                    ?? throw new DviException(404, "بند DVI یافت نشد.");
                EnsureOpen(item.Inspection?.Reception);
                if (item.EstimateLineId is not null || await db.RepairEstimateLines.AsNoTracking().AnyAsync(l => l.DviInspectionItemId == item.Id))
                    throw new DviException(400, "این یافته قبلا به ردیف برآورد متصل شده است.");
                if (req.Quantity is < 1 or > 1000 || req.UnitPrice is < 0 or > 1000000000000m
                    || (req.Category?.Length ?? 0) > 40)
                    throw new DviException(400, "تعداد، دسته یا قیمت ردیف برآورد معتبر نیست.");
                string category = string.IsNullOrWhiteSpace(req.Category) ? "اجرت" : req.Category.Trim();
                string title = req.Title?.Trim() ?? "";
                int? partId = req.PartId is > 0 ? req.PartId : null;
                if (partId is int selectedPartId)
                {
                    var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == selectedPartId && p.IsActive)
                        ?? throw new DviException(400, "کالای انتخاب‌شده در انبار فعال نیست.");
                    if (part.SalePrice is < 0 or > 1000000000000m) throw new DviException(400, "قیمت کالای انتخاب‌شده معتبر نیست.");
                    category = "قطعه"; title = part.Name; req.UnitPrice = part.SalePrice; partId = part.Id;
                }
                if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
                    throw new DviException(400, "شرح ردیف برآورد الزامی و حداکثر ۲۰۰ نویسه است.");
                var estimate = await db.RepairEstimates.Include(e => e.Lines)
                    .FirstOrDefaultAsync(e => e.ReceptionId == item.Inspection!.ReceptionId && e.IsCurrent);
                if (estimate is not null && estimate.Status != EstimateStatus.Draft)
                    throw new DviException(400, "برآورد تأییدشده یا در انتظار پاسخ قفل است؛ ابتدا نسخهٔ تکمیلی/اصلاحی بسازید.");
                if (estimate is not null && estimate.Lines.Count >= 50)
                    throw new DviException(400, "حداکثر ۵۰ ردیف در هر برآورد مجاز است.");
                await using var transaction = await db.Database.BeginTransactionAsync();
                if (estimate is null)
                {
                    var previous = await db.RepairEstimates.AsNoTracking().Where(e => e.ReceptionId == item.Inspection!.ReceptionId)
                        .OrderByDescending(e => e.Revision).Select(e => (int?)e.Revision).FirstOrDefaultAsync();
                    estimate = new RepairEstimate
                    {
                        ReceptionId = item.Inspection!.ReceptionId,
                        Revision = (previous ?? 0) + 1,
                        Title = "برآورد هزینه تعمیر",
                        TaxPercent = 9,
                        Status = EstimateStatus.Draft
                    };
                    db.RepairEstimates.Add(estimate);
                    await db.SaveChangesAsync();
                }
                var line = new RepairEstimateLine
                {
                    RepairEstimateId = estimate.Id,
                    DviInspectionItemId = item.Id,
                    PartId = partId,
                    Category = category,
                    Title = title,
                    Quantity = req.Quantity,
                    UnitPrice = req.UnitPrice
                };
                db.RepairEstimateLines.Add(line);
                await db.SaveChangesAsync();
                item.EstimateLineId = line.Id;
                item.Disposition = DviDisposition.Included;
                item.DispositionNote = "افزوده به ردیف برآورد";
                item.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                return Results.Ok(ToDto(await LoadInspectionAsync(db, item.InspectionId)));
            }));

        app.MapPost("/api/dvi/inspections/{id:int}/complete", async (int id, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var inspection = await db.DviInspections.Include(x => x.Reception)
                    .FirstOrDefaultAsync(x => x.Id == id)
                    ?? throw new DviException(404, "بازرسی DVI یافت نشد.");
                EnsureOpen(inspection.Reception);
                inspection.CompletedAt ??= DateTime.UtcNow;
                inspection.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();
                return Results.Ok(ToDto(await LoadInspectionAsync(db, inspection.Id)));
            }));

        app.MapGet("/api/dvi/services", async (int? receptionId, int? vehicleId, DviServiceStatus? status, WorkshopDbContext db)
            => Results.Ok(await LoadServicesAsync(db, receptionId, vehicleId, status)));

        app.MapGet("/api/vehicles/{id:int}/dvi", async (int id, WorkshopDbContext db) =>
        {
            if (!await db.Vehicles.AsNoTracking().AnyAsync(v => v.Id == id)) return Results.NotFound();
            return Results.Ok(await LoadVehicleAsync(db, id));
        });

        app.MapPost("/api/dvi/services/{id:int}/job", async (int id, DviServiceJobRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var service = await ServiceQuery(db).FirstOrDefaultAsync(s => s.Id == id)
                    ?? throw new DviException(404, "خدمت DVI یافت نشد.");
                if (service.Status != DviServiceStatus.Deferred)
                    throw new DviException(400, "فقط خدمت موکول‌شده را می‌توان به کار موکول‌شده تبدیل کرد.");
                if (service.WorkshopJobId is not null) throw new DviException(400, "برای این خدمت قبلا کار ساخته شده است.");
                var reception = service.InspectionItem?.Inspection?.Reception;
                EnsureOpen(reception);
                var now = DateTime.UtcNow;
                int? estimateId = service.EstimateLineId is int lineId
                    ? await db.RepairEstimateLines.AsNoTracking().Where(l => l.Id == lineId)
                        .Select(l => (int?)l.RepairEstimateId).FirstOrDefaultAsync()
                    : null;
                var job = new WorkshopJob
                {
                    ReceptionId = reception!.Id,
                    RepairEstimateId = estimateId,
                    Title = $"DVI · {service.Title}"[..Math.Min(200, $"DVI · {service.Title}".Length)],
                    Note = Clean(req.Note ?? service.Reason, 1000),
                    Status = WorkshopJobStatus.Deferred,
                    DeferredAt = now,
                    DeferredReason = service.Reason,
                    Lines =
                    {
                        new WorkshopJobLine
                        {
                            SourceDviServiceId = service.Id,
                            LineType = service.Category == "قطعه" ? WorkshopJobLineType.Part : WorkshopJobLineType.Labor,
                            Category = service.Category,
                            Title = service.Title,
                            Quantity = service.Quantity,
                            UnitPrice = service.UnitPrice,
                            UnitCostPrice = 0,
                            ActualQuantity = 0,
                            ActualUnitPrice = service.UnitPrice,
                            ActualUnitCostPrice = 0
                        }
                    }
                };
                db.WorkshopJobs.Add(job);
                await db.SaveChangesAsync();
                service.WorkshopJobId = job.Id;
                service.UpdatedAt = now;
                await db.SaveChangesAsync();
                return Results.Ok(new { jobId = job.Id, service = ToServiceDto(await LoadServiceAsync(db, service.Id)) });
            }));
    }

    private static IQueryable<DviInspection> InspectionQuery(WorkshopDbContext db) => db.DviInspections
        .Include(i => i.Reception!).ThenInclude(r => r.Vehicle)
        .Include(i => i.Items).ThenInclude(i => i.DamageMarker!)
        .Include(i => i.Items).ThenInclude(i => i.DamageMarker!.Photos)
        .Include(i => i.Items).ThenInclude(i => i.Services);

    private static IQueryable<DviService> ServiceQuery(WorkshopDbContext db) => db.DviServices
        .Include(s => s.InspectionItem!).ThenInclude(i => i.Inspection!)
        .ThenInclude(i => i.Reception!)
        .Include(s => s.InspectionItem!).ThenInclude(i => i.Inspection!.Reception!.Vehicle);

    public static async Task<DviInspection> LoadInspectionAsync(WorkshopDbContext db, int id)
        => await InspectionQuery(db).AsNoTracking().FirstAsync(i => i.Id == id);

    private static async Task<DviService> LoadServiceAsync(WorkshopDbContext db, int id)
        => await ServiceQuery(db).AsNoTracking().FirstAsync(s => s.Id == id);

    public static async Task<List<DviServiceDto>> LoadServicesAsync(
        WorkshopDbContext db, int? receptionId = null, int? vehicleId = null, DviServiceStatus? status = null)
    {
        var query = ServiceQuery(db).AsNoTracking().AsQueryable();
        if (receptionId is not null) query = query.Where(s => s.InspectionItem!.Inspection!.ReceptionId == receptionId);
        if (vehicleId is not null) query = query.Where(s => s.InspectionItem!.Inspection!.Reception!.VehicleId == vehicleId);
        if (status is not null) query = query.Where(s => s.Status == status);
        var services = await query.OrderByDescending(s => s.UpdatedAt).ThenByDescending(s => s.Id).Take(500).ToListAsync();
        return services.Select(s => ToServiceDto(s)).ToList();
    }

    public static async Task<DviVehicleDto> LoadVehicleAsync(WorkshopDbContext db, int vehicleId)
    {
        var inspections = await db.DviInspections.AsNoTracking()
            .Include(i => i.Reception)
            .Include(i => i.Items).ThenInclude(i => i.Services)
            .Where(i => i.Reception!.VehicleId == vehicleId)
            .OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id).ToListAsync();
        return new DviVehicleDto
        {
            Inspections = inspections.Select(i => new DviInspectionSummaryDto
            {
                Id = i.Id, ReceptionId = i.ReceptionId, ReceptionNumber = i.Reception?.ReceptionNumber ?? "",
                InspectorName = i.InspectorName, CreatedAt = i.CreatedAt, CompletedAt = i.CompletedAt,
                ItemCount = i.Items.Count, FailedCount = i.Items.Count(x => x.Result == DviResult.Fail),
                DeferredCount = i.Items.Count(x => x.Disposition == DviDisposition.Deferred),
                RejectedCount = i.Items.Count(x => x.Disposition == DviDisposition.Rejected)
            }).ToList(),
            Services = await LoadServicesAsync(db, vehicleId: vehicleId)
        };
    }

    public static DviInspectionDto ToDto(DviInspection inspection)
    {
        var reception = inspection.Reception;
        return new DviInspectionDto
        {
            Id = inspection.Id, ReceptionId = inspection.ReceptionId,
            ReceptionNumber = reception?.ReceptionNumber ?? "",
            PlateNumber = reception?.Vehicle?.PlateNumber ?? "",
            VehicleTitle = reception?.Vehicle is null ? "" : $"{reception.Vehicle.Brand} {reception.Vehicle.Model}".Trim(),
            InspectorName = inspection.InspectorName, Notes = inspection.Notes,
            CreatedAt = inspection.CreatedAt, UpdatedAt = inspection.UpdatedAt, CompletedAt = inspection.CompletedAt,
            Items = inspection.Items.OrderBy(x => x.SortOrder).ThenBy(x => x.Id).Select(item => new DviInspectionItemDto
            {
                Id = item.Id, InspectionId = item.InspectionId, Section = item.Section, Title = item.Title,
                Result = item.Result, Notes = item.Notes, SortOrder = item.SortOrder,
                DamageMarkerId = item.DamageMarkerId,
                DamageMarkerTitle = item.DamageMarker is null ? null : $"{item.DamageMarker.BodyPart} · {item.DamageMarker.DamageType}",
                Photos = item.DamageMarker?.Photos.OrderBy(p => p.CreatedAt).Select(p => new DamagePhotoDto
                {
                    Id = p.Id, Url = p.Url, OriginalFileName = p.OriginalFileName, CreatedAt = p.CreatedAt
                }).ToList() ?? new(),
                Disposition = item.Disposition, DispositionNote = item.DispositionNote,
                EstimateLineId = item.EstimateLineId,
                Services = item.Services.OrderByDescending(s => s.Id).Select(s => ToServiceDto(s, inspection)).ToList(),
                CreatedAt = item.CreatedAt, UpdatedAt = item.UpdatedAt
            }).ToList()
        };
    }

    private static DviServiceDto ToServiceDto(DviService service, DviInspection? parent = null)
    {
        var item = service.InspectionItem ?? parent?.Items.FirstOrDefault(x => x.Id == service.InspectionItemId);
        var inspection = item?.Inspection ?? parent;
        var reception = inspection?.Reception;
        return new DviServiceDto
        {
            Id = service.Id, InspectionItemId = service.InspectionItemId,
            ReceptionId = inspection?.ReceptionId ?? 0,
            ReceptionNumber = reception?.ReceptionNumber ?? "",
            PlateNumber = reception?.Vehicle?.PlateNumber ?? "",
            VehicleTitle = reception?.Vehicle is null ? "" : $"{reception.Vehicle.Brand} {reception.Vehicle.Model}".Trim(),
            Title = service.Title, Category = service.Category, Quantity = service.Quantity,
            UnitPrice = service.UnitPrice, Status = service.Status, Reason = service.Reason,
            EstimateLineId = service.EstimateLineId, WorkshopJobId = service.WorkshopJobId,
            CreatedAt = service.CreatedAt, UpdatedAt = service.UpdatedAt
        };
    }

    private static List<DviInspectionItemInput> DefaultItems() => new()
    {
        new() { Section = "بدنه", Title = "بدنه و رنگ", SortOrder = 1 },
        new() { Section = "بدنه", Title = "شاسی و نقاط اتصال", SortOrder = 2 },
        new() { Section = "موتور و گیربکس", Title = "موتور و نشتی‌ها", SortOrder = 3 },
        new() { Section = "موتور و گیربکس", Title = "گیربکس و کلاچ", SortOrder = 4 },
        new() { Section = "ترمز و ایمنی", Title = "لنت و دیسک ترمز", SortOrder = 5 },
        new() { Section = "ترمز و ایمنی", Title = "کمک‌فنر و تعلیق", SortOrder = 6 },
        new() { Section = "برق و الکترونیک", Title = "باتری و سیستم شارژ", SortOrder = 7 },
        new() { Section = "برق و الکترونیک", Title = "چراغ‌ها و سیم‌کشی", SortOrder = 8 },
        new() { Section = "لاستیک و بدنه", Title = "لاستیک و رینگ", SortOrder = 9 },
        new() { Section = "لاستیک و بدنه", Title = "سپر و جلوپنجره", SortOrder = 10 }
    };

    private static async Task<List<DviInspectionItem>> BuildNewItemsAsync(
        IReadOnlyCollection<DviInspectionItemInput> inputs, int receptionId, WorkshopDbContext db)
    {
        if (inputs.Count == 0 || inputs.Count > 100) throw new DviException(400, "چک‌لیست باید بین ۱ تا ۱۰۰ بند داشته باشد.");
        var markerIds = inputs.Select(x => x.DamageMarkerId).Where(x => x is not null).Select(x => x!.Value).Distinct().ToList();
        if (markerIds.Count > 0)
        {
            var valid = await db.DamageMarkers.AsNoTracking().Where(m => m.ReceptionId == receptionId && markerIds.Contains(m.Id))
                .Select(m => m.Id).ToListAsync();
            if (valid.Count != markerIds.Count) throw new DviException(400, "یکی از نقاط آسیب متعلق به این پذیرش نیست.");
        }
        var now = DateTime.UtcNow;
        return inputs.Select((input, index) =>
        {
            ValidateItem(input);
            return new DviInspectionItem
            {
                Section = input.Section.Trim(), Title = input.Title.Trim(), Result = input.Result,
                Notes = Clean(input.Notes, 2000), SortOrder = input.SortOrder > 0 ? input.SortOrder : index + 1,
                DamageMarkerId = input.DamageMarkerId is > 0 ? input.DamageMarkerId : null,
                CreatedAt = now, UpdatedAt = now
            };
        }).ToList();
    }

    private static void ValidateInspectionHeader(string inspectorName, string? notes)
    {
        if (string.IsNullOrWhiteSpace(inspectorName) || inspectorName.Trim().Length > 120)
            throw new DviException(400, "نام بازرس الزامی و حداکثر ۱۲۰ نویسه است.");
        if ((notes?.Length ?? 0) > 2000) throw new DviException(400, "یادداشت بازرسی حداکثر ۲۰۰۰ نویسه است.");
    }

    private static void ValidateItem(DviInspectionItemInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Section) || input.Section.Trim().Length > 80
            || string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 200
            || (input.Notes?.Length ?? 0) > 2000)
            throw new DviException(400, "بخش، عنوان یا یادداشت یکی از بندهای چک‌لیست معتبر نیست.");
        if (!Enum.IsDefined(input.Result)) throw new DviException(400, "نتیجهٔ بازرسی معتبر نیست.");
    }

    private static void ValidateService(string title, string category, int quantity, decimal unitPrice)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200 || (category?.Length ?? 0) > 40
            || quantity is < 1 or > 1000 || unitPrice is < 0 or > 1000000000000m)
            throw new DviException(400, "عنوان، دسته، تعداد یا قیمت خدمت معتبر نیست.");
    }

    private static void EnsureOpen(Reception? reception)
    {
        if (reception is null) throw new DviException(404, "پذیرش یافت نشد.");
        if (reception.Status is ReceptionStatus.Delivered or ReceptionStatus.Cancelled)
            throw new DviException(400, "برای پذیرش بسته‌شده نمی‌توان DVI یا برآورد جدید ثبت کرد.");
    }

    private static string? Clean(string? value, int maxLength)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(maxLength, value.Trim().Length)];

    private static async Task<IResult> MutationResult(Func<Task<IResult>> action)
    {
        try { return await action(); }
        catch (DviException ex) { return Results.Json(new { message = ex.Message }, statusCode: ex.StatusCode); }
    }

    /// <summary>ترمیم idempotent schema: SQLite با helper توسعه و SQL Server با script مشترک startup/migration.</summary>
    public static async Task EnsureSchemaAsync(WorkshopDbContext db, bool sqlite)
    {
        if (!sqlite)
        {
            // SQL Server compatibility repair is idempotent; EF migration remains the normal path.
            await db.Database.ExecuteSqlRawAsync(DviSchemaRepair.SqlServerScript);
            return;
        }
        await db.Database.ExecuteSqlRawAsync(@"
CREATE TABLE IF NOT EXISTS DviInspections (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, ReceptionId INTEGER NOT NULL,
 InspectorName TEXT NOT NULL, Notes TEXT NULL, CreatedAt TEXT NOT NULL, UpdatedAt TEXT NULL, CompletedAt TEXT NULL,
 CONSTRAINT FK_DviInspections_Receptions_ReceptionId FOREIGN KEY (ReceptionId) REFERENCES Receptions(Id) ON DELETE NO ACTION);
CREATE TABLE IF NOT EXISTS DviInspectionItems (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, InspectionId INTEGER NOT NULL,
 Section TEXT NOT NULL, Title TEXT NOT NULL, Result INTEGER NOT NULL, Notes TEXT NULL, SortOrder INTEGER NOT NULL,
 DamageMarkerId INTEGER NULL, Disposition INTEGER NOT NULL, DispositionNote TEXT NULL, EstimateLineId INTEGER NULL,
 CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL,
 CONSTRAINT FK_DviInspectionItems_DviInspections_InspectionId FOREIGN KEY (InspectionId) REFERENCES DviInspections(Id) ON DELETE CASCADE,
 CONSTRAINT FK_DviInspectionItems_DamageMarkers_DamageMarkerId FOREIGN KEY (DamageMarkerId) REFERENCES DamageMarkers(Id) ON DELETE NO ACTION);
CREATE TABLE IF NOT EXISTS DviServices (
 Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, InspectionItemId INTEGER NOT NULL,
 Title TEXT NOT NULL, Category TEXT NOT NULL, Quantity INTEGER NOT NULL, UnitPrice NUMERIC NOT NULL,
 Status INTEGER NOT NULL, Reason TEXT NULL, EstimateLineId INTEGER NULL, WorkshopJobId INTEGER NULL,
 CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL,
 CONSTRAINT FK_DviServices_DviInspectionItems_InspectionItemId FOREIGN KEY (InspectionItemId) REFERENCES DviInspectionItems(Id) ON DELETE CASCADE);
CREATE INDEX IF NOT EXISTS IX_DviInspections_ReceptionId ON DviInspections(ReceptionId);
CREATE INDEX IF NOT EXISTS IX_DviInspectionItems_InspectionId ON DviInspectionItems(InspectionId);
CREATE INDEX IF NOT EXISTS IX_DviInspectionItems_DamageMarkerId ON DviInspectionItems(DamageMarkerId);
CREATE INDEX IF NOT EXISTS IX_DviInspectionItems_EstimateLineId ON DviInspectionItems(EstimateLineId);
CREATE INDEX IF NOT EXISTS IX_DviServices_InspectionItemId ON DviServices(InspectionItemId);
CREATE INDEX IF NOT EXISTS IX_DviServices_EstimateLineId ON DviServices(EstimateLineId);
CREATE INDEX IF NOT EXISTS IX_DviServices_WorkshopJobId ON DviServices(WorkshopJobId);");
        await AddMissingSqliteColumnAsync(db, "WorkStations", "DviChecklistJson", "TEXT NOT NULL DEFAULT '[]'");
        await AddMissingSqliteColumnAsync(db, "WorkOrders", "StationChecklistJson", "TEXT NOT NULL DEFAULT '[]'");
        await AddMissingSqliteColumnAsync(db, "WorkOrders", "StationChecklistInitialized", "INTEGER NOT NULL DEFAULT 0");
        await AddMissingSqliteColumnAsync(db, "WorkOrders", "ChecklistQcStatus", "INTEGER NOT NULL DEFAULT 0");
        await AddMissingSqliteColumnAsync(db, "WorkOrders", "ChecklistQcReviewedBy", "TEXT NULL");
        await AddMissingSqliteColumnAsync(db, "WorkOrders", "ChecklistQcReviewedAt", "TEXT NULL");
        await AddMissingSqliteColumnAsync(db, "WorkOrders", "ChecklistQcReviewNote", "TEXT NULL");
        await AddMissingSqliteColumnAsync(db, "RepairEstimateLines", "DviInspectionItemId", "INTEGER NULL");
        await AddMissingSqliteColumnAsync(db, "WorkshopJobLines", "SourceDviServiceId", "INTEGER NULL");
        await db.Database.ExecuteSqlRawAsync(@"
CREATE INDEX IF NOT EXISTS IX_RepairEstimateLines_DviInspectionItemId ON RepairEstimateLines(DviInspectionItemId);
CREATE INDEX IF NOT EXISTS IX_WorkshopJobLines_SourceDviServiceId ON WorkshopJobLines(SourceDviServiceId);");
    }

    private static async Task AddMissingSqliteColumnAsync(WorkshopDbContext db, string table, string column, string definition)
    {
        var connection = db.Database.GetDbConnection();
        var wasOpen = connection.State == System.Data.ConnectionState.Open;
        if (!wasOpen) await connection.OpenAsync();
        try
        {
            var exists = false;
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = $"PRAGMA table_info('{table}')";
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                    if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) exists = true;
            }
            if (!exists)
            {
                await using var alter = connection.CreateCommand();
                alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition}";
                await alter.ExecuteNonQueryAsync();
            }
        }
        finally { if (!wasOpen) await connection.CloseAsync(); }
    }

    private sealed class DviException(int statusCode, string message) : Exception(message)
    {
        public int StatusCode { get; } = statusCode;
    }
}
