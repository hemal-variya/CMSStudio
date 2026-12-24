using CMSStudio.Application.Common;
using CMSStudio.Domain.Entities.Platform;
using CMSStudio.Domain.Enums;

namespace CMSStudio.Application.DTOs;

// ── Application Template Gallery ────────────────────────────────
public class TemplateManifestDto
{
    public string SchemaVersion { get; set; } = "1.0";
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public string Category { get; set; } = "Business";
    public string Description { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-box-seam";
    public string Author { get; set; } = "CMS Studio";
    public string MinPlatformVersion { get; set; } = "1.0.0";

    public List<TemplateModuleDef> Modules { get; set; } = [];
    public List<TemplateRelationshipDef> Relationships { get; set; } = [];
    public List<TemplateReportDef> Reports { get; set; } = [];
    public List<TemplateWorkflowDef> Workflows { get; set; } = [];
}

public class TemplateModuleDef
{
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PluralName { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Icon { get; set; } = "bi-grid";
    public string NavigationGroup { get; set; } = "Templates";
    public string? AutoNumberPrefix { get; set; }
    public List<TemplateFieldDef> Fields { get; set; } = [];
}

public class TemplateFieldDef
{
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string FieldType { get; set; } = "Text";
    public bool IsRequired { get; set; }
    public bool IsUnique { get; set; }
    public bool IsReadOnly { get; set; }
    public bool IsPrimaryTitle { get; set; }
    public bool IsFilterable { get; set; }
    public bool ShowInGrid { get; set; } = true;
    public int ColumnSpan { get; set; } = 6;
    public string? DefaultValue { get; set; }
    public string? OptionsCsv { get; set; }
    public string? FormulaExpression { get; set; }
    public string? AutoNumberPrefix { get; set; }
    public string? TargetModuleSlug { get; set; }
}

public class TemplateRelationshipDef
{
    public string Name { get; set; } = string.Empty;
    public string SourceModuleSlug { get; set; } = string.Empty;
    public string TargetModuleSlug { get; set; } = string.Empty;
    public string RelationshipType { get; set; } = "OneToMany";
    public string? InverseLabel { get; set; }
}

public class TemplateReportDef
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string ModuleSlug { get; set; } = string.Empty;
    public string? GroupByFieldName { get; set; }
    public string? MetricFieldName { get; set; }
    public string AggregateType { get; set; } = "Count";
    public string ChartType { get; set; } = "Bar";
}

public class TemplateWorkflowDef
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string ModuleSlug { get; set; } = string.Empty;
    public string TriggerType { get; set; } = "RecordCreated";
    public string? ConditionField { get; set; }
    public string? ConditionOperator { get; set; }
    public string? ConditionValue { get; set; }
    public string ActionType { get; set; } = "CreateNotification";
    public string ActionConfigJson { get; set; } = """{"message":"Workflow triggered for {title} ({number})"}""";
}

public class TemplateListItemDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public string Category { get; set; } = "General";
    public string Description { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-box-seam";
    public string Author { get; set; } = "CMS Studio";
    public bool IsSystem { get; set; }
    public bool IsInstalled { get; set; }
    public DateTimeOffset? InstalledAt { get; set; }
    public int ModuleCount { get; set; }
    public int FieldCount { get; set; }
    public int ReportCount { get; set; }
    public int WorkflowCount { get; set; }
}

public class TemplateDetailDto : TemplateListItemDto
{
    public string SchemaVersion { get; set; } = "1.0";
    public string? MinPlatformVersion { get; set; }
    public string ManifestJson { get; set; } = "{}";
    public TemplateManifestDto Manifest { get; set; } = new();
    public List<string> InstalledItemSummaries { get; set; } = [];
}

// ── Custom Dashboard Builder ────────────────────────────────────
public class UserDashboardDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public string? OwnerName { get; set; }
    public bool IsShared { get; set; }
    public bool IsDefault { get; set; }
    public bool CanEdit { get; set; }
    public string? SharedRolesCsv { get; set; }
    public int DateRangeDays { get; set; } = 30;
    public List<DashboardWidgetItemDto> Widgets { get; set; } = [];
}

public class DashboardWidgetItemDto
{
    public Guid Id { get; set; }
    public Guid UserDashboardId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DashboardWidgetKind WidgetKind { get; set; } = DashboardWidgetKind.KpiCard;
    public DashboardDataSource DataSource { get; set; } = DashboardDataSource.DynamicModule;
    public Guid? DynamicModuleId { get; set; }
    public string? ModuleName { get; set; }
    public string? ModuleSlug { get; set; }
    public string? GroupByFieldName { get; set; }
    public string? MetricFieldName { get; set; }
    public ReportAggregateType AggregateType { get; set; } = ReportAggregateType.Count;
    public int ColumnSpan { get; set; } = 3;
    public int SortOrder { get; set; }
    public string ColorHex { get; set; } = "#2563eb";
    public int MaxItems { get; set; } = 6;
}

public class RenderedDashboardWidgetDto
{
    public DashboardWidgetItemDto Definition { get; set; } = null!;
    public bool IsAuthorized { get; set; } = true;
    public decimal KpiValue { get; set; }
    public string KpiSubtitle { get; set; } = string.Empty;
    public List<ChartPointDto> ChartPoints { get; set; } = [];
    public List<RecentRecordSummaryDto> RecentRecords { get; set; } = [];
    public List<ActivityLogDto> RecentActivities { get; set; } = [];
}

public class SaveWidgetRequest
{
    public Guid? Id { get; set; }
    public Guid UserDashboardId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DashboardWidgetKind WidgetKind { get; set; } = DashboardWidgetKind.KpiCard;
    public DashboardDataSource DataSource { get; set; } = DashboardDataSource.DynamicModule;
    public Guid? DynamicModuleId { get; set; }
    public string? GroupByFieldName { get; set; }
    public string? MetricFieldName { get; set; }
    public ReportAggregateType AggregateType { get; set; } = ReportAggregateType.Count;
    public int ColumnSpan { get; set; } = 4;
    public string ColorHex { get; set; } = "#2563eb";
    public int MaxItems { get; set; } = 6;
}
