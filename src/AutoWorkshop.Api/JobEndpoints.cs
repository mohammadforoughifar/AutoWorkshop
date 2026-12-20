using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api;

/// <summary>Job View: گروه‌بندی اجرت/قطعه، سود برنامه‌ای و واقعی و کارهای موکول‌شده.</summary>
public static class JobEndpoints
{
    public static void MapJobEndpoints(this WebApplication app)
    {
        app.MapGet("/api/jobs/summary", async (WorkshopDbContext db) =>
        {
            var jobs = await db.WorkshopJobs.AsNoTracking().Include(j => j.Lines).ToListAsync();
            // پس از انتقال، snapshot قدیمی دیگر در جمع‌های جاری دوبار حساب نمی‌شود.
            var current = jobs.Where(j => j.TransferredAt is null).Select(ToDto).ToList();
            return Results.Ok(new WorkshopJobSummaryDto
            {
                Total = current.Count,
                Active = current.Count(j => j.Status == WorkshopJobStatus.Active),
                Deferred = current.Count(j => j.Status == WorkshopJobStatus.Deferred),
                PlannedRevenue = current.Sum(j => j.PlannedRevenue),
                PlannedGrossProfit = current.Sum(j => j.PlannedGrossProfit),
                ActualRevenue = current.Sum(j => j.ActualRevenue),
                ActualGrossProfit = current.Sum(j => j.ActualGrossProfit)
            });
        });

        app.MapGet("/api/jobs", async (WorkshopJobStatus? status, int? receptionId, string? q, WorkshopDbContext db) =>
        {
            var query = JobQuery(db).AsNoTracking().AsQueryable();
            if (status is not null) query = query.Where(j => j.Status == status);
            if (receptionId is not null) query = query.Where(j => j.ReceptionId == receptionId);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(j => j.Title.Contains(term) || (j.Note != null && j.Note.Contains(term))
                    || (j.Reception != null && j.Reception.ReceptionNumber.Contains(term))
                    || (j.Reception != null && j.Reception.Vehicle != null && j.Reception.Vehicle.PlateNumber.Contains(term)));
            }
            var jobs = await query.OrderBy(j => j.Status).ThenByDescending(j => j.CreatedAt).Take(300).ToListAsync();
            return Results.Ok(jobs.Select(ToDto).ToList());
        });

        app.MapGet("/api/jobs/{id:int}", async (int id, WorkshopDbContext db) =>
        {
            var job = await JobQuery(db).AsNoTracking().FirstOrDefaultAsync(j => j.Id == id);
            return job is null ? Results.NotFound() : Results.Ok(ToDto(job));
        });

