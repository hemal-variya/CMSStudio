using CMSStudio.Domain.Common;

namespace CMSStudio.Domain.Entities.Platform;

public class SearchHistory : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public string UserId { get; set; } = string.Empty;
    public string Query { get; set; } = string.Empty;
    public int ResultCount { get; set; }
    public DateTimeOffset SearchedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class SavedModuleView : AuditableEntity
{
    public Guid DynamicModuleId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ViewMode { get; set; } = "Grid"; // Grid, Kanban, Calendar
    public string OwnerId { get; set; } = string.Empty;
    public string? OwnerName { get; set; }
    public bool IsShared { get; set; }
    public bool IsDefault { get; set; }
    public string? SharedRolesCsv { get; set; }
    public string? ColumnsJson { get; set; }
    public string? SortBy { get; set; }
    public string SortDirection { get; set; } = "desc";
    public string? FilterLogic { get; set; } = "AND"; // AND, OR
    public string? FiltersJson { get; set; } // Array of { field, operator, value }
    public string? GroupByFieldName { get; set; }
    public string? DateFieldName { get; set; }
    public string? EndDateFieldName { get; set; }
}

public class RecordComment : AuditableEntity
{
    public Guid DynamicRecordId { get; set; }
    public string ModuleSlug { get; set; } = string.Empty;
    public string AuthorId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? MentionedUserIdsJson { get; set; }
    public bool IsEdited { get; set; }
    public DateTimeOffset? EditedAt { get; set; }
}

public class NotificationPreference : AuditableEntity
{
    public string UserId { get; set; } = string.Empty;
    public bool InAppEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; }
    public bool WorkflowAlerts { get; set; } = true;
    public bool CommentMentions { get; set; } = true;
    public bool RecordUpdates { get; set; } = true;
}
