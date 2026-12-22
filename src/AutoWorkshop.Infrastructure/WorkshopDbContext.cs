using AutoWorkshop.Domain;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Infrastructure;

public class WorkshopDbContext(DbContextOptions<WorkshopDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<VehicleOwnership> VehicleOwnerships => Set<VehicleOwnership>();
    public DbSet<Reception> Receptions => Set<Reception>();
    public DbSet<DamageMarker> DamageMarkers => Set<DamageMarker>();
    public DbSet<DamagePhoto> DamagePhotos => Set<DamagePhoto>();
    public DbSet<VehicleIssue> VehicleIssues => Set<VehicleIssue>();
    public DbSet<WorkStation> WorkStations => Set<WorkStation>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<ServiceRecord> ServiceRecords => Set<ServiceRecord>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<PartRequest> PartRequests => Set<PartRequest>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<QualityControl> QualityControls => Set<QualityControl>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AccompanyingItemDef> AccompanyingItems => Set<AccompanyingItemDef>();
    public DbSet<Technician> Technicians => Set<Technician>();
    public DbSet<PartShortageCase> PartShortages => Set<PartShortageCase>();
    public DbSet<AppNotification> AppNotifications => Set<AppNotification>();
    public DbSet<RepairEstimate> RepairEstimates => Set<RepairEstimate>();
    public DbSet<RepairEstimateLine> RepairEstimateLines => Set<RepairEstimateLine>();
    public DbSet<DviInspection> DviInspections => Set<DviInspection>();
    public DbSet<DviInspectionItem> DviInspectionItems => Set<DviInspectionItem>();
    public DbSet<DviService> DviServices => Set<DviService>();
    public DbSet<SmsGatewaySettings> SmsGatewaySettings => Set<SmsGatewaySettings>();
    public DbSet<SmsDeliveryLog> SmsDeliveryLogs => Set<SmsDeliveryLog>();
    public DbSet<WorkshopJob> WorkshopJobs => Set<WorkshopJob>();
    public DbSet<WorkshopJobLine> WorkshopJobLines => Set<WorkshopJobLine>();
    public DbSet<CustomerPortalOtp> CustomerPortalOtps => Set<CustomerPortalOtp>();
    public DbSet<CustomerPortalSession> CustomerPortalSessions => Set<CustomerPortalSession>();
    public DbSet<ServiceAppointment> ServiceAppointments => Set<ServiceAppointment>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Vehicle>().HasIndex(v => v.PlateNumber);
        b.Entity<Vehicle>().HasIndex(v => v.Vin);
        b.Entity<Reception>().HasIndex(r => r.ReceptionNumber).IsUnique();
        b.Entity<Reception>().HasIndex(r => r.RelatedReceptionId);
        b.Entity<Reception>().HasOne(r => r.RelatedReception).WithMany(r => r.FollowUpReceptions)
            .HasForeignKey(r => r.RelatedReceptionId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<DamageMarker>().HasIndex(m => m.ReceptionId);
        // Keep the old physical column name while exposing the station checklist semantics in code.
        b.Entity<WorkStation>().Property(s => s.WorkChecklistTemplateJson).HasColumnName("DviChecklistJson");
        b.Entity<WorkOrder>().Property(o => o.ChecklistQcStatus).HasDefaultValue(WorkOrderChecklistQcStatus.Pending);
        b.Entity<WorkOrder>().Property(o => o.StationChecklistJson).HasDefaultValue("[]");
        b.Entity<WorkOrder>().Property(o => o.StationChecklistInitialized).HasDefaultValue(false);
        b.Entity<Part>().HasIndex(p => p.Code).IsUnique();
        b.Entity<AppUser>().HasIndex(u => u.Username).IsUnique();
        b.Entity<AuditLog>().HasIndex(a => a.CreatedAt);
        b.Entity<AuditLog>().HasIndex(a => a.Username);

        foreach (var prop in new[]
        {
            typeof(ServiceRecord).GetProperty(nameof(ServiceRecord.LaborCost))!,
            typeof(Part).GetProperty(nameof(Part.SalePrice))!,
            typeof(Part).GetProperty(nameof(Part.PurchasePrice))!,
            typeof(Invoice).GetProperty(nameof(Invoice.Discount))!,
            typeof(InvoiceLine).GetProperty(nameof(InvoiceLine.UnitPrice))!,
            typeof(PartRequest).GetProperty(nameof(PartRequest.UnitPrice))!
        })
        {
            b.Entity(prop.DeclaringType!).Property(prop.Name).HasPrecision(18, 0);
        }
        b.Entity<Invoice>().Property(i => i.TaxPercent).HasPrecision(5, 2);
        b.Entity<RepairEstimate>().Property(i => i.Discount).HasPrecision(18, 0);
        b.Entity<RepairEstimate>().Property(i => i.TaxPercent).HasPrecision(5, 2);
        b.Entity<RepairEstimate>().HasIndex(e => new { e.ReceptionId, e.Revision }).IsUnique();
        b.Entity<RepairEstimate>().HasIndex(e => e.PublicTokenHash);
        b.Entity<RepairEstimateLine>().Property(l => l.UnitPrice).HasPrecision(18, 0);
        b.Entity<RepairEstimate>().HasMany(e => e.Lines).WithOne(l => l.RepairEstimate)
            .HasForeignKey(l => l.RepairEstimateId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<RepairEstimate>().Property(e => e.Title).HasMaxLength(120);
        b.Entity<RepairEstimate>().Property(e => e.Note).HasMaxLength(1000);
        b.Entity<RepairEstimate>().Property(e => e.PublicTokenHash).HasMaxLength(64);
        b.Entity<RepairEstimate>().Property(e => e.RespondedName).HasMaxLength(120);
        b.Entity<RepairEstimate>().Property(e => e.RespondedMobile).HasMaxLength(30);
        b.Entity<RepairEstimate>().Property(e => e.ResponseNote).HasMaxLength(1000);
        b.Entity<RepairEstimate>().Property(e => e.SignatureSha256).HasMaxLength(64);
        b.Entity<RepairEstimate>().Property(e => e.SignatureConsent).HasMaxLength(2000);
        b.Entity<RepairEstimate>().Property(e => e.SignatureIp).HasMaxLength(64);
        b.Entity<RepairEstimate>().Property(e => e.SignatureUserAgent).HasMaxLength(500);
        b.Entity<RepairEstimate>().Property(e => e.InPersonSignatureContentType).HasMaxLength(50);
        b.Entity<RepairEstimate>().Property(e => e.InPersonSignatureSha256).HasMaxLength(64);
        b.Entity<RepairEstimate>().Property(e => e.InPersonSignatureFileName).HasMaxLength(255);
        b.Entity<RepairEstimate>().Property(e => e.OtpCodeHash).HasMaxLength(64);
        b.Entity<RepairEstimate>().Property(e => e.OtpSalt).HasMaxLength(32);
        b.Entity<RepairEstimate>().Property(e => e.OtpProofHash).HasMaxLength(64);
        b.Entity<RepairEstimateLine>().Property(l => l.Category).HasMaxLength(40);
        b.Entity<RepairEstimateLine>().Property(l => l.Title).HasMaxLength(200);
        b.Entity<RepairEstimateLine>().HasIndex(l => l.DviInspectionItemId);

        // DVI: بازرسی، بندهای چک‌لیست و خدمات ردشده/موکول‌شده.
        b.Entity<DviInspection>().HasIndex(i => i.ReceptionId);
        b.Entity<DviInspection>().Property(i => i.InspectorName).HasMaxLength(120);
        b.Entity<DviInspection>().Property(i => i.Notes).HasMaxLength(2000);
        b.Entity<DviInspection>().HasOne(i => i.Reception).WithMany()
            .HasForeignKey(i => i.ReceptionId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<DviInspectionItem>().HasIndex(i => i.InspectionId);
        b.Entity<DviInspectionItem>().HasIndex(i => i.DamageMarkerId);
        b.Entity<DviInspectionItem>().HasIndex(i => i.EstimateLineId);
        b.Entity<DviInspectionItem>().Property(i => i.Section).HasMaxLength(80);
        b.Entity<DviInspectionItem>().Property(i => i.Title).HasMaxLength(200);
        b.Entity<DviInspectionItem>().Property(i => i.Notes).HasMaxLength(2000);
        b.Entity<DviInspectionItem>().Property(i => i.DispositionNote).HasMaxLength(1000);
        b.Entity<DviInspectionItem>().HasOne(i => i.Inspection).WithMany(i => i.Items)
            .HasForeignKey(i => i.InspectionId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<DviInspectionItem>().HasOne(i => i.DamageMarker).WithMany()
            .HasForeignKey(i => i.DamageMarkerId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<DviService>().HasIndex(s => s.InspectionItemId);
        b.Entity<DviService>().HasIndex(s => s.EstimateLineId);
        b.Entity<DviService>().HasIndex(s => s.WorkshopJobId);
        b.Entity<DviService>().Property(s => s.Title).HasMaxLength(200);
        b.Entity<DviService>().Property(s => s.Category).HasMaxLength(40);
        b.Entity<DviService>().Property(s => s.Reason).HasMaxLength(1000);
        b.Entity<DviService>().Property(s => s.UnitPrice).HasPrecision(18, 0);
        b.Entity<DviService>().HasOne(s => s.InspectionItem).WithMany(i => i.Services)
            .HasForeignKey(s => s.InspectionItemId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<WorkshopJobLine>().HasIndex(l => l.SourceDviServiceId);

        b.Entity<WorkshopJob>().HasIndex(j => j.ReceptionId);
        b.Entity<WorkshopJob>().HasIndex(j => j.WorkOrderId);
        b.Entity<WorkshopJob>().HasIndex(j => j.RepairEstimateId);
        b.Entity<WorkshopJob>().Property(j => j.Title).HasMaxLength(200);
        b.Entity<WorkshopJob>().Property(j => j.Note).HasMaxLength(1000);
        b.Entity<WorkshopJob>().Property(j => j.DeferredReason).HasMaxLength(1000);
        // پیوندهای اختیاری با NoAction/Restrict تا در SQL Server مسیر آبشاری چرخه نسازند.
        b.Entity<WorkshopJob>().HasOne(j => j.Reception).WithMany()
            .HasForeignKey(j => j.ReceptionId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<WorkshopJob>().HasOne(j => j.WorkOrder).WithMany()
            .HasForeignKey(j => j.WorkOrderId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<WorkshopJob>().HasOne(j => j.RepairEstimate).WithMany()
            .HasForeignKey(j => j.RepairEstimateId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<WorkshopJob>().HasOne(j => j.SourceJob).WithMany()
            .HasForeignKey(j => j.SourceJobId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<WorkshopJob>().HasMany(j => j.Lines).WithOne(l => l.Job)
            .HasForeignKey(l => l.JobId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<WorkshopJobLine>().Property(l => l.Category).HasMaxLength(40);
        b.Entity<WorkshopJobLine>().Property(l => l.Title).HasMaxLength(200);
        b.Entity<WorkshopJobLine>().Property(l => l.UnitPrice).HasPrecision(18, 0);
        b.Entity<WorkshopJobLine>().Property(l => l.UnitCostPrice).HasPrecision(18, 0);
        b.Entity<WorkshopJobLine>().Property(l => l.ActualUnitPrice).HasPrecision(18, 0);
        b.Entity<WorkshopJobLine>().Property(l => l.ActualUnitCostPrice).HasPrecision(18, 0);
        b.Entity<WorkshopJobLine>().HasIndex(l => l.SourcePartRequestId);
        b.Entity<WorkshopJobLine>().HasIndex(l => l.SourceServiceId);

        // Portal مشتری و نوبت‌ها: توکن و OTP فقط به‌صورت Hash ذخیره می‌شوند.
        b.Entity<CustomerPortalOtp>().HasIndex(x => x.CustomerId).IsUnique();
        b.Entity<CustomerPortalOtp>().Property(x => x.OtpCodeHash).HasMaxLength(64);
        b.Entity<CustomerPortalOtp>().Property(x => x.OtpSalt).HasMaxLength(32);
        b.Entity<CustomerPortalSession>().HasIndex(x => x.TokenHash).IsUnique();
        b.Entity<CustomerPortalSession>().Property(x => x.TokenHash).HasMaxLength(64);
        b.Entity<CustomerPortalSession>().HasIndex(x => x.ExpiresAt);
        b.Entity<ServiceAppointment>().HasIndex(x => x.StartAt);
        b.Entity<ServiceAppointment>().Property(x => x.Title).HasMaxLength(200);
        b.Entity<ServiceAppointment>().Property(x => x.Note).HasMaxLength(1000);
        b.Entity<CustomerPortalOtp>().HasOne(x => x.Customer).WithMany()
            .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<CustomerPortalSession>().HasOne(x => x.Customer).WithMany()
            .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<ServiceAppointment>().HasOne(x => x.Customer).WithMany()
            .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<ServiceAppointment>().HasOne(x => x.Vehicle).WithMany()
            .HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.NoAction);

        b.Entity<RepairEstimate>().HasIndex(e => e.ExpiresAt);
        b.Entity<SmsGatewaySettings>().Property(s => s.Id).ValueGeneratedNever();
        b.Entity<SmsGatewaySettings>().Property(s => s.SenderNumber).HasMaxLength(30);
        b.Entity<SmsGatewaySettings>().Property(s => s.VerifyTemplate).HasMaxLength(100);
        b.Entity<SmsDeliveryLog>().Property(s => s.MessageType).HasMaxLength(60);
        b.Entity<SmsDeliveryLog>().Property(s => s.MaskedPhone).HasMaxLength(30);
        b.Entity<SmsDeliveryLog>().Property(s => s.ProviderMessageId).HasMaxLength(100);
        b.Entity<SmsDeliveryLog>().Property(s => s.ErrorMessage).HasMaxLength(500);
        b.Entity<SmsDeliveryLog>().HasIndex(s => s.AttemptedAt);
        b.Entity<RepairEstimate>().Ignore(e => e.SubTotal).Ignore(e => e.TaxAmount).Ignore(e => e.GrandTotal);
        b.Entity<Invoice>().Ignore(i => i.SubTotal).Ignore(i => i.GrandTotal);
        b.Entity<InvoiceLine>().Ignore(l => l.LineTotal);
        b.Entity<VehicleOwnership>().Ignore(o => o.IsCurrent);

        b.Entity<Reception>()
            .HasOne(r => r.ReceivedByCustomer).WithMany()
            .HasForeignKey(r => r.ReceivedByCustomerId).OnDelete(DeleteBehavior.Restrict);

        // SQL Server: چند FK آبشاری به یک جدول «چرخه یا چند مسیر آبشاری» می‌سازد و رد می‌شود
        b.Entity<PartShortageCase>()
            .HasOne(c => c.PartRequest).WithMany()
            .HasForeignKey(c => c.PartRequestId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<PartShortageCase>()
            .HasOne(c => c.Reception).WithMany()
            .HasForeignKey(c => c.ReceptionId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<PartShortageCase>()
            .HasOne(c => c.Part).WithMany()
            .HasForeignKey(c => c.PartId).OnDelete(DeleteBehavior.NoAction);
    }
}
