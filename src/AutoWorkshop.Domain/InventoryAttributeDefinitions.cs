namespace AutoWorkshop.Domain;

/// <summary>Typed attribute value formats from the source ERP warehouse catalog.</summary>
public enum InventoryAttributeValueType { Text = 0, Number = 1, Boolean = 2, Date = 3, List = 4 }

public sealed class InventoryProductAttribute
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Code { get; set; }
    public InventoryAttributeValueType ValueType { get; set; }
    public string? Unit { get; set; }
    public int? CategoryId { get; set; }
    public PartCategory? Category { get; set; }
    public bool IsRequired { get; set; }
    public bool ShowInList { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<InventoryProductAttributeOption> Options { get; set; } = new();
}

public sealed class InventoryProductAttributeOption
{
    public int Id { get; set; }
    public int AttributeId { get; set; }
    public InventoryProductAttribute? Attribute { get; set; }
    public string Title { get; set; } = "";
    public int SortOrder { get; set; }
}

/// <summary>Typed value assigned to a workshop part; unique per (Part, Attribute).</summary>
public sealed class InventoryProductAttributeValue
{
    public int Id { get; set; }
    public int PartId { get; set; }
    public Part? Part { get; set; }
    public int AttributeId { get; set; }
    public InventoryProductAttribute? Attribute { get; set; }
    public int? OptionId { get; set; }
    public InventoryProductAttributeOption? Option { get; set; }
    public string? TextValue { get; set; }
    public decimal? NumberValue { get; set; }
    public bool? BoolValue { get; set; }
    public DateTime? DateValue { get; set; }
}

public sealed class InventoryProductAttributeInput
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Code { get; set; }
    public InventoryAttributeValueType ValueType { get; set; }
    public string? Unit { get; set; }
    public int? CategoryId { get; set; }
    public bool IsRequired { get; set; }
    public bool ShowInList { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
    public List<InventoryProductAttributeOptionInput> Options { get; set; } = new();
}

public sealed class InventoryProductAttributeOptionInput
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public int SortOrder { get; set; }
}

public class InventoryProductAttributeValueInput
{
    public int AttributeId { get; set; }
    public int? OptionId { get; set; }
    public string? TextValue { get; set; }
    public decimal? NumberValue { get; set; }
    public bool? BoolValue { get; set; }
    public DateTime? DateValue { get; set; }
}

public sealed class InventoryProductAttributeValueDto : InventoryProductAttributeValueInput
{
    public string AttributeName { get; set; } = "";
    public InventoryAttributeValueType ValueType { get; set; }
    public string? Unit { get; set; }
    public bool IsRequired { get; set; }
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
    public string? Display { get; set; }
    public List<InventoryProductAttributeOptionInput> Options { get; set; } = new();
}

public sealed class InventoryProductAttributeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Code { get; set; }
    public InventoryAttributeValueType ValueType { get; set; }
    public string? Unit { get; set; }
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public bool IsRequired { get; set; }
    public bool ShowInList { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public string? Description { get; set; }
    public int UsageCount { get; set; }
    public List<InventoryProductAttributeOptionInput> Options { get; set; } = new();
}
