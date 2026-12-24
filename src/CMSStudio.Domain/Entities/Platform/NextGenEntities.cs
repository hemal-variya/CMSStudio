using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;

namespace CMSStudio.Domain.Entities.Platform;

public enum DashboardWidgetKind
{
    KpiCard = 0,
    BarChart = 1,
    LineChart = 2,
    PieChart = 3,
    DoughnutChart = 4,
    RecentRecords = 5,
    RecentActivity = 6
}

public enum DashboardDataSource
{
    DynamicModule = 0,
    CmsPages = 1,
    CmsPosts = 2,
    Users = 3,
    Activities = 4,
    AllRecords = 5
}

public class TemplatePackage : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public string SchemaVersion { get; set; } = "1.0";
    public string Category { get; set; } = "General";
    public string Description { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-box-seam";
    public string Author { get; set; } = "CMS Studio";
    public string? MinPlatformVersion { get; set; } = "1.0.0";
    public string ManifestJson { get; set; } = "{}";
    public bool IsSystem { get; set; }
    public bool IsInstalled { get; set; }
    public DateTimeOffset? InstalledAt { get; set; }
    public string? InstalledBy { get; set; }

    public ICollection<TemplateInstallationItem> InstalledItems { get; set; } = new List<TemplateInstallationItem>();
}

public class TemplateInstallationItem : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public Guid TemplatePackageId { get; set; }
    public TemplatePackage TemplatePackage { get; set; } = null!;
    public string ItemType { get; set; } = string.Empty; // Module, Relationship, Report, Workflow
    public Guid ItemId { get; set; }
    public string ItemKey { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class UserDashboard : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public string? OwnerName { get; set; }
    public bool IsShared { get; set; }
    public bool IsDefault { get; set; }
    public string? SharedRolesCsv { get; set; }
    public int DateRangeDays { get; set; } = 30;

    public ICollection<UserDashboardWidget> Widgets { get; set; } = new List<UserDashboardWidget>();
}

public class UserDashboardWidget : AuditableEntity
{
    public Guid UserDashboardId { get; set; }
    public UserDashboard UserDashboard { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public DashboardWidgetKind WidgetKind { get; set; } = DashboardWidgetKind.KpiCard;
    public DashboardDataSource DataSource { get; set; } = DashboardDataSource.DynamicModule;
    public Guid? DynamicModuleId { get; set; }
    public string? GroupByFieldName { get; set; }
    public string? MetricFieldName { get; set; }
    public ReportAggregateType AggregateType { get; set; } = ReportAggregateType.Count;
    public int ColumnSpan { get; set; } = 3;
    public int SortOrder { get; set; }
    public string ColorHex { get; set; } = "#2563eb";
    public int MaxItems { get; set; } = 6;
}
