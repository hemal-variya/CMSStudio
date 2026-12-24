using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;

namespace CMSStudio.Domain.Entities.CRM;

public class DynamicModule : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PluralName { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Icon { get; set; } = "bi-grid";
    public string NavigationGroup { get; set; } = "CRM Modules";
    public int SortOrder { get; set; } = 100;
    public bool IsPublished { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool IsSystem { get; set; }
    public int DefaultPageSize { get; set; } = 20;
    public string? DefaultSortField { get; set; }
    public string DefaultSortDirection { get; set; } = "desc";
    public string? AutoNumberPrefix { get; set; }
    public int AutoNumberSequence { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }

    public ICollection<DynamicField> Fields { get; set; } = new List<DynamicField>();
    public ICollection<DynamicModuleView> Views { get; set; } = new List<DynamicModuleView>();
    public ICollection<DynamicModuleRelationship> SourceRelationships { get; set; } = new List<DynamicModuleRelationship>();
    public ICollection<DynamicModuleRelationship> TargetRelationships { get; set; } = new List<DynamicModuleRelationship>();
    public ICollection<DynamicRecord> Records { get; set; } = new List<DynamicRecord>();
}

public class DynamicField : AuditableEntity
{
    public Guid DynamicModuleId { get; set; }
    public DynamicModule DynamicModule { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DynamicFieldType FieldType { get; set; } = DynamicFieldType.Text;
    public string? SectionName { get; set; } = "General";
    public string? TabName { get; set; } = "Details";
    public int ColumnSpan { get; set; } = 6; // Bootstrap 12-col grid (6 = half, 12 = full)

    public bool IsRequired { get; set; }
    public bool IsUnique { get; set; }
    public bool IsReadOnly { get; set; }
    public bool IsVisible { get; set; } = true;
    public bool IsSearchable { get; set; } = true;
    public bool IsFilterable { get; set; }
    public bool ShowInGrid { get; set; } = true;
    public bool ShowInExport { get; set; } = true;
    public bool IsPrimaryTitle { get; set; }

    public string? DefaultValue { get; set; }
    public string? Placeholder { get; set; }
    public string? HelpText { get; set; }
    public decimal? MinValue { get; set; }
    public decimal? MaxValue { get; set; }
    public int? MaxLength { get; set; }
    public string? RegexPattern { get; set; }
    public string? ValidationMessage { get; set; }
    public string? FormulaExpression { get; set; }
    public string? AutoNumberPrefix { get; set; }
    public string? ConditionalVisibilityJson { get; set; }

    public Guid? TargetModuleId { get; set; }
    public string? TargetDisplayField { get; set; }

    public int SortOrder { get; set; }
    public int GridOrder { get; set; }

    public ICollection<DynamicFieldOption> Options { get; set; } = new List<DynamicFieldOption>();
}

public class DynamicFieldOption : BaseEntity
{
    public Guid DynamicFieldId { get; set; }
    public DynamicField DynamicField { get; set; } = null!;
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string? Color { get; set; }
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }
}

public class DynamicModuleView : AuditableEntity
{
    public Guid DynamicModuleId { get; set; }
    public DynamicModule DynamicModule { get; set; } = null!;
    public string Name { get; set; } = "Default View";
    public string ViewType { get; set; } = "Grid"; // Grid, Create, Edit, Details
    public string ConfigurationJson { get; set; } = "{}";
    public bool IsDefault { get; set; }
}

public class DynamicModuleRelationship : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public Guid SourceModuleId { get; set; }
    public DynamicModule SourceModule { get; set; } = null!;
    public Guid TargetModuleId { get; set; }
    public DynamicModule TargetModule { get; set; } = null!;
    public Guid? SourceFieldId { get; set; }
    public RelationshipType RelationshipType { get; set; } = RelationshipType.OneToMany;
    public string? InverseLabel { get; set; }
}

public class DynamicRecord : AuditableEntity
{
    public Guid DynamicModuleId { get; set; }
    public DynamicModule DynamicModule { get; set; } = null!;
    public string RecordNumber { get; set; } = string.Empty;
    public string DisplayTitle { get; set; } = string.Empty;
    public string? OwnerId { get; set; }
    public string? OwnerName { get; set; }
    public string? Status { get; set; }

    public ICollection<DynamicRecordValue> Values { get; set; } = new List<DynamicRecordValue>();
    public ICollection<DynamicRecordAttachment> Attachments { get; set; } = new List<DynamicRecordAttachment>();
    public ICollection<DynamicRecordHistory> History { get; set; } = new List<DynamicRecordHistory>();
}

public class DynamicRecordValue : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public Guid DynamicRecordId { get; set; }
    public DynamicRecord DynamicRecord { get; set; } = null!;
    public Guid DynamicFieldId { get; set; }
    public DynamicField DynamicField { get; set; } = null!;
    public string FieldName { get; set; } = string.Empty;

    // Typed storage columns for safe, indexed querying
    public string? TextValue { get; set; }
    public string? LongTextValue { get; set; }
    public long? IntValue { get; set; }
    public decimal? DecimalValue { get; set; }
    public bool? BoolValue { get; set; }
    public DateTimeOffset? DateTimeValue { get; set; }
    public Guid? RelatedRecordId { get; set; }
    public Guid? FileId { get; set; }
    public string? JsonValue { get; set; }
}

public class DynamicRecordAttachment : AuditableEntity
{
    public Guid DynamicRecordId { get; set; }
    public DynamicRecord DynamicRecord { get; set; } = null!;
    public Guid MediaFileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string PublicUrl { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string? Description { get; set; }
}

public class DynamicRecordHistory : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public Guid DynamicRecordId { get; set; }
    public DynamicRecord DynamicRecord { get; set; } = null!;
    public string Action { get; set; } = string.Empty;
    public string? ChangesJson { get; set; }
    public string? PerformedBy { get; set; }
    public DateTimeOffset PerformedAt { get; set; } = DateTimeOffset.UtcNow;
}
