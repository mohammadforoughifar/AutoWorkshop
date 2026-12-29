using AutoWorkshop.Domain;
using AutoWorkshop.Domain.TotallInventory;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Infrastructure;

/// <summary>
/// ساخت مدل چاپ فاکتور: صورت‌کار به تفکیک ایستگاه، قطعات حواله‌شده و مصرف‌شده،
/// جمع‌بندی مالی و هویت تعمیرگاه. مشترک بین API و تست‌ها.
/// </summary>
public static class InvoiceStatementBuilder
{
    /// <param name="setting">دسترسی به تنظیمات تعمیرگاه؛ کلید بدون پیشوند «Workshop:».</param>
public static async Task<InvoiceStatementDto?> BuildAsync(WorkshopDbContext db, Func<string, string?> setting, int invoiceId)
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

    string? ws(string key) => setting(key);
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
            Name = ws("Name") ?? "اتوپرو",
            Tagline = ws("Tagline") ?? "تعمیرگاه تخصصی خودرو",
            Address = ws("Address") ?? "",
            Phone = ws("Phone") ?? "",
            Mobile = ws("Mobile") ?? "",
            EconomicCode = ws("EconomicCode") ?? "",
            GuildId = ws("GuildId") ?? "",
            TaxFileNumber = ws("TaxFileNumber") ?? "",
            WarrantyText = ws("WarrantyText") ?? "",
            PortalBaseUrl = ws("PortalBaseUrl") ?? ""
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

}
