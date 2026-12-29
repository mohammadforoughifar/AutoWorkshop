using System.ComponentModel.DataAnnotations;

namespace AutoWorkshop.Domain.TotallInventory;

// Phase 1: additive, source-shaped inventory model. Physical tables are prefixed
// so this module can coexist with AutoPro's existing Warehouse/Inventory tables.
public enum StockNature { Increase = 0, Decrease = 1, Neutral = 2 }
public enum InvDocStatus { Draft = 0, Confirmed = 1, Cancelled = 2 }
public enum ValuationMethod { Average = 0, Fifo = 1, Lifo = 2 }
public enum WarehouseKind { Main = 0, Sub = 1, Consignment = 2, Scrap = 3, Production = 4, Transit = 5 }
public enum TotallPartyType { Customer = 0, Supplier = 1 }
public enum AttributeValueType { Text = 0, Number = 1, Boolean = 2, Date = 3, List = 4 }

public sealed class ProductCategory
{
    public int Id { get; set; }
    public int? CompanyId { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(30)] public string? Code { get; set; }
    public int? ParentId { get; set; }
    public ProductCategory? Parent { get; set; }
    public List<ProductCategory> Children { get; set; } = new();
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public ValuationMethod? Valuation { get; set; }
    public bool? IsVatIncluded { get; set; }
    public decimal? VatRate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class Warehouse
{
    public int Id { get; set; }
    public int? CompanyId { get; set; }
    [MaxLength(30)] public string? Code { get; set; }
    [MaxLength(150)] public string Name { get; set; } = "";
    public WarehouseKind Kind { get; set; }
    [MaxLength(250)] public string? Address { get; set; }
    [MaxLength(50)] public string? Phone { get; set; }
    [MaxLength(120)] public string? KeeperName { get; set; }
    public bool IsDefault { get; set; }
    public bool AllowNegative { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Note { get; set; }
}

// Mirrors the source Product catalog record (the source service uses its legacy
// Products table as the catalog for the new Inv* document/stock tables).
public sealed class TotallParty
{
    public int Id { get; set; }
    public TotallPartyType Type { get; set; }
    [MaxLength(180)] public string Name { get; set; } = "";
    [MaxLength(30)] public string? Phone { get; set; }
    [MaxLength(30)] public string? Mobile { get; set; }
    [MaxLength(300)] public string? Address { get; set; }
    [MaxLength(50)] public string? TaxId { get; set; }
    [MaxLength(20)] public string? PostalCode { get; set; }
    public string? Note { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class Product
{
    public int Id { get; set; }
    public int? CompanyId { get; set; }
    [MaxLength(50)] public string Code { get; set; } = "";
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(200)] public string? EnName { get; set; }
    [MaxLength(50)] public string Unit { get; set; } = "عدد";
    [MaxLength(50)] public string? SecondUnit { get; set; }
    public decimal? UnitFactor { get; set; }
    [MaxLength(100)] public string? Category { get; set; }
    public int? CategoryId { get; set; }
    public ProductCategory? ProductCategory { get; set; }
    [MaxLength(100)] public string? Barcode { get; set; }
    [MaxLength(100)] public string? Brand { get; set; }
    [MaxLength(100)] public string? Model { get; set; }
    [MaxLength(100)] public string? PartNumber { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsService { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public ValuationMethod? Valuation { get; set; }
    public decimal SalePrice2 { get; set; }
    [MaxLength(20)] public string? TaxCode { get; set; }
    [MaxLength(20)] public string? TaxUnitCode { get; set; }
    public bool IsVatIncluded { get; set; }
    public decimal VatRate { get; set; }
    public decimal? InvoiceVatValue { get; set; }
    public decimal DutyRate { get; set; }
    public decimal OtherTaxRate { get; set; }
    [MaxLength(30)] public string? CustomsCode { get; set; }
    [MaxLength(80)] public string? CountryOfOrigin { get; set; }
    public int? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal MaxStock { get; set; }
    public decimal MinOrderQty { get; set; }
    [MaxLength(50)] public string? ShelfCode { get; set; }
    public bool TrackBatch { get; set; }
    public bool TrackSerial { get; set; }
    public bool TrackExpiry { get; set; }
    public int? ShelfLifeDays { get; set; }
    public decimal? Weight { get; set; }
    public decimal? Length { get; set; }
    public decimal? Width { get; set; }
    public decimal? Height { get; set; }
    public string? Description { get; set; }
    public string? Note { get; set; }
    [MaxLength(300)] public string? ImageUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<ProductAttributeValue> AttributeValues { get; set; } = new();
}

public sealed class ProductAttributeDef
{
    public int Id { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(50)] public string? Code { get; set; }
    public AttributeValueType ValueType { get; set; }
    [MaxLength(50)] public string? Unit { get; set; }
    public int? CategoryId { get; set; }
    public bool IsRequired { get; set; }
    public bool ShowInList { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<ProductAttributeOption> Options { get; set; } = new();
}

public sealed class ProductAttributeOption
{
    public int Id { get; set; }
    public int AttributeId { get; set; }
    public ProductAttributeDef? Attribute { get; set; }
    [MaxLength(150)] public string Title { get; set; } = "";
    public int SortOrder { get; set; }
}

public sealed class ProductAttributeValue
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int AttributeId { get; set; }
    public ProductAttributeDef? Attribute { get; set; }
    public int? OptionId { get; set; }
    public ProductAttributeOption? Option { get; set; }
    public string? TextValue { get; set; }
    public decimal? NumberValue { get; set; }
    public bool? BoolValue { get; set; }
    public DateTime? DateValue { get; set; }
}

public sealed class InvDocType
{
    public int Id { get; set; }
    [MaxLength(30)] public string Code { get; set; } = "";
    [MaxLength(120)] public string Name { get; set; } = "";
    public StockNature Nature { get; set; }
    public bool IsTransfer { get; set; }
    public bool RequiresParty { get; set; }
    public bool RequiresPrice { get; set; }
    [MaxLength(10)] public string? NumberPrefix { get; set; }
    [MaxLength(30)] public string? Color { get; set; }
    [MaxLength(50)] public string? Icon { get; set; }
    public bool IsSystem { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class InvDoc
{
    public int Id { get; set; }
    [MaxLength(30)] public string Number { get; set; } = "";
    public int DocTypeId { get; set; }
    public InvDocType? DocType { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public int? CounterWarehouseId { get; set; }
    public Warehouse? CounterWarehouse { get; set; }
    // Kept as a source-compatible identifier until AutoPro party mapping is approved.
    public int? PartyId { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string? RefNumber { get; set; }
    public string? Description { get; set; }
    public InvDocStatus Status { get; set; } = InvDocStatus.Draft;
    public decimal TotalQuantity { get; set; }
    public decimal TotalValue { get; set; }
    [MaxLength(80)] public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [MaxLength(80)] public string? ConfirmedBy { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public List<InvDocLine> Lines { get; set; } = new();
}

public sealed class InvDocLine
{
    public int Id { get; set; }
    public int DocId { get; set; }
    public InvDoc? Doc { get; set; }
    public int RowNo { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    /// <summary>Direct link from a workshop part request to its Totall issue-voucher line.</summary>
    public int? PartRequestId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; }
    public bool IsVatIncluded { get; set; }
    public decimal VatRate { get; set; }
    public decimal VatAmount { get; set; }
    [MaxLength(50)] public string? BatchNo { get; set; }
    [MaxLength(80)] public string? SerialNo { get; set; }
    public DateTime? ExpiryDate { get; set; }
    [MaxLength(300)] public string? Description { get; set; }
    public string? AttributeValuesJson { get; set; }
    public decimal? OutCost { get; set; }
}

public sealed class InvLedgerEntry
{
    public long Id { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public DateTime Date { get; set; }
    public int DocId { get; set; }
    public InvDoc? Doc { get; set; }
    public int DocLineId { get; set; }
    public InvDocLine? DocLine { get; set; }
    public int DocTypeId { get; set; }
    public InvDocType? DocType { get; set; }
    public StockNature Nature { get; set; }
    [MaxLength(30)] public string Number { get; set; } = "";
    [MaxLength(300)] public string? Description { get; set; }
    public decimal QtyIn { get; set; }
    public decimal QtyOut { get; set; }
    public decimal UnitCost { get; set; }
    public decimal ValueIn { get; set; }
    public decimal ValueOut { get; set; }
    public decimal BalanceQty { get; set; }
    public decimal BalanceValue { get; set; }
    public decimal RemainingQty { get; set; }
    public int Seq { get; set; }
}

public sealed class InvStock
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public decimal Quantity { get; set; }
    public decimal Value { get; set; }
    public decimal AvgCost { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class ProductCategoryInput
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Code { get; set; }
    public int? ParentId { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public ValuationMethod? Valuation { get; set; }
    public bool? IsVatIncluded { get; set; }
    public decimal? VatRate { get; set; }
}

public sealed class ProductCategoryDto : ProductCategoryInput
{
    public string? ParentName { get; set; }
    public string FullPath { get; set; } = "";
    public int Depth { get; set; }
    /// <summary>تعداد زیرگروه‌های مستقیم؛ برای نمایش شمارنده در درخت.</summary>
    public int ChildCount { get; set; }
    /// <summary>تعداد کالاهای ثبت‌شده در همین گروه.</summary>
    public int ProductCount { get; set; }
}

public class ProductAttributeInput
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Code { get; set; }
    public AttributeValueType ValueType { get; set; }
    public string? Unit { get; set; }
    public int? CategoryId { get; set; }
    public bool IsRequired { get; set; }
    public bool ShowInList { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
    public List<ProductAttributeOptionInput> Options { get; set; } = new();
}

public sealed class ProductAttributeOptionInput
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public int SortOrder { get; set; }
}

public sealed class ProductAttributeDto : ProductAttributeInput
{
    public string? CategoryName { get; set; }
    public int UsageCount { get; set; }
}

public class ProductAttributeValueInput
{
    public int AttributeId { get; set; }
    public int? OptionId { get; set; }
    public string? TextValue { get; set; }
    public decimal? NumberValue { get; set; }
    public bool? BoolValue { get; set; }
    public DateTime? DateValue { get; set; }
}

public sealed class ProductAttributeValueDto : ProductAttributeValueInput
{
    public string AttributeName { get; set; } = "";
    public AttributeValueType ValueType { get; set; }
    public string? Unit { get; set; }
    public bool IsRequired { get; set; }
    public List<ProductAttributeOptionInput> Options { get; set; } = new();
}

public class WarehouseInput
{
    public int Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = "";
    public WarehouseKind Kind { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? KeeperName { get; set; }
    public bool IsDefault { get; set; }
    public bool AllowNegative { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Note { get; set; }
}

public sealed class WarehouseDto : WarehouseInput
{
    public decimal TotalQuantity { get; set; }
    public decimal TotalValue { get; set; }
    public int ItemCount { get; set; }
    public int DocumentCount { get; set; }
}

public class ProductInput
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? EnName { get; set; }
    public string Unit { get; set; } = "عدد";
    public string? SecondUnit { get; set; }
    public decimal? UnitFactor { get; set; }
    public string? Category { get; set; }
    public int? CategoryId { get; set; }
    public string? Barcode { get; set; }
    public string? Brand { get; set; }
    public string? Model { get; set; }
    public string? PartNumber { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsService { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal SalePrice2 { get; set; }
    public ValuationMethod? Valuation { get; set; }
    public string? TaxCode { get; set; }
    public string? TaxUnitCode { get; set; }
    public bool IsVatIncluded { get; set; }
    public decimal VatRate { get; set; }
    public decimal? InvoiceVatValue { get; set; }
    public decimal DutyRate { get; set; }
    public decimal OtherTaxRate { get; set; }
    public string? CustomsCode { get; set; }
    public string? CountryOfOrigin { get; set; }
    public int? WarehouseId { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal MaxStock { get; set; }
    public decimal MinOrderQty { get; set; }
    public string? ShelfCode { get; set; }
    public bool TrackBatch { get; set; }
    public bool TrackSerial { get; set; }
    public bool TrackExpiry { get; set; }
    public int? ShelfLifeDays { get; set; }
    public decimal? Weight { get; set; }
    public decimal? Length { get; set; }
    public decimal? Width { get; set; }
    public decimal? Height { get; set; }
    public string? Description { get; set; }
    public string? Note { get; set; }
    public string? ImageUrl { get; set; }
    public List<ProductAttributeValueInput> Attributes { get; set; } = new();
    /// <summary>کلید مدل‌های خودروی سازگار (از کاتالوگ <see cref="CarModels"/>) — کالای مشترک بین چند خودرو. null یعنی دست‌نخورده بماند.</summary>
    public List<string>? VehicleKeys { get; set; }
    /// <summary>کالاهای جانشین/معادل که در زمان کسری موجودی قابل پیشنهاد هستند. null یعنی دست‌نخورده بماند.</summary>
    public List<ProductSubstituteInput>? Substitutes { get; set; }
}

public sealed class ProductDto : ProductInput
{
    public string? CategoryName { get; set; }
    public string? WarehouseName { get; set; }
    public decimal TotalStock { get; set; }
    public decimal StockValue { get; set; }
    public decimal AvgCost { get; set; }
    public List<ProductAttributeValueDto> AttributeDetails { get; set; } = new();
    public List<ProductSubstituteDto> SubstituteDetails { get; set; } = new();
}

public sealed class ProductPageResult
{
    public List<ProductDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Skip { get; set; }
    public int Take { get; set; }
}

public class InvDocTypeInput
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public StockNature Nature { get; set; } = StockNature.Increase;
    public bool IsTransfer { get; set; }
    public bool RequiresParty { get; set; }
    public bool RequiresPrice { get; set; }
    public string? NumberPrefix { get; set; }
    public string? Color { get; set; }
    public string? Icon { get; set; }
    public bool IsSystem { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public string? Description { get; set; }
}

public sealed class InvDocTypeDto : InvDocTypeInput
{
    public int DocCount { get; set; }
    public string NatureTitle => Nature switch
    {
        StockNature.Increase => "افزایشی (رسید)",
        StockNature.Decrease => "کاهشی (حواله)",
        _ => IsTransfer ? "خنثی (انتقال بین انبار)" : "خنثی (بدون اثر)"
    };
}

public class InvDocLineInput
{
    public int Id { get; set; }
    public int RowNo { get; set; }
    public int ProductId { get; set; }
    public int? PartRequestId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; }
    public decimal DiscountInput { get; set; }
    public bool IsVatIncluded { get; set; }
    public decimal VatRate { get; set; }
    public string? BatchNo { get; set; }
    public string? SerialNo { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? Description { get; set; }
    public List<ProductAttributeValueInput> Attributes { get; set; } = new();
}

public sealed class InvDocLineDto : InvDocLineInput
{
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal CurrentStock { get; set; }
    public decimal OutCost { get; set; }
    public decimal VatAmount { get; set; }
    public decimal Amount => Quantity * UnitPrice - Discount + VatAmount;
}

public class InvDocInput
{
    public int Id { get; set; }
    public string? Number { get; set; }
    public int DocTypeId { get; set; }
    public int WarehouseId { get; set; }
    public int? CounterWarehouseId { get; set; }
    public int? PartyId { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public string? RefNumber { get; set; }
    public string? Description { get; set; }
    public List<InvDocLineInput> Lines { get; set; } = new();
}

public sealed class InvDocDto
{
    public int Id { get; set; }
    public string? Number { get; set; }
    public int DocTypeId { get; set; }
    public int WarehouseId { get; set; }
    public int? CounterWarehouseId { get; set; }
    public int? PartyId { get; set; }
    public DateTime Date { get; set; }
    public string? RefNumber { get; set; }
    public string? Description { get; set; }
    public List<InvDocLineDto> Lines { get; set; } = new();
    public string DocTypeName { get; set; } = "";
    public string? DocTypeColor { get; set; }
    public string? DocTypeIcon { get; set; }
    public StockNature Nature { get; set; }
    public bool IsTransfer { get; set; }
    public string? WarehouseName { get; set; }
    public string? CounterWarehouseName { get; set; }
    public string? PartyName { get; set; }
    public InvDocStatus Status { get; set; }
    public decimal TotalQuantity { get; set; }
    public decimal TotalValue { get; set; }
    public int LineCount { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ConfirmedBy { get; set; }
    public DateTime? ConfirmedAt { get; set; }
}

public sealed class InvDocPageResult
{
    public List<InvDocDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public sealed class TotallInvStockRow
{
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string Unit { get; set; } = "";
    public string? CategoryName { get; set; }
    public int WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public decimal Quantity { get; set; }
    public decimal AvgCost { get; set; }
    public decimal Value { get; set; }
    public decimal ReorderPoint { get; set; }
    public bool BelowReorder => ReorderPoint > 0 && Quantity <= ReorderPoint;
}

public sealed class TotallInvStockPage
{
    public List<TotallInvStockRow> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public sealed class TotallInvKardexRow
{
    public DateTime Date { get; set; }
    public int DocId { get; set; }
    public int WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public string? PartyName { get; set; }
    public string Number { get; set; } = "";
    public string DocTypeName { get; set; } = "";
    public StockNature Nature { get; set; }
    public string? Description { get; set; }
    public decimal InQty { get; set; }
    public decimal InPrice { get; set; }
    public decimal InValue { get; set; }
    public decimal OutQty { get; set; }
    public decimal OutPrice { get; set; }
    public decimal OutValue { get; set; }
    public decimal BalanceQty { get; set; }
    public decimal BalanceValue { get; set; }
    public decimal BalanceAvg => BalanceQty != 0 ? BalanceValue / BalanceQty : 0;
    public bool FromWarehouseDoc => true;
}

public sealed class TotallInvKardexResult
{
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string Unit { get; set; } = "";
    public string? WarehouseName { get; set; }
    public ValuationMethod Method { get; set; }
    public string MethodTitle { get; set; } = "";
    public decimal OpeningQty { get; set; }
    public decimal OpeningValue { get; set; }
    public List<TotallInvKardexRow> Rows { get; set; } = new();
    public decimal TotalInQty { get; set; }
    public decimal TotalInValue { get; set; }
    public decimal TotalOutQty { get; set; }
    public decimal TotalOutValue { get; set; }
    public decimal ClosingQty { get; set; }
    public decimal ClosingValue { get; set; }
}

public class TotallPartyInput
{
    public int Id { get; set; }
    public TotallPartyType Type { get; set; }
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Mobile { get; set; }
    public string? Address { get; set; }
    public string? TaxId { get; set; }
    public string? PostalCode { get; set; }
    public string? Note { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class TotallPartyDto : TotallPartyInput
{
    public int DocCount { get; set; }
}

public class WarehousingSettingsInput
{
    public string CostingMethod { get; set; } = "Average";
    public bool AllowNegativeStock { get; set; }
    public decimal DefaultVatRate { get; set; } = 10m;
    public decimal DefaultDutyRate { get; set; }
    public int CategoryCodeLength { get; set; } = 2;
    public int ProductCodeLength { get; set; } = 4;
    public bool AutoCodeFromCategory { get; set; }
    public string CodeDelimiter { get; set; } = "";
}

public sealed class WarehousingSettingsDto : WarehousingSettingsInput
{
    public int Id { get; set; }
}

public sealed class WarehousingSettings
{
    public int Id { get; set; }
    [MaxLength(20)] public string CostingMethod { get; set; } = "Average";
    public bool AllowNegativeStock { get; set; }
    public decimal DefaultVatRate { get; set; } = 10m;
    public decimal DefaultDutyRate { get; set; }
    public int CategoryCodeLength { get; set; } = 2;
    public int ProductCodeLength { get; set; } = 4;
    public bool AutoCodeFromCategory { get; set; }
    [MaxLength(10)] public string CodeDelimiter { get; set; } = "";
}

// ===================== ورود/خروجی اکسل «تعریف کالا» =====================
public sealed class ProductExcelErrorDto
{
    public int Row { get; set; }
    public string Message { get; set; } = "";
}

public sealed class ProductExcelImportResultDto
{
    public bool DryRun { get; set; }
    public int Total { get; set; }
    public int Added { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
    public List<ProductExcelErrorDto> Errors { get; set; } = new();
    public string FileName { get; set; } = "";
}
