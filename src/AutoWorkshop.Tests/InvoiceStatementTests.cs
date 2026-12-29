using AutoWorkshop.Domain;
using AutoWorkshop.Domain.TotallInventory;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;

namespace AutoWorkshop.Tests;

/// <summary>
/// منطق صورت‌کار ایستگاهی و قفل کردن سند: فقط ایستگاه‌های «انجام‌شده»، فقط قطعهٔ حواله‌شده و مصرف‌شده،
/// و بازچاپ بعدی باید دقیقا همان اعداد لحظهٔ صدور را نشان بدهد.
/// </summary>
public class InvoiceStatementTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static string? Ws(string key) => key switch
    {
        "Name" => "تعمیرگاه تست",
        "PortalBaseUrl" => "https://workshop.example/portal",
        _ => null
    };

    // ---------- داده‌سازی ----------

    private sealed record Seed(
        int ReceptionId, int InvoiceId,
        int DoneOrderId, int PendingOrderId,
        int LaborServiceId, int LiveServiceId,
        int ConsumedRequestId, int NotDeliveredRequestId, int ZeroConsumedRequestId);

    private async Task<Seed> SeedAsync(WorkshopDbContext db, string suffix, bool allStationsDone = false)
    {
        var customer = new Customer { FullName = "مشتری تست " + suffix, Mobile = "09120000000", NationalCode = "0012345678" };
        var vehicle = new Vehicle { PlateNumber = "12 ب 345-67", Brand = "پژو", Model = "207", Color = "سفید", Vin = "IRTEST" + suffix };
        db.Customers.Add(customer);
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();

        var stationA = new WorkStation { Name = "مکانیکی " + suffix };
        var stationB = new WorkStation { Name = "برق " + suffix };
        db.WorkStations.AddRange(stationA, stationB);
        await db.SaveChangesAsync();

        var reception = new Reception
        {
            ReceptionNumber = "R-TEST-" + suffix, VehicleId = vehicle.Id, ReceivedByCustomerId = customer.Id,
            MileageKm = 50000, FuelLevelPercent = 50, Status = ReceptionStatus.ReadyForDelivery
        };
        db.Receptions.Add(reception);
        await db.SaveChangesAsync();

        var done = new WorkOrder
        {
            ReceptionId = reception.Id, WorkStationId = stationA.Id, Status = WorkOrderStatus.Done,
            TechnicianName = "تکنسین الف", StartedAt = new DateTime(2026, 1, 1, 8, 0, 0), CompletedAt = new DateTime(2026, 1, 1, 10, 0, 0),
            ChecklistQcStatus = WorkOrderChecklistQcStatus.Approved
        };
        var pending = new WorkOrder
        {
            ReceptionId = reception.Id, WorkStationId = stationB.Id,
            Status = allStationsDone ? WorkOrderStatus.Done : WorkOrderStatus.InProgress,
            TechnicianName = "تکنسین ب", StartedAt = new DateTime(2026, 1, 1, 9, 0, 0),
            CompletedAt = allStationsDone ? new DateTime(2026, 1, 1, 9, 30, 0) : null,
            ChecklistQcStatus = allStationsDone ? WorkOrderChecklistQcStatus.Approved : WorkOrderChecklistQcStatus.Pending
        };
        db.WorkOrders.AddRange(done, pending);
        await db.SaveChangesAsync();

        var labor = new ServiceRecord
        {
            WorkOrderId = done.Id, ServiceTitle = "تعویض لنت", LaborCost = 850_000, DurationMinutes = 60,
            PerformedAt = new DateTime(2026, 1, 1, 9, 0, 0)
        };
        var liveService = new ServiceRecord
        {
            WorkOrderId = pending.Id, ServiceTitle = "کار نیمه‌تمام", LaborCost = 400_000, DurationMinutes = 30,
            PerformedAt = new DateTime(2026, 1, 1, 9, 30, 0)
        };
        db.ServiceRecords.AddRange(labor, liveService);

        var part = new Part { Code = "P-TEST-" + suffix, Name = "لنت ترمز", Unit = "عدد", SalePrice = 620_000, StockQuantity = 10 };
        db.Parts.Add(part);
        await db.SaveChangesAsync();

        PartRequest Request(PartRequestStatus status, int qty, int consumed, int returned) => new()
        {
            WorkOrderId = done.Id, PartId = part.Id, Quantity = qty, Status = status,
            ConsumedQuantity = consumed, ReturnedQuantity = returned, UnitPrice = 620_000,
            RequestedAt = new DateTime(2026, 1, 1, 8, 10, 0), DeliveredAt = new DateTime(2026, 1, 1, 8, 30, 0)
        };
        var consumed = Request(PartRequestStatus.Delivered, qty: 2, consumed: 1, returned: 1);
        var notDelivered = Request(PartRequestStatus.Approved, qty: 1, consumed: 0, returned: 0);
        var zeroConsumed = Request(PartRequestStatus.Delivered, qty: 1, consumed: 0, returned: 1);
        db.PartRequests.AddRange(consumed, notDelivered, zeroConsumed);
        await db.SaveChangesAsync();

        // حوالهٔ قطعی برای قطعهٔ مصرف‌شده؛ حوالهٔ لغوشده نباید شماره بدهد.
        var warehouse = new AutoWorkshop.Domain.TotallInventory.Warehouse { Code = "W-TEST-" + suffix, Name = "انبار تست", IsDefault = true };
        var product = new AutoWorkshop.Domain.TotallInventory.Product { Code = "P-TEST-" + suffix, Name = "لنت ترمز", Unit = "عدد", WarehouseId = null };
        db.TotallWarehouses.Add(warehouse);
        db.TotallProducts.Add(product);
        await db.SaveChangesAsync();
        var docType = new InvDocType { Code = "ISSUE-T-" + suffix, Name = "حواله خروج تست", Nature = StockNature.Decrease };
        db.TotallInvDocTypes.Add(docType);
        await db.SaveChangesAsync();
        var confirmedDoc = new InvDoc
        {
            Number = "ISSUE-TEST-0001-" + suffix, DocTypeId = docType.Id, WarehouseId = warehouse.Id,
            Date = new DateTime(2026, 1, 1, 8, 30, 0),
            RefNumber = $"PART-REQUEST-{consumed.Id}", Status = InvDocStatus.Confirmed, TotalQuantity = 2, TotalValue = 1_240_000
        };
        var cancelledDoc = new InvDoc
        {
            Number = "ISSUE-TEST-0002-" + suffix, DocTypeId = docType.Id, WarehouseId = warehouse.Id,
            Date = new DateTime(2026, 1, 1, 8, 35, 0),
            RefNumber = $"PART-REQUEST-{zeroConsumed.Id}", Status = InvDocStatus.Cancelled, TotalQuantity = 1, TotalValue = 620_000
        };
        db.TotallInvDocs.AddRange(confirmedDoc, cancelledDoc);
        await db.SaveChangesAsync();
        db.TotallInvDocLines.AddRange(
            new InvDocLine { DocId = confirmedDoc.Id, RowNo = 1, ProductId = product.Id, PartRequestId = consumed.Id, Quantity = 2, UnitPrice = 620_000 },
            new InvDocLine { DocId = cancelledDoc.Id, RowNo = 1, ProductId = product.Id, PartRequestId = zeroConsumed.Id, Quantity = 1, UnitPrice = 620_000 });
        db.QualityControls.Add(new QualityControl
        {
            ReceptionId = reception.Id, InspectorName = "بازرس تست", Result = QcResult.Approved,
            InspectedAt = new DateTime(2026, 1, 1, 11, 0, 0)
        });

        // فاکتور با همان قاعدهٔ صدور: یک ردیف اجرت + یک ردیف قطعهٔ مصرف‌شده (مبالغ از ردیف‌های فاکتور می‌آید)
        var invoice = new Invoice
        {
            ReceptionId = reception.Id, InvoiceNumber = "INV-TEST-" + suffix,
            IssuedAt = new DateTime(2026, 1, 1, 12, 0, 0), Discount = 90_000, TaxPercent = 9
        };
        invoice.Lines.Add(new InvoiceLine
        {
            LineType = InvoiceLineType.Service, Title = "تعویض لنت (مکانیکی)", Quantity = 1,
            UnitPrice = 850_000, ServiceRecordId = labor.Id
        });
        invoice.Lines.Add(new InvoiceLine
        {
            LineType = InvoiceLineType.Part, Title = "لنت ترمز", Quantity = 1,
            UnitPrice = 620_000, PartRequestId = consumed.Id
        });
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        return new Seed(reception.Id, invoice.Id, done.Id, pending.Id,
            labor.Id, liveService.Id, consumed.Id, notDelivered.Id, zeroConsumed.Id);
    }

    private async Task<T> WithDbAsync<T>(Func<WorkshopDbContext, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<WorkshopDbContext>());
    }

    private static bool IsUniqueFailure(DbUpdateException ex) =>
        ex.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true;

    private async Task<Seed> UniqueSeedAsync(bool allStationsDone = false)
    {
        while (true)
        {
            var suffix = Guid.NewGuid().ToString("N")[..8];
            try { return await WithDbAsync(db => SeedAsync(db, suffix, allStationsDone)); }
            catch (DbUpdateException ex) when (IsUniqueFailure(ex)) { /* شمارهٔ تکراری؛ دوباره */ }
        }
    }

    // ---------- تست‌ها ----------

    [Fact]
    public async Task BuilderGroupsByStationAndIgnoresUnfinishedStations()
    {
        var seed = await UniqueSeedAsync();
        var statement = await WithDbAsync(db => InvoiceStatementBuilder.BuildAsync(db, Ws, seed.InvoiceId));

        Assert.NotNull(statement);
        var station = Assert.Single(statement!.Stations);
        Assert.Equal(seed.DoneOrderId, station.WorkOrderId);
        Assert.Equal(60, station.DurationMinutes);
        Assert.True(station.QcApproved);
        // ایستگاه نیمه‌تمام فقط در «نیامده‌ها» گزارش می‌شود
        var pending = Assert.Single(statement.PendingStations);
        Assert.Equal("در حال انجام", pending.Status);
        Assert.DoesNotContain(statement.Stations.SelectMany(s => s.Labor), l => l.Title == "کار نیمه‌تمام");
    }

    [Fact]
    public async Task OnlyDeliveredAndConsumedPartsAreCountedWithTheirIssueDocNumber()
    {
        var seed = await UniqueSeedAsync();
        var statement = await WithDbAsync(db => InvoiceStatementBuilder.BuildAsync(db, Ws, seed.InvoiceId));

        var part = Assert.Single(statement!.Stations.SelectMany(s => s.Parts));
        Assert.Equal(1, part.ConsumedQuantity);       // فقط مصرف واقعی
        Assert.Equal(2, part.IssuedQuantity);         // از دو عدد، یکی برگشت خورده
        Assert.Equal(1, part.ReturnedQuantity);
        Assert.StartsWith("ISSUE-TEST-0001", part.IssueDocNumber);   // حوالهٔ قطعی
        Assert.Equal(620_000, part.LineTotal);
    }

    [Fact]
    public async Task TotalsSplitLaborAndPartsThenApplyDiscountAndTax()
    {
        var seed = await UniqueSeedAsync();
        var statement = await WithDbAsync(db => InvoiceStatementBuilder.BuildAsync(db, Ws, seed.InvoiceId));

        Assert.Equal(850_000, statement!.LaborTotal);
        Assert.Equal(620_000, statement.PartsTotal);
        Assert.Equal(1_470_000, statement.SubTotal);
        Assert.Equal(90_000, statement.Discount);
        Assert.Equal(1_380_000, statement.NetTotal);
        Assert.Equal(124_200, statement.TaxAmount);            // ۹٪ از مشمول
        Assert.Equal(1_504_200, statement.GrandTotal);
        Assert.Equal(1_504_200, statement.Balance);            // پرداخت‌نشده
        Assert.Contains("تومان", statement.AmountInWords);
        Assert.Equal(1, statement.StationCount);
        Assert.Equal(1, statement.PartCount);
        Assert.Equal(1, statement.IssueDocCount);
        Assert.False(statement.IsLocked);                      // تا قفل نشده، سند زنده است
    }

    [Fact]
    public async Task LockingFreezesTheStatementAgainstLaterEdits()
    {
        var seed = await UniqueSeedAsync();

        // قفل کردن سند (همان کاری که هنگام صدور فاکتور انجام می‌شود)
        var locked = await LockViaApiAsync(seed.InvoiceId);
        Assert.NotNull(locked);

        Assert.True(locked!.IsLocked);
        Assert.Equal(1, locked.Version);
        Assert.NotNull(locked.LockedAt);
        var frozenTotal = locked.GrandTotal;

        // بعد از قفل، اجرت ایستگاه و برگشتی قطعه عوض می‌شود
        await WithDbAsync(async db =>
        {
            var service = await db.ServiceRecords.FirstAsync(s => s.Id == seed.LaborServiceId);
            service.LaborCost = 5_000_000;
            var request = await db.PartRequests.FirstAsync(p => p.Id == seed.ConsumedRequestId);
            request.ConsumedQuantity = 2;
            request.ReturnedQuantity = 0;
            await db.SaveChangesAsync();
            return 0;
        });

        var again = await WithDbAsync(async db =>
        {
            var inv = await db.Invoices.AsNoTracking().FirstAsync(i => i.Id == seed.InvoiceId);
            Assert.Equal(90_000, inv.Discount); // فاکتور هم دست‌نخورده می‌ماند
            return inv.Id;
        });
        Assert.Equal(seed.InvoiceId, again);

        var reprinted = await ApiStatementAsync(seed.InvoiceId);
        Assert.NotNull(reprinted);
        Assert.True(reprinted!.IsLocked);
        Assert.Equal(frozenTotal, reprinted.GrandTotal);     // همان عدد قبلی
        Assert.Equal(850_000, reprinted.LaborTotal);
        Assert.Equal(620_000, reprinted.PartsTotal);
    }

    [Fact]
    public async Task PaymentStatusStaysLiveOnALockedStatement()
    {
        var seed = await UniqueSeedAsync();
        await LockViaApiAsync(seed.InvoiceId);
        var before = await ApiStatementAsync(seed.InvoiceId);
        Assert.Equal(0, before!.PaidAmount);
        Assert.Equal(before.GrandTotal, before.Balance);

        await WithDbAsync(async db =>
        {
            var inv = await db.Invoices.FirstAsync(i => i.Id == seed.InvoiceId);
            inv.IsPaid = true;
            await db.SaveChangesAsync();
            return 0;
        });

        var after = await ApiStatementAsync(seed.InvoiceId);
        Assert.True(after!.IsPaid);
        Assert.Equal(after.GrandTotal, after.PaidAmount);
        Assert.Equal(0, after.Balance);
        Assert.Equal(before.GrandTotal, after.GrandTotal);   // مبلغ قفل‌شده تغییر نکرده
    }

    [Fact]
    public async Task LockEndpointIsIdempotentAndStatementReportsVersion()
    {
        var seed = await UniqueSeedAsync();
        var first = await LockViaApiAsync(seed.InvoiceId);
        var second = await LockViaApiAsync(seed.InvoiceId);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first!.Version, second!.Version);
        Assert.Equal(first.LockedAt, second.LockedAt);

        var count = await WithDbAsync(db =>
            db.InvoiceStatementSnapshots.CountAsync(s => s.InvoiceId == seed.InvoiceId));
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task LegacyInvoiceWithoutSnapshotIsReportedAsUnlockedAndCanBeLocked()
    {
        var seed = await UniqueSeedAsync();
        var live = await ApiStatementAsync(seed.InvoiceId);
        Assert.False(live!.IsLocked);

        var locked = await LockViaApiAsync(seed.InvoiceId);
        Assert.True(locked!.IsLocked);
        Assert.Equal(live.GrandTotal, locked.GrandTotal);
        Assert.Equal(1, locked.StationCount);
    }

    [Fact]
    public async Task IssuingAnInvoiceThroughTheApiLocksTheStatement()
    {
        var seed = await UniqueSeedAsync(allStationsDone: true);

        // پذیرش تازه (بدون فاکتور) با یک ایستگاه انجام‌شده و QC تأییدشده
        var receptionId = await WithDbAsync(async db =>
        {
            var source = await db.Receptions.AsNoTracking().FirstAsync(r => r.Id == seed.ReceptionId);
            var sourceOrder = await db.WorkOrders.AsNoTracking().FirstAsync(o => o.Id == seed.DoneOrderId);
            var customer = new Customer { FullName = "مشتری صدور", Mobile = "09120000001" };
            db.Customers.Add(customer);
            await db.SaveChangesAsync();

            var reception = new Reception
            {
                ReceptionNumber = "R-ISSUE-" + Guid.NewGuid().ToString("N")[..6],
                VehicleId = source.VehicleId, ReceivedByCustomerId = customer.Id,
                MileageKm = 1000, FuelLevelPercent = 40, Status = ReceptionStatus.ReadyForDelivery
            };
            db.Receptions.Add(reception);
            await db.SaveChangesAsync();

            var order = new WorkOrder
            {
                ReceptionId = reception.Id, WorkStationId = sourceOrder.WorkStationId, Status = WorkOrderStatus.Done,
                TechnicianName = "تکنسین صدور", StartedAt = new DateTime(2026, 1, 2, 8, 0, 0),
                CompletedAt = new DateTime(2026, 1, 2, 9, 0, 0), ChecklistQcStatus = WorkOrderChecklistQcStatus.Approved
            };
            db.WorkOrders.Add(order);
            await db.SaveChangesAsync();
            db.ServiceRecords.Add(new ServiceRecord
            {
                WorkOrderId = order.Id, ServiceTitle = "سرویس صدور", LaborCost = 700_000, DurationMinutes = 45,
                PerformedAt = new DateTime(2026, 1, 2, 9, 0, 0)
            });
            await db.SaveChangesAsync();
            return reception.Id;
        });

        using var api = factory.CreateApiClient();
        var res = await api.PostAsJsonAsync($"/api/receptions/{receptionId}/invoice",
            new CreateInvoiceRequest { Discount = 20_000, TaxPercent = 9 });
        Assert.True(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
        var invoiceId = (await res.Content.ReadFromJsonAsync<InvoiceDto>())!.Id;

        var statement = await ApiStatementAsync(invoiceId);
        Assert.NotNull(statement);
        Assert.True(statement!.IsLocked);
        Assert.Equal(1, statement.Version);
        Assert.Equal(700_000, statement.SubTotal);
        Assert.Equal(20_000, statement.Discount);
        Assert.Equal(680_000, statement.NetTotal);
        Assert.Equal(61_200, statement.TaxAmount);
        Assert.Equal(741_200, statement.GrandTotal);

        var snapshotCount = await WithDbAsync(db =>
            db.InvoiceStatementSnapshots.CountAsync(s => s.InvoiceId == invoiceId));
        Assert.Equal(1, snapshotCount);
    }

    // ---------- کمکی‌های HTTP ----------

    private async Task<InvoiceStatementDto?> LockViaApiAsync(int invoiceId)
    {
        using var api = factory.CreateApiClient();
        var res = await api.PostAsync($"/api/invoices/{invoiceId}/lock", null);
        if (!res.IsSuccessStatusCode) return null;
        return await res.Content.ReadFromJsonAsync<InvoiceStatementDto>();
    }

    private async Task<InvoiceStatementDto?> ApiStatementAsync(int invoiceId)
    {
        using var api = factory.CreateApiClient();
        var res = await api.GetAsync($"/api/invoices/{invoiceId}/statement");
        if (!res.IsSuccessStatusCode) return null;
        return await res.Content.ReadFromJsonAsync<InvoiceStatementDto>();
    }
}