        app.MapPost("/api/jobs", async (CreateWorkshopJobRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var job = await CreateJobAsync(req, db);
                return Results.Created($"/api/jobs/{job.Id}", job);
            }));

        // مسیر convenient برای صفحه جزئیات پذیرش؛ شناسه پذیرش مسیر بر بدنه غلبه دارد.
        app.MapPost("/api/receptions/{id:int}/jobs", async (int id, CreateWorkshopJobRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                req.ReceptionId = id;
                var job = await CreateJobAsync(req, db);
                return Results.Created($"/api/jobs/{job.Id}", job);
            }));

        app.MapPut("/api/jobs/{id:int}", async (int id, UpdateWorkshopJobRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var job = await UpdateJobAsync(id, req, db);
                return Results.Ok(job);
            }));

        app.MapPut("/api/jobs/{id:int}/defer", async (int id, DeferWorkshopJobRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var job = await db.WorkshopJobs.Include(j => j.Lines).FirstOrDefaultAsync(j => j.Id == id)
                    ?? throw new JobException(404, "کار یافت نشد.");
                if (job.Status == WorkshopJobStatus.Deferred)
                    throw new JobException(400, "این کار قبلا موکول شده است.");
                var reason = req.Reason?.Trim();
                if ((reason?.Length ?? 0) > 1000)
                    throw new JobException(400, "دلیل موکول‌شدن حداکثر ۱۰۰۰ نویسه است.");
                job.Status = WorkshopJobStatus.Deferred;
                job.DeferredAt = DateTime.UtcNow;
                job.DeferredReason = string.IsNullOrWhiteSpace(reason) ? null : reason;
                await db.SaveChangesAsync();
                return Results.Ok(ToDto(await LoadJobAsync(db, id)));
            }));

        app.MapPost("/api/jobs/{id:int}/transfer", async (int id, TransferWorkshopJobRequest req, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var result = await TransferJobAsync(id, req, db);
                return Results.Ok(result);
            }));

        // همگام‌سازی فقط مقادیر واقعی ردیف‌های پیوندخورده را به‌روز می‌کند؛ انبار و فاکتور را تغییر نمی‌دهد.
        app.MapPost("/api/jobs/{id:int}/sync-actuals", async (int id, WorkshopDbContext db)
            => await MutationResult(async () =>
            {
                var job = await db.WorkshopJobs.Include(j => j.Lines).FirstOrDefaultAsync(j => j.Id == id)
                    ?? throw new JobException(404, "کار یافت نشد.");
                foreach (var line in job.Lines)
                {
                    if (line.SourceServiceId is int serviceId)
                    {
                        var service = await db.ServiceRecords.AsNoTracking().FirstOrDefaultAsync(s => s.Id == serviceId);
                        if (service is not null)
                        {
                            line.ActualQuantity = 1;
                            line.ActualUnitPrice = service.LaborCost;
                        }
                    }
                    else if (line.SourcePartRequestId is int requestId)
                    {
                        var request = await db.PartRequests.AsNoTracking().Include(r => r.Part)
                            .FirstOrDefaultAsync(r => r.Id == requestId);
                        if (request is not null)
                        {
                            line.ActualQuantity = request.ConsumedQuantity;
                            line.ActualUnitPrice = request.UnitPrice > 0 ? request.UnitPrice : request.Part?.SalePrice ?? line.UnitPrice;
                            // هزینهٔ واقعی snapshot است؛ تغییر قیمت خرید کاتالوگ بعداً آن را بازنویسی نمی‌کند.
                            if (line.ActualUnitCostPrice == 0) line.ActualUnitCostPrice = request.Part?.PurchasePrice ?? 0;
                        }
                    }
                }
                await db.SaveChangesAsync();
                return Results.Ok(ToDto(await LoadJobAsync(db, id)));
            }));
    }

    private static IQueryable<WorkshopJob> JobQuery(WorkshopDbContext db) => db.WorkshopJobs
        .Include(j => j.Reception!).ThenInclude(r => r.Vehicle)
        .Include(j => j.Reception!).ThenInclude(r => r.ReceivedByCustomer)
        .Include(j => j.WorkOrder!).ThenInclude(o => o.WorkStation)
        .Include(j => j.RepairEstimate)
        .Include(j => j.Lines);

    private static async Task<WorkshopJob> LoadJobAsync(WorkshopDbContext db, int id)
        => await JobQuery(db).AsNoTracking().FirstAsync(j => j.Id == id);

    private static async Task<IResult> MutationResult(Func<Task<IResult>> action)
    {
        try { return await action(); }
        catch (JobException ex) { return Results.Json(new { message = ex.Message }, statusCode: ex.StatusCode); }
    }

    private static async Task<WorkshopJobDto> CreateJobAsync(CreateWorkshopJobRequest req, WorkshopDbContext db)
    {
        if (req is null) throw new JobException(400, "بدنه درخواست معتبر نیست.");
        req.EstimateLineIds ??= new(); req.ServiceIds ??= new(); req.PartRequestIds ??= new(); req.ManualLines ??= new();
        if (req.EstimateLineIds.Count != req.EstimateLineIds.Distinct().Count()
            || req.ServiceIds.Count != req.ServiceIds.Distinct().Count()
            || req.PartRequestIds.Count != req.PartRequestIds.Distinct().Count())
            throw new JobException(400, "یک منبع در درخواست تکرار شده است.");

        int? workOrderId = req.WorkOrderId;
        int? estimateId = req.RepairEstimateId;
        WorkOrder? workOrder = null;
        RepairEstimate? estimate = null;

        if (workOrderId is int woId)
        {
            workOrder = await db.WorkOrders.AsNoTracking().Include(o => o.Reception)
                .FirstOrDefaultAsync(o => o.Id == woId);
            if (workOrder is null) throw new JobException(404, "کار ایستگاه یافت نشد.");
            if (req.ReceptionId != 0 && req.ReceptionId != workOrder.ReceptionId)
                throw new JobException(400, "کار ایستگاه و پذیرش انتخاب‌شده متعلق به یک خودرو نیستند.");
            req.ReceptionId = workOrder.ReceptionId;
        }
        if (estimateId is int estId)
        {
            estimate = await db.RepairEstimates.AsNoTracking().Include(e => e.Reception)
                .FirstOrDefaultAsync(e => e.Id == estId);
            if (estimate is null) throw new JobException(404, "برآورد یافت نشد.");
            if (req.ReceptionId != 0 && req.ReceptionId != estimate.ReceptionId)
                throw new JobException(400, "برآورد و پذیرش انتخاب‌شده متعلق به یک خودرو نیستند.");
            req.ReceptionId = estimate.ReceptionId;
        }

        // اگر فقط ردیف‌های برآورد داده شده باشند، برآورد از همان ردیف‌هاinfer می‌شود.
        if (estimateId is null && req.EstimateLineIds.Count > 0)
        {
            var first = await db.RepairEstimateLines.AsNoTracking().Include(l => l.RepairEstimate!)
                .FirstOrDefaultAsync(l => req.EstimateLineIds.Contains(l.Id));
            if (first?.RepairEstimate is null) throw new JobException(400, "ردیف برآورد یافت نشد.");
            estimateId = first.RepairEstimateId;
            estimate = first.RepairEstimate;
            req.ReceptionId = estimate.ReceptionId;
        }

        var reception = await db.Receptions.AsNoTracking().Include(r => r.Vehicle).Include(r => r.ReceivedByCustomer)
            .FirstOrDefaultAsync(r => r.Id == req.ReceptionId);
        if (reception is null) throw new JobException(req.ReceptionId == 0 ? 400 : 404, "پذیرش معتبر انتخاب کنید.");
        if (reception.Status is ReceptionStatus.Delivered or ReceptionStatus.Cancelled)
            throw new JobException(400, "برای پذیرش بسته‌شده نمی‌توان کار ساخت.");

        var estimateLines = new List<RepairEstimateLine>();
        if (req.EstimateLineIds.Count > 0)
        {
            if (estimateId is null) throw new JobException(400, "برای ردیف‌های برآورد، برآورد را مشخص کنید.");
            estimateLines = await db.RepairEstimateLines.AsNoTracking()
                .Where(l => l.RepairEstimateId == estimateId && req.EstimateLineIds.Contains(l.Id)).ToListAsync();
            if (estimateLines.Count != req.EstimateLineIds.Count)
                throw new JobException(400, "یکی از ردیف‌های برآورد متعلق به این برآورد نیست.");
        }

        var services = new List<ServiceRecord>();
        if (req.ServiceIds.Count > 0)
        {
            services = await db.ServiceRecords.AsNoTracking().Include(s => s.WorkOrder!)
                .Where(s => req.ServiceIds.Contains(s.Id)).ToListAsync();
            if (services.Count != req.ServiceIds.Count) throw new JobException(400, "یکی از خدمات یافت نشد.");
        }
        var partRequests = new List<PartRequest>();
        if (req.PartRequestIds.Count > 0)
        {
            partRequests = await db.PartRequests.AsNoTracking().Include(r => r.Part).Include(r => r.WorkOrder!)
                .Where(r => req.PartRequestIds.Contains(r.Id)).ToListAsync();
            if (partRequests.Count != req.PartRequestIds.Count) throw new JobException(400, "یکی از درخواست‌های قطعه یافت نشد.");
        }

        var candidates = new List<int>();
        if (workOrderId is not null) candidates.Add(workOrderId.Value);
        candidates.AddRange(services.Select(s => s.WorkOrderId));
        candidates.AddRange(partRequests.Select(r => r.WorkOrderId));
        var distinctCandidates = candidates.Distinct().ToList();
        if (distinctCandidates.Count > 1)
            throw new JobException(400, "برای یک کار، خدمات و قطعات باید متعلق به یک کار ایستگاه باشند.");
        if (workOrderId is null && distinctCandidates.Count == 1)
        {
            workOrderId = distinctCandidates[0];
            workOrder = await db.WorkOrders.AsNoTracking().Include(o => o.Reception)
                .FirstOrDefaultAsync(o => o.Id == workOrderId);
        }
        if (workOrderId is not null && workOrder is null)
            workOrder = await db.WorkOrders.AsNoTracking().Include(o => o.Reception)
                .FirstOrDefaultAsync(o => o.Id == workOrderId);
        if (workOrder is not null && workOrder.ReceptionId != reception.Id)
            throw new JobException(400, "کار ایستگاه متعلق به پذیرش دیگری است.");
        if (estimate is not null && estimate.ReceptionId != reception.Id)
            throw new JobException(400, "برآورد متعلق به پذیرش دیگری است.");
        if (services.Any(s => s.WorkOrder?.ReceptionId != reception.Id)
            || partRequests.Any(r => r.WorkOrder?.ReceptionId != reception.Id))
            throw new JobException(400, "یکی از منابع متعلق به پذیرش دیگری است.");
        if (workOrderId is not null && (services.Any(s => s.WorkOrderId != workOrderId)
            || partRequests.Any(r => r.WorkOrderId != workOrderId)))
            throw new JobException(400, "خدمات/قطعات انتخاب‌شده با کار ایستگاه هم‌خوانی ندارند.");

        var partIds = estimateLines.Select(l => l.PartId).Where(id => id is not null).Select(id => id!.Value)
            .Concat(partRequests.Select(r => r.PartId))
            .Concat(req.ManualLines.Select(l => l.PartId).Where(id => id is not null).Select(id => id!.Value))
            .Distinct().ToList();
        var parts = partIds.Count == 0 ? new Dictionary<int, Part>()
            : (await db.Parts.AsNoTracking().Where(p => partIds.Contains(p.Id)).ToListAsync()).ToDictionary(p => p.Id);

        var lines = new List<WorkshopJobLine>();
        foreach (var source in estimateLines.OrderBy(l => l.Id))
        {
            var isPart = source.PartId is not null || source.Category == "قطعه";
            parts.TryGetValue(source.PartId ?? 0, out var part);
            lines.Add(new WorkshopJobLine
            {
                SourceEstimateLineId = source.Id, PartId = source.PartId,
                LineType = isPart ? WorkshopJobLineType.Part : WorkshopJobLineType.Labor,
                Category = source.Category, Title = source.Title, Quantity = source.Quantity,
                UnitPrice = source.UnitPrice, UnitCostPrice = isPart ? part?.PurchasePrice ?? 0 : 0,
                ActualUnitPrice = source.UnitPrice, ActualUnitCostPrice = isPart ? part?.PurchasePrice ?? 0 : 0
            });
        }
        foreach (var service in services.OrderBy(s => s.Id))
        {
            lines.Add(new WorkshopJobLine
            {
                SourceServiceId = service.Id, LineType = WorkshopJobLineType.Labor, Category = "اجرت",
                Title = service.ServiceTitle, Quantity = 1, UnitPrice = service.LaborCost, UnitCostPrice = 0,
                // خدمت ثبت‌شده درآمد واقعی را نشان می‌دهد؛ هزینه نیروی کار را در Job View تکمیل کنید.
                ActualQuantity = 1, ActualUnitPrice = service.LaborCost, ActualUnitCostPrice = 0
            });
        }
        foreach (var request in partRequests.OrderBy(r => r.Id))
        {
            var sale = request.UnitPrice > 0 ? request.UnitPrice : request.Part?.SalePrice ?? 0;
            var cost = request.Part?.PurchasePrice ?? 0;
            lines.Add(new WorkshopJobLine
            {
                SourcePartRequestId = request.Id, PartId = request.PartId, LineType = WorkshopJobLineType.Part,
                Category = "قطعه", Title = request.Part?.Name ?? "قطعه", Quantity = request.Quantity,
                UnitPrice = sale, UnitCostPrice = cost, ActualQuantity = request.ConsumedQuantity,
                ActualUnitPrice = sale, ActualUnitCostPrice = cost, IsPriceLocked = request.Status == PartRequestStatus.Delivered
            });
        }
        foreach (var input in req.ManualLines)
            lines.Add(BuildManualLine(input, parts, isNew: true));

        await EnsureSourcesAreNewAsync(db, lines);
        var title = string.IsNullOrWhiteSpace(req.Title) ? $"کار {reception.ReceptionNumber}" : req.Title.Trim();
        if (title.Length > 200 || (req.Note?.Length ?? 0) > 1000)
            throw new JobException(400, "عنوان یا توضیحات کار معتبر نیست.");
        var job = new WorkshopJob
        {
            ReceptionId = reception.Id, WorkOrderId = workOrderId, RepairEstimateId = estimateId,
            Title = title, Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(), Lines = lines
        };
        db.WorkshopJobs.Add(job);
        await db.SaveChangesAsync();
        return ToDto(await LoadJobAsync(db, job.Id));
    }

    private static async Task<WorkshopJobDto> UpdateJobAsync(int id, UpdateWorkshopJobRequest req, WorkshopDbContext db)
    {
        if (req is null) throw new JobException(400, "بدنه درخواست معتبر نیست.");
        req.Lines ??= new(); req.NewLines ??= new(); req.RemoveLineIds ??= new();
        var job = await db.WorkshopJobs.Include(j => j.Lines).FirstOrDefaultAsync(j => j.Id == id)
            ?? throw new JobException(404, "کار یافت نشد.");
        if (job.Status == WorkshopJobStatus.Deferred)
            throw new JobException(400, "کار موکول‌شده قفل است؛ ابتدا آن را به کار فعال منتقل کنید.");
        if (req.Title is not null)
        {
            if (string.IsNullOrWhiteSpace(req.Title) || req.Title.Trim().Length > 200)
                throw new JobException(400, "عنوان کار معتبر نیست.");
            job.Title = req.Title.Trim();
        }
        if (req.Note is not null) job.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        if ((job.Note?.Length ?? 0) > 1000) throw new JobException(400, "توضیحات کار حداکثر ۱۰۰۰ نویسه است.");

        var removeIds = req.RemoveLineIds.Distinct().ToList();
        if (removeIds.Count != req.RemoveLineIds.Count || removeIds.Any(x => job.Lines.All(l => l.Id != x)))
            throw new JobException(400, "ردیف حذف‌شده معتبر نیست.");
        if (req.Lines.Any(l => l.Id == 0) || req.Lines.Any(l => removeIds.Contains(l.Id)))
            throw new JobException(400, "شناسه ردیف در فهرست ویرایش معتبر نیست.");
        if (req.Lines.Select(l => l.Id).Distinct().Count() != req.Lines.Count)
            throw new JobException(400, "یک ردیف در فهرست ویرایش تکرار شده است.");

        var partIds = req.Lines.Concat(req.NewLines).Select(l => l.PartId).Where(x => x is not null).Select(x => x!.Value)
            .Concat(job.Lines.Where(l => l.PartId is not null).Select(l => l.PartId!.Value)).Distinct().ToList();
        var parts = partIds.Count == 0 ? new Dictionary<int, Part>()
            : (await db.Parts.AsNoTracking().Where(p => partIds.Contains(p.Id)).ToListAsync()).ToDictionary(p => p.Id);

        foreach (var input in req.Lines)
        {
            var line = job.Lines.FirstOrDefault(l => l.Id == input.Id)
                ?? throw new JobException(400, "یکی از ردیف‌های کار یافت نشد.");
            ApplyInput(line, input, parts, isNew: false);
        }
        foreach (var input in req.NewLines)
            job.Lines.Add(BuildManualLine(input, parts, isNew: true));
        if (removeIds.Count > 0)
            db.WorkshopJobLines.RemoveRange(job.Lines.Where(l => removeIds.Contains(l.Id)));
        await db.SaveChangesAsync();
        return ToDto(await LoadJobAsync(db, id));
    }

    private static async Task<TransferWorkshopJobResult> TransferJobAsync(int id, TransferWorkshopJobRequest req, WorkshopDbContext db)
    {
        if (req is null) req = new TransferWorkshopJobRequest();
        var source = await db.WorkshopJobs.Include(j => j.Lines).Include(j => j.Reception)
            .FirstOrDefaultAsync(j => j.Id == id) ?? throw new JobException(404, "کار موکول‌شده یافت نشد.");
        if (source.Status != WorkshopJobStatus.Deferred)
            throw new JobException(400, "فقط کار موکول‌شده قابل انتقال است.");
        if (source.TransferredAt is not null)
            throw new JobException(400, "این کار قبلا به کار فعال منتقل شده است.");
        if ((req.Note?.Length ?? 0) > 1000) throw new JobException(400, "یادداشت انتقال معتبر نیست.");

        int? targetWorkOrderId = req.TargetWorkOrderId;
        int? targetEstimateId = req.TargetEstimateId;
        if (targetWorkOrderId is int woId)
        {
            var target = await db.WorkOrders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == woId)
                ?? throw new JobException(404, "کار مقصد یافت نشد.");
            if (target.ReceptionId != source.ReceptionId)
                throw new JobException(400, "کار مقصد باید متعلق به همین پذیرش باشد.");
        }
        if (targetEstimateId is int estId)
        {
            var target = await db.RepairEstimates.AsNoTracking().FirstOrDefaultAsync(e => e.Id == estId)
                ?? throw new JobException(404, "برآورد مقصد یافت نشد.");
            if (target.ReceptionId != source.ReceptionId)
                throw new JobException(400, "برآورد مقصد باید متعلق به همین پذیرش باشد.");
        }

        var now = DateTime.UtcNow;
        var transferred = new WorkshopJob
        {
            ReceptionId = source.ReceptionId, WorkOrderId = targetWorkOrderId, RepairEstimateId = targetEstimateId,
            Title = source.Title, Note = string.IsNullOrWhiteSpace(req.Note) ? source.Note : req.Note.Trim(),
            Status = WorkshopJobStatus.Active, SourceJobId = source.Id, CreatedAt = now
        };
        foreach (var line in source.Lines.OrderBy(l => l.Id))
        {
            transferred.Lines.Add(new WorkshopJobLine
            {
                SourceEstimateLineId = line.SourceEstimateLineId, SourceServiceId = line.SourceServiceId,
                SourcePartRequestId = line.SourcePartRequestId, SourceDviServiceId = line.SourceDviServiceId,
                PartId = line.PartId, LineType = line.LineType,
                Category = line.Category, Title = line.Title, Quantity = line.Quantity,
                UnitPrice = line.UnitPrice, UnitCostPrice = line.UnitCostPrice,
                ActualQuantity = line.ActualQuantity, ActualUnitPrice = line.ActualUnitPrice,
                ActualUnitCostPrice = line.ActualUnitCostPrice, IsPriceLocked = line.IsPriceLocked,
                IsTransferredSnapshot = true
            });
        }
        source.TransferredAt = now;
        db.WorkshopJobs.Add(transferred);
        await db.SaveChangesAsync();
        return new TransferWorkshopJobResult { SourceJobId = source.Id, Job = ToDto(await LoadJobAsync(db, transferred.Id)) };
    }

    private static WorkshopJobLine BuildManualLine(WorkshopJobLineInput input, IReadOnlyDictionary<int, Part> parts, bool isNew)
    {
        var line = new WorkshopJobLine { JobId = 0 };
        ApplyInput(line, input, parts, isNew);
        return line;
    }

    private static void ApplyInput(WorkshopJobLine line, WorkshopJobLineInput input, IReadOnlyDictionary<int, Part> parts, bool isNew)
    {
        if (input is null) throw new JobException(400, "یکی از ردیف‌ها معتبر نیست.");
        if (!string.IsNullOrWhiteSpace(input.Title) && input.Title.Trim().Length > 200)
            throw new JobException(400, "عنوان هر ردیف حداکثر ۲۰۰ نویسه است.");
        if (input.Quantity is < 1 or > 1000 || input.ActualQuantity is < 0 or > 100000)
            throw new JobException(400, "تعداد برنامه‌ای باید بین ۱ تا ۱۰۰۰ و تعداد واقعی بین ۰ تا ۱۰۰۰۰۰ باشد.");
        if (input.UnitPrice is < 0 or > 1000000000000m || input.UnitCostPrice is < 0 or > 1000000000000m
            || input.ActualUnitPrice is < 0 or > 1000000000000m || input.ActualUnitCostPrice is < 0 or > 1000000000000m)
            throw new JobException(400, "قیمت یا هزینه یکی از ردیف‌ها معتبر نیست.");
        var category = string.IsNullOrWhiteSpace(input.Category)
            ? input.LineType == WorkshopJobLineType.Part ? "قطعه" : "اجرت" : input.Category.Trim();
        if (category.Length > 40) throw new JobException(400, "دسته ردیف حداکثر ۴۰ نویسه است.");
        if (input.LineType == WorkshopJobLineType.Part && input.PartId is int partId)
        {
            if (!parts.TryGetValue(partId, out var part)) throw new JobException(400, "کالای انتخاب‌شده یافت نشد.");
            if (isNew && !part.IsActive) throw new JobException(400, "کالای انتخاب‌شده غیرفعال است.");
            if (string.IsNullOrWhiteSpace(input.Title)) input.Title = part.Name;
        }
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 200)
            throw new JobException(400, "عنوان هر ردیف الزامی و حداکثر ۲۰۰ نویسه است.");
        line.LineType = input.LineType;
        line.PartId = input.PartId;
        line.Category = category;
        line.Title = input.Title.Trim();
        line.Quantity = input.Quantity;
        line.UnitPrice = input.UnitPrice;
        line.UnitCostPrice = input.UnitCostPrice;
        line.ActualQuantity = input.ActualQuantity;
        line.ActualUnitPrice = input.ActualUnitPrice ?? (isNew ? input.UnitPrice : line.ActualUnitPrice);
        line.ActualUnitCostPrice = input.ActualUnitCostPrice ?? (isNew ? input.UnitCostPrice : line.ActualUnitCostPrice);
    }

    private static async Task EnsureSourcesAreNewAsync(WorkshopDbContext db, List<WorkshopJobLine> lines)
    {
        var estimateIds = lines.Select(l => l.SourceEstimateLineId).Where(x => x is not null).Select(x => x!.Value).Distinct().ToList();
        var serviceIds = lines.Select(l => l.SourceServiceId).Where(x => x is not null).Select(x => x!.Value).Distinct().ToList();
        var requestIds = lines.Select(l => l.SourcePartRequestId).Where(x => x is not null).Select(x => x!.Value).Distinct().ToList();
        if (estimateIds.Count > 0 && await db.WorkshopJobLines.AsNoTracking().AnyAsync(l => !l.IsTransferredSnapshot && estimateIds.Contains(l.SourceEstimateLineId!.Value)))
            throw new JobException(400, "یکی از ردیف‌های برآورد قبلا در یک کار ثبت شده است.");
        if (serviceIds.Count > 0 && await db.WorkshopJobLines.AsNoTracking().AnyAsync(l => !l.IsTransferredSnapshot && serviceIds.Contains(l.SourceServiceId!.Value)))
            throw new JobException(400, "یکی از خدمات قبلا در یک کار ثبت شده است.");
        if (requestIds.Count > 0 && await db.WorkshopJobLines.AsNoTracking().AnyAsync(l => !l.IsTransferredSnapshot && requestIds.Contains(l.SourcePartRequestId!.Value)))
            throw new JobException(400, "یکی از درخواست‌های قطعه قبلا در یک کار ثبت شده است.");
    }

    private static WorkshopJobDto ToDto(WorkshopJob job)
    {
        var reception = job.Reception;
        return new WorkshopJobDto
        {
            Id = job.Id, ReceptionId = job.ReceptionId, WorkOrderId = job.WorkOrderId,
            RepairEstimateId = job.RepairEstimateId, SourceJobId = job.SourceJobId,
            Title = job.Title, Note = job.Note, Status = job.Status, DeferredReason = job.DeferredReason,
            CreatedAt = job.CreatedAt, DeferredAt = job.DeferredAt, TransferredAt = job.TransferredAt,
            ReceptionNumber = reception?.ReceptionNumber ?? "",
            PlateNumber = reception?.Vehicle?.PlateNumber ?? "",
            VehicleTitle = reception?.Vehicle is null ? "" : $"{reception.Vehicle.Brand} {reception.Vehicle.Model}".Trim(),
            OwnerName = reception?.ReceivedByCustomer?.FullName ?? "",
            WorkStationName = job.WorkOrder?.WorkStation?.Name,
            EstimateRevision = job.RepairEstimate?.Revision,
            Lines = job.Lines.OrderBy(l => l.LineType).ThenBy(l => l.Id).Select(line => new WorkshopJobLineDto
            {
                Id = line.Id, SourceEstimateLineId = line.SourceEstimateLineId, SourceServiceId = line.SourceServiceId,
                SourcePartRequestId = line.SourcePartRequestId, SourceDviServiceId = line.SourceDviServiceId,
                PartId = line.PartId, LineType = line.LineType,
                Category = line.Category, Title = line.Title, Quantity = line.Quantity,
                UnitPrice = line.UnitPrice, UnitCostPrice = line.UnitCostPrice,
                ActualQuantity = line.ActualQuantity, ActualUnitPrice = line.ActualUnitPrice,
                ActualUnitCostPrice = line.ActualUnitCostPrice, IsPriceLocked = line.IsPriceLocked,
                IsTransferredSnapshot = line.IsTransferredSnapshot
            }).ToList()
        };
    }

    private sealed class JobException(int statusCode, string message) : Exception(message)
    {
        public int StatusCode { get; } = statusCode;
    }
}
