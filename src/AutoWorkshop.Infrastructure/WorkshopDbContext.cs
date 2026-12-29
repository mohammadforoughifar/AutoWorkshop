using AutoWorkshop.Domain;
using Totall = AutoWorkshop.Domain.TotallInventory;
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
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<PartCategory> PartCategories => Set<PartCategory>();
    public DbSet<InventoryProductAttribute> InventoryProductAttributes => Set<InventoryProductAttribute>();
    public DbSet<InventoryProductAttributeOption> InventoryProductAttributeOptions => Set<InventoryProductAttributeOption>();
    public DbSet<InventoryProductAttributeValue> InventoryProductAttributeValues => Set<InventoryProductAttributeValue>();
    public DbSet<InventoryDocumentType> InventoryDocumentTypes => Set<InventoryDocumentType>();
    public DbSet<InventoryDocument> InventoryDocuments => Set<InventoryDocument>();
    public DbSet<InventoryDocumentLine> InventoryDocumentLines => Set<InventoryDocumentLine>();
    public DbSet<InventoryStock> InventoryStocks => Set<InventoryStock>();
    public DbSet<InventoryLedgerEntry> InventoryLedgerEntries => Set<InventoryLedgerEntry>();

    // Additive, source-shaped Totall warehouse module (separate physical tables).
    public DbSet<Totall.Product> TotallProducts => Set<Totall.Product>();
    public DbSet<Totall.ProductCategory> TotallProductCategories => Set<Totall.ProductCategory>();
    public DbSet<Totall.Warehouse> TotallWarehouses => Set<Totall.Warehouse>();
    public DbSet<Totall.TotallParty> TotallParties => Set<Totall.TotallParty>();
    public DbSet<Totall.ProductAttributeDef> TotallProductAttributes => Set<Totall.ProductAttributeDef>();
    public DbSet<Totall.ProductAttributeOption> TotallProductAttributeOptions => Set<Totall.ProductAttributeOption>();
    public DbSet<Totall.ProductAttributeValue> TotallProductAttributeValues => Set<Totall.ProductAttributeValue>();
    public DbSet<Totall.ProductVehicleFit> TotallProductVehicleFits => Set<Totall.ProductVehicleFit>();
    public DbSet<Totall.ProductSubstituteLink> TotallProductSubstitutes => Set<Totall.ProductSubstituteLink>();
    public DbSet<Totall.InvDocType> TotallInvDocTypes => Set<Totall.InvDocType>();
    public DbSet<Totall.InvDoc> TotallInvDocs => Set<Totall.InvDoc>();
    public DbSet<Totall.InvDocLine> TotallInvDocLines => Set<Totall.InvDocLine>();
    public DbSet<Totall.InvLedgerEntry> TotallInvLedger => Set<Totall.InvLedgerEntry>();
    public DbSet<Totall.InvStock> TotallInvStocks => Set<Totall.InvStock>();
    public DbSet<Totall.WarehousingSettings> TotallWarehousingSettings => Set<Totall.WarehousingSettings>();

    public DbSet<PartRequest> PartRequests => Set<PartRequest>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<QualityControl> QualityControls => Set<QualityControl>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<InvoiceStatementSnapshot> InvoiceStatementSnapshots => Set<InvoiceStatementSnapshot>();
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
        b.Entity<Part>().HasIndex(p => p.Barcode);
        // پیوند قطعهٔ تعمیرگاه به کالای ERP؛ یکتایی در سرویس همگام‌سازی کنترل می‌شود
        // (ایندکس یکتای فیلترشده بین SQLite و SQL Server قابل حمل نیست).
        b.Entity<Part>().HasIndex(p => p.TotallProductId);
        b.Entity<Part>().Property(p => p.EnName).HasMaxLength(200);
        b.Entity<Part>().Property(p => p.SecondUnit).HasMaxLength(50);
        b.Entity<Part>().Property(p => p.Model).HasMaxLength(100);
        b.Entity<Part>().Property(p => p.PartNumber).HasMaxLength(100);
        b.Entity<Part>().Property(p => p.Barcode).HasMaxLength(100);
        b.Entity<Part>().Property(p => p.Description).HasMaxLength(2000);
        b.Entity<Part>().Property(p => p.Note).HasMaxLength(1000);
        b.Entity<Part>().Property(p => p.UnitFactor).HasPrecision(18, 4);
        b.Entity<Part>().Property(p => p.ReorderPoint).HasPrecision(18, 3);
        b.Entity<Part>().Property(p => p.MaxStock).HasPrecision(18, 3);
        b.Entity<Part>().Property(p => p.MinOrderQty).HasPrecision(18, 3);
        b.Entity<Part>().Property(p => p.Weight).HasPrecision(18, 3);
        b.Entity<Part>().Property(p => p.Length).HasPrecision(18, 3);
        b.Entity<Part>().Property(p => p.Width).HasPrecision(18, 3);
        b.Entity<Part>().Property(p => p.Height).HasPrecision(18, 3);
        b.Entity<Warehouse>().HasData(new Warehouse
        {
            Id = 1, Code = "MAIN", Name = "انبار اصلی", Description = "انبار پیش‌فرض تعمیرگاه",
            IsActive = true, AllowNegativeStock = false, CostingMethod = InventoryCostingMethod.WeightedAverage,
            IsDefault = true, CreatedAt = new DateTime(2026, 12, 22, 0, 0, 0, DateTimeKind.Utc)
        });
        b.Entity<InventoryDocumentType>().HasData(
            new InventoryDocumentType { Id = 1, Code = "OPENING", Name = "افتتاحیه", Kind = InventoryDocumentKind.Opening, RequiresDestinationWarehouse = true, IsSystem = true, IsActive = true, SortOrder = 10 },
            new InventoryDocumentType { Id = 2, Code = "RECEIPT", Name = "رسید انبار", Kind = InventoryDocumentKind.Receipt, RequiresDestinationWarehouse = true, IsSystem = true, IsActive = true, SortOrder = 20 },
            new InventoryDocumentType { Id = 3, Code = "ISSUE", Name = "حواله خروج", Kind = InventoryDocumentKind.Issue, RequiresSourceWarehouse = true, IsSystem = true, IsActive = true, SortOrder = 30 },
            new InventoryDocumentType { Id = 4, Code = "TRANSFER", Name = "انتقال بین انبارها", Kind = InventoryDocumentKind.Transfer, RequiresSourceWarehouse = true, RequiresDestinationWarehouse = true, IsSystem = true, IsActive = true, SortOrder = 40 },
            new InventoryDocumentType { Id = 5, Code = "ADJUSTMENT", Name = "تعدیل موجودی", Kind = InventoryDocumentKind.Adjustment, RequiresDestinationWarehouse = true, IsSystem = true, IsActive = true, SortOrder = 50 },
            new InventoryDocumentType { Id = 6, Code = "RETURN", Name = "رسید برگشت", Kind = InventoryDocumentKind.Return, RequiresDestinationWarehouse = true, IsSystem = true, IsActive = true, SortOrder = 60 });
        b.Entity<Warehouse>().HasIndex(w => w.Code).IsUnique();
        b.Entity<Warehouse>().Property(w => w.Code).HasMaxLength(40);
        b.Entity<Warehouse>().Property(w => w.Name).HasMaxLength(160);
        b.Entity<Warehouse>().Property(w => w.Description).HasMaxLength(1000);
        b.Entity<Warehouse>().HasIndex(w => w.IsDefault).IsUnique().HasFilter("[IsDefault] = 1");
        b.Entity<PartCategory>().HasIndex(c => c.Code).IsUnique();
        b.Entity<PartCategory>().Property(c => c.Code).HasMaxLength(40);
        b.Entity<PartCategory>().Property(c => c.Name).HasMaxLength(160);
        b.Entity<PartCategory>().HasOne(c => c.Parent).WithMany(c => c.Children)
            .HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Part>().HasOne(p => p.PartCategory).WithMany(c => c.Parts)
            .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<InventoryProductAttribute>().HasIndex(a => a.Name);
        b.Entity<InventoryProductAttribute>().HasIndex(a => a.CategoryId);
        b.Entity<InventoryProductAttribute>().Property(a => a.Name).HasMaxLength(120);
        b.Entity<InventoryProductAttribute>().Property(a => a.Code).HasMaxLength(50);
        b.Entity<InventoryProductAttribute>().Property(a => a.Unit).HasMaxLength(50);
        b.Entity<InventoryProductAttribute>().Property(a => a.Description).HasMaxLength(1000);
        b.Entity<InventoryProductAttribute>().HasOne(a => a.Category).WithMany()
            .HasForeignKey(a => a.CategoryId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<InventoryProductAttributeOption>().HasIndex(o => o.AttributeId);
        b.Entity<InventoryProductAttributeOption>().Property(o => o.Title).HasMaxLength(150);
        b.Entity<InventoryProductAttributeOption>().HasOne(o => o.Attribute).WithMany(a => a.Options)
            .HasForeignKey(o => o.AttributeId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<InventoryProductAttributeValue>().HasIndex(v => new { v.PartId, v.AttributeId }).IsUnique();
        b.Entity<InventoryProductAttributeValue>().Property(v => v.TextValue).HasMaxLength(500);
        b.Entity<InventoryProductAttributeValue>().Property(v => v.NumberValue).HasPrecision(18, 4);
        b.Entity<InventoryProductAttributeValue>().HasOne(v => v.Part).WithMany()
            .HasForeignKey(v => v.PartId).OnDelete(DeleteBehavior.Cascade);
        // Avoid SQL Server's multiple-cascade-path restriction (Attribute -> Option -> Value
        // and Attribute -> Value). Attribute deletion explicitly removes values/options in the API.
        b.Entity<InventoryProductAttributeValue>().HasOne(v => v.Attribute).WithMany()
            .HasForeignKey(v => v.AttributeId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<InventoryProductAttributeValue>().HasOne(v => v.Option).WithMany()
            .HasForeignKey(v => v.OptionId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<InventoryDocumentType>().HasIndex(t => t.Code).IsUnique();
        b.Entity<InventoryDocumentType>().Property(t => t.Code).HasMaxLength(40);
        b.Entity<InventoryDocumentType>().Property(t => t.Name).HasMaxLength(120);
        b.Entity<InventoryDocument>().HasIndex(d => d.Number).IsUnique();
        b.Entity<InventoryDocument>().HasIndex(d => new { d.Status, d.DocumentDate });
        b.Entity<InventoryDocument>().Property(d => d.Number).HasMaxLength(40);
        b.Entity<InventoryDocument>().Property(d => d.Reference).HasMaxLength(120);
        b.Entity<InventoryDocument>().Property(d => d.Note).HasMaxLength(1000);
        b.Entity<InventoryDocument>().Property(d => d.CreatedBy).HasMaxLength(120);
        b.Entity<InventoryDocument>().Property(d => d.PostedBy).HasMaxLength(120);
        b.Entity<InventoryDocument>().HasOne(d => d.DocumentType).WithMany().HasForeignKey(d => d.DocumentTypeId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<InventoryDocument>().HasOne(d => d.SourceWarehouse).WithMany().HasForeignKey(d => d.SourceWarehouseId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<InventoryDocument>().HasOne(d => d.DestinationWarehouse).WithMany().HasForeignKey(d => d.DestinationWarehouseId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<InventoryDocument>().HasOne(d => d.ReversalOfDocument).WithMany().HasForeignKey(d => d.ReversalOfDocumentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<InventoryDocument>().HasIndex(d => d.ReversalOfDocumentId);
        b.Entity<InventoryDocument>().HasMany(d => d.Lines).WithOne(l => l.Document).HasForeignKey(l => l.DocumentId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<InventoryDocumentLine>().Property(l => l.Quantity).HasPrecision(18, 3);
        b.Entity<InventoryDocumentLine>().Property(l => l.UnitCost).HasPrecision(18, 4);
        b.Entity<InventoryDocumentLine>().Property(l => l.SalePriceSnapshot).HasPrecision(18, 4);
        b.Entity<InventoryDocumentLine>().Property(l => l.BatchNumber).HasMaxLength(50);
        b.Entity<InventoryDocumentLine>().Property(l => l.SerialNumber).HasMaxLength(80);
        b.Entity<InventoryDocumentLine>().HasIndex(l => new { l.PartId, l.SerialNumber });
        b.Entity<InventoryDocumentLine>().Property(l => l.Note).HasMaxLength(500);
        b.Entity<InventoryDocumentLine>().HasOne(l => l.Part).WithMany().HasForeignKey(l => l.PartId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<InventoryDocumentLine>().HasOne(l => l.PartRequest).WithMany().HasForeignKey(l => l.PartRequestId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<InventoryStock>().HasIndex(s => new { s.PartId, s.WarehouseId }).IsUnique();
        b.Entity<InventoryStock>().Property(s => s.Quantity).HasPrecision(18, 3);
        b.Entity<InventoryStock>().Property(s => s.InventoryValue).HasPrecision(18, 4);
        b.Entity<InventoryStock>().Property(s => s.IsOpeningValueReviewed).HasDefaultValue(false);
        b.Entity<InventoryStock>().HasOne(s => s.Part).WithMany().HasForeignKey(s => s.PartId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<InventoryStock>().HasOne(s => s.Warehouse).WithMany().HasForeignKey(s => s.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<InventoryLedgerEntry>().HasIndex(e => new { e.PartId, e.WarehouseId, e.CreatedAt });
        b.Entity<InventoryLedgerEntry>().HasIndex(e => e.DocumentId);
        b.Entity<InventoryLedgerEntry>().Property(e => e.QuantityChange).HasPrecision(18, 3);
        b.Entity<InventoryLedgerEntry>().Property(e => e.UnitCost).HasPrecision(18, 4);
        b.Entity<InventoryLedgerEntry>().Property(e => e.ValueChange).HasPrecision(18, 4);
        b.Entity<InventoryLedgerEntry>().Property(e => e.BalanceQuantityAfter).HasPrecision(18, 3);
        b.Entity<InventoryLedgerEntry>().Property(e => e.BalanceValueAfter).HasPrecision(18, 4);
        b.Entity<InventoryLedgerEntry>().HasOne(e => e.Document).WithMany().HasForeignKey(e => e.DocumentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<InventoryLedgerEntry>().HasOne(e => e.DocumentLine).WithMany().HasForeignKey(e => e.DocumentLineId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<InventoryLedgerEntry>().HasOne<Part>().WithMany().HasForeignKey(e => e.PartId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<InventoryLedgerEntry>().HasOne<Warehouse>().WithMany().HasForeignKey(e => e.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        // Isolated Totall-shaped warehouse module. Prefixing every physical table avoids
        // collisions with AutoPro's existing Warehouses/InventoryDocuments/Parts tables.
        b.Entity<Totall.Product>().ToTable("TotallProducts");
        b.Entity<Totall.Product>().HasIndex(p => new { p.CompanyId, p.Code });
        b.Entity<Totall.Product>().Property(p => p.PurchasePrice).HasPrecision(18, 2);
        b.Entity<Totall.Product>().Property(p => p.SalePrice).HasPrecision(18, 2);
        b.Entity<Totall.Product>().Property(p => p.SalePrice2).HasPrecision(18, 2);
        b.Entity<Totall.Product>().Property(p => p.InvoiceVatValue).HasPrecision(18, 2);
        b.Entity<Totall.Product>().Property(p => p.VatRate).HasPrecision(6, 2);
        b.Entity<Totall.Product>().Property(p => p.DutyRate).HasPrecision(6, 2);
        b.Entity<Totall.Product>().Property(p => p.OtherTaxRate).HasPrecision(6, 2);
        b.Entity<Totall.Product>().Property(p => p.UnitFactor).HasPrecision(18, 4);
        b.Entity<Totall.Product>().Property(p => p.ReorderPoint).HasPrecision(18, 3);
        b.Entity<Totall.Product>().Property(p => p.MaxStock).HasPrecision(18, 3);
        b.Entity<Totall.Product>().Property(p => p.MinOrderQty).HasPrecision(18, 3);
        b.Entity<Totall.Product>().Property(p => p.Weight).HasPrecision(18, 3);
        b.Entity<Totall.Product>().Property(p => p.Length).HasPrecision(18, 3);
        b.Entity<Totall.Product>().Property(p => p.Width).HasPrecision(18, 3);
        b.Entity<Totall.Product>().Property(p => p.Height).HasPrecision(18, 3);
        b.Entity<Totall.Product>().HasOne(p => p.ProductCategory).WithMany()
            .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.Product>().HasOne(p => p.Warehouse).WithMany()
            .HasForeignKey(p => p.WarehouseId).OnDelete(DeleteBehavior.NoAction);

        b.Entity<Totall.ProductCategory>().ToTable("TotallProductCategories");
        b.Entity<Totall.ProductCategory>().HasIndex(c => c.Code);
        b.Entity<Totall.ProductCategory>().Property(c => c.VatRate).HasPrecision(6, 2);
        b.Entity<Totall.ProductCategory>().HasOne(c => c.Parent).WithMany(c => c.Children)
            .HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.NoAction);

        b.Entity<Totall.Warehouse>().ToTable("TotallWarehouses");
        b.Entity<Totall.TotallParty>().ToTable("TotallParties");
        b.Entity<Totall.TotallParty>().HasIndex(p => new { p.Type, p.Name });
        b.Entity<Totall.Warehouse>().HasIndex(w => w.Code);

        b.Entity<Totall.ProductAttributeDef>().ToTable("TotallProductAttributes");
        b.Entity<Totall.ProductAttributeDef>().HasIndex(a => new { a.CategoryId, a.SortOrder });
        b.Entity<Totall.ProductAttributeDef>().HasOne<Totall.ProductCategory>().WithMany()
            .HasForeignKey(a => a.CategoryId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.ProductAttributeOption>().ToTable("TotallProductAttributeOptions");
        b.Entity<Totall.ProductAttributeOption>().HasOne(o => o.Attribute).WithMany(a => a.Options)
            .HasForeignKey(o => o.AttributeId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.ProductAttributeValue>().ToTable("TotallProductAttributeValues");
        b.Entity<Totall.ProductAttributeValue>().HasIndex(v => new { v.ProductId, v.AttributeId }).IsUnique();
        b.Entity<Totall.ProductAttributeValue>().Property(v => v.NumberValue).HasPrecision(18, 4);
        b.Entity<Totall.ProductAttributeValue>().HasOne(v => v.Product).WithMany(p => p.AttributeValues)
            .HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.ProductAttributeValue>().HasOne(v => v.Attribute).WithMany()
            .HasForeignKey(v => v.AttributeId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.ProductAttributeValue>().HasOne(v => v.Option).WithMany()
            .HasForeignKey(v => v.OptionId).OnDelete(DeleteBehavior.NoAction);

        // سازگاری کالا با مدل خودرو و پیوند جانشینی بین دو کالا (برای جایگزینی هنگام کسری موجودی).
        b.Entity<Totall.ProductVehicleFit>().ToTable("TotallProductVehicleFits");
        b.Entity<Totall.ProductVehicleFit>().HasIndex(f => new { f.ProductId, f.CarKey }).IsUnique();
        b.Entity<Totall.ProductVehicleFit>().HasOne<Totall.Product>().WithMany()
            .HasForeignKey(f => f.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Totall.ProductSubstituteLink>().ToTable("TotallProductSubstitutes");
        b.Entity<Totall.ProductSubstituteLink>().HasIndex(l => new { l.ProductId, l.SubstituteProductId }).IsUnique();
        b.Entity<Totall.ProductSubstituteLink>().HasOne<Totall.Product>().WithMany()
            .HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<Totall.InvDocType>().ToTable("TotallInvDocTypes");
        b.Entity<Totall.InvDocType>().HasIndex(t => t.Code).IsUnique();
        b.Entity<Totall.InvDoc>().ToTable("TotallInvDocs");
        b.Entity<Totall.InvDoc>().HasIndex(d => d.Number).IsUnique();
        b.Entity<Totall.InvDoc>().HasIndex(d => new { d.Status, d.Date });
        b.Entity<Totall.InvDoc>().Property(d => d.TotalQuantity).HasPrecision(18, 3);
        b.Entity<Totall.InvDoc>().Property(d => d.TotalValue).HasPrecision(18, 2);
        b.Entity<Totall.InvDoc>().HasOne(d => d.DocType).WithMany()
            .HasForeignKey(d => d.DocTypeId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.InvDoc>().HasOne(d => d.Warehouse).WithMany()
            .HasForeignKey(d => d.WarehouseId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.InvDoc>().HasOne(d => d.CounterWarehouse).WithMany()
            .HasForeignKey(d => d.CounterWarehouseId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.InvDoc>().HasMany(d => d.Lines).WithOne(l => l.Doc)
            .HasForeignKey(l => l.DocId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<Totall.InvDocLine>().ToTable("TotallInvDocLines");
        b.Entity<Totall.InvDocLine>().HasIndex(l => l.ProductId);
        b.Entity<Totall.InvDocLine>().HasIndex(l => l.PartRequestId);
        b.Entity<Totall.InvDocLine>().HasOne<PartRequest>().WithMany()
            .HasForeignKey(l => l.PartRequestId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.InvDocLine>().Property(l => l.Quantity).HasPrecision(18, 3);
        b.Entity<Totall.InvDocLine>().Property(l => l.UnitPrice).HasPrecision(18, 2);
        b.Entity<Totall.InvDocLine>().Property(l => l.Discount).HasPrecision(18, 2);
        b.Entity<Totall.InvDocLine>().Property(l => l.VatRate).HasPrecision(9, 4);
        b.Entity<Totall.InvDocLine>().Property(l => l.VatAmount).HasPrecision(18, 2);
        b.Entity<Totall.InvDocLine>().Property(l => l.OutCost).HasPrecision(18, 4);
        b.Entity<Totall.InvDocLine>().HasOne(l => l.Product).WithMany()
            .HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.NoAction);

        b.Entity<Totall.InvLedgerEntry>().ToTable("TotallInvLedger");
        b.Entity<Totall.InvLedgerEntry>().HasIndex(e => new { e.ProductId, e.WarehouseId, e.Date });
        b.Entity<Totall.InvLedgerEntry>().HasIndex(e => e.DocId);
        b.Entity<Totall.InvLedgerEntry>().Property(e => e.QtyIn).HasPrecision(18, 3);
        b.Entity<Totall.InvLedgerEntry>().Property(e => e.QtyOut).HasPrecision(18, 3);
        b.Entity<Totall.InvLedgerEntry>().Property(e => e.RemainingQty).HasPrecision(18, 3);
        b.Entity<Totall.InvLedgerEntry>().Property(e => e.BalanceQty).HasPrecision(18, 3);
        b.Entity<Totall.InvLedgerEntry>().Property(e => e.UnitCost).HasPrecision(18, 4);
        b.Entity<Totall.InvLedgerEntry>().Property(e => e.ValueIn).HasPrecision(18, 2);
        b.Entity<Totall.InvLedgerEntry>().Property(e => e.ValueOut).HasPrecision(18, 2);
        b.Entity<Totall.InvLedgerEntry>().Property(e => e.BalanceValue).HasPrecision(18, 2);
        b.Entity<Totall.InvLedgerEntry>().HasOne(e => e.Product).WithMany()
            .HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.InvLedgerEntry>().HasOne(e => e.Warehouse).WithMany()
            .HasForeignKey(e => e.WarehouseId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.InvLedgerEntry>().HasOne(e => e.Doc).WithMany()
            .HasForeignKey(e => e.DocId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.InvLedgerEntry>().HasOne(e => e.DocLine).WithMany()
            .HasForeignKey(e => e.DocLineId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.InvLedgerEntry>().HasOne(e => e.DocType).WithMany()
            .HasForeignKey(e => e.DocTypeId).OnDelete(DeleteBehavior.NoAction);

        b.Entity<Totall.InvStock>().ToTable("TotallInvStocks");
        b.Entity<Totall.InvStock>().HasIndex(s => new { s.ProductId, s.WarehouseId }).IsUnique();
        b.Entity<Totall.InvStock>().Property(s => s.Quantity).HasPrecision(18, 3);
        b.Entity<Totall.InvStock>().Property(s => s.Value).HasPrecision(18, 2);
        b.Entity<Totall.InvStock>().Property(s => s.AvgCost).HasPrecision(18, 4);
        b.Entity<Totall.InvStock>().HasOne(s => s.Product).WithMany()
            .HasForeignKey(s => s.ProductId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Totall.InvStock>().HasOne(s => s.Warehouse).WithMany()
            .HasForeignKey(s => s.WarehouseId).OnDelete(DeleteBehavior.NoAction);

        b.Entity<Totall.WarehousingSettings>().ToTable("TotallWarehousingSettings");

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
        // هر فاکتور یک نسخهٔ قفل‌شده دارد؛ فاکتور اصلاحی نسخهٔ بعدی را می‌سازد.
        var snapshot = b.Entity<InvoiceStatementSnapshot>();
        snapshot.HasIndex(s => new { s.InvoiceId, s.Version }).IsUnique();
        snapshot.Property(s => s.TrackingCode).HasMaxLength(40);
        snapshot.Property(s => s.PayloadHash).HasMaxLength(64);
        snapshot.Property(s => s.CreatedBy).HasMaxLength(100);
        foreach (var money in new[]
        {
            snapshot.Property(s => s.SubTotal), snapshot.Property(s => s.Discount),
            snapshot.Property(s => s.NetTotal), snapshot.Property(s => s.TaxAmount),
            snapshot.Property(s => s.GrandTotal)
        }) money.HasPrecision(18, 2);
        snapshot.HasOne(s => s.Invoice).WithMany().HasForeignKey(s => s.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);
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

    // ── قاعدهٔ سراسری: هیچ عددی در پروژه اعشار ندارد ─────────────────────────────
    // هر مقدار decimal (مبلغ، تعداد، درصد، نرخ، وزن) پیش از ذخیره به عدد صحیح گرد می‌شود.
    // گرد کردن در یک نقطه انجام می‌شود تا همهٔ مسیرهای نوشتن (API، سرویس‌ها، ایمپورت) یکسان باشند.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RoundDecimalValuesToWhole();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RoundDecimalValuesToWhole();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void RoundDecimalValuesToWhole()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            foreach (var property in entry.Metadata.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type != typeof(decimal)) continue;
                // ضریب تبدیل واحد فرعی یک ثابت فنی است (مثلاً ۰٫۵ بسته = ۱ کیلو) و گرد کردن آن موجودی را خراب می‌کند.
                if (property.Name == nameof(Part.UnitFactor)) continue;
                var prop = entry.Property(property.Name);
                if (prop.CurrentValue is decimal value)
                {
                    var whole = Math.Round(value, 0, MidpointRounding.AwayFromZero);
                    if (whole != value) prop.CurrentValue = whole;
                }
            }
        }
    }
}
