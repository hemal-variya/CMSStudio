using CMSStudio.Domain.Enums;

namespace CMSStudio.Application.DTOs;

// ── Dashboard ──────────────────────────────────────────────────
public class DashboardSummaryDto
{
    public int TotalUsers { get; set; }
    public int TotalPages { get; set; }
    public int PublishedPages { get; set; }
    public int DraftPages { get; set; }
    public int TotalPosts { get; set; }
    public int PublishedPosts { get; set; }
    public int TotalMediaFiles { get; set; }
    public int TotalModules { get; set; }
    public int PublishedModules { get; set; }
    public int TotalRecords { get; set; }
    public int TotalForms { get; set; }
    public int TotalFormSubmissions { get; set; }
    public int ActiveWorkflows { get; set; }

    public List<ChartPointDto> RecordsByModule { get; set; } = [];
    public List<ChartPointDto> ContentPublishingTrend { get; set; } = [];
    public List<DynamicModuleListItemDto> RecentModules { get; set; } = [];
    public List<ActivityLogDto> RecentActivities { get; set; } = [];
    public List<RecentRecordSummaryDto> RecentRecords { get; set; } = [];
}

public record ChartPointDto(string Label, decimal Value, string? Color = null);

public record ActivityLogDto(Guid Id, string? UserName, string Category, string Summary, string Icon, string? LinkUrl, DateTimeOffset CreatedAt);

public record RecentRecordSummaryDto(Guid Id, string ModuleSlug, string ModuleName, string ModuleIcon, string RecordNumber, string DisplayTitle, string? Status, DateTimeOffset CreatedAt);

// ── Dynamic Modules ────────────────────────────────────────────
public class DynamicModuleListItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PluralName { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Icon { get; set; } = "bi-grid";
    public string NavigationGroup { get; set; } = "CRM Modules";
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; }
    public bool IsEnabled { get; set; }
    public int FieldCount { get; set; }
    public int RecordCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
}

public class DynamicModuleDetailDto : DynamicModuleListItemDto
{
    public int DefaultPageSize { get; set; } = 20;
    public string? DefaultSortField { get; set; }
    public string DefaultSortDirection { get; set; } = "desc";
    public string? AutoNumberPrefix { get; set; }
    public List<DynamicFieldDto> Fields { get; set; } = [];
    public List<DynamicRelationshipDto> Relationships { get; set; } = [];
}

public class DynamicModuleSaveRequest
{
    public Guid? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PluralName { get; set; } = string.Empty;
    public string? Slug { get; set; }
    public string? Description { get; set; }
    public string Icon { get; set; } = "bi-grid";
    public string NavigationGroup { get; set; } = "CRM Modules";
    public int SortOrder { get; set; } = 100;
    public bool IsEnabled { get; set; } = true;
    public int DefaultPageSize { get; set; } = 20;
    public string? DefaultSortField { get; set; }
    public string DefaultSortDirection { get; set; } = "desc";
    public string? AutoNumberPrefix { get; set; }
}

public class DynamicFieldDto
{
    public Guid Id { get; set; }
    public Guid DynamicModuleId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DynamicFieldType FieldType { get; set; }
    public string? SectionName { get; set; }
    public string? TabName { get; set; }
    public int ColumnSpan { get; set; } = 6;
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
    public string? TargetModuleName { get; set; }
    public string? TargetDisplayField { get; set; }
    public int SortOrder { get; set; }
    public int GridOrder { get; set; }
    public List<DynamicFieldOptionDto> Options { get; set; } = [];
}

public class DynamicFieldOptionDto
{
    public Guid? Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string? Color { get; set; }
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }
}

public class DynamicFieldSaveRequest
{
    public Guid? Id { get; set; }
    public Guid DynamicModuleId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DynamicFieldType FieldType { get; set; } = DynamicFieldType.Text;
    public string? SectionName { get; set; } = "General";
    public string? TabName { get; set; } = "Details";
    public int ColumnSpan { get; set; } = 6;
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
    public string? OptionsCsv { get; set; }
    public List<DynamicFieldOptionDto> Options { get; set; } = [];
}

public class DynamicRelationshipDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid SourceModuleId { get; set; }
    public string SourceModuleName { get; set; } = string.Empty;
    public string SourceModuleSlug { get; set; } = string.Empty;
    public Guid TargetModuleId { get; set; }
    public string TargetModuleName { get; set; } = string.Empty;
    public string TargetModuleSlug { get; set; } = string.Empty;
    public Guid? SourceFieldId { get; set; }
    public RelationshipType RelationshipType { get; set; }
    public string? InverseLabel { get; set; }
}

// ── Dynamic Records ────────────────────────────────────────────
public class DynamicRecordDto
{
    public Guid Id { get; set; }
    public Guid DynamicModuleId { get; set; }
    public string ModuleSlug { get; set; } = string.Empty;
    public string RecordNumber { get; set; } = string.Empty;
    public string DisplayTitle { get; set; } = string.Empty;
    public string? OwnerId { get; set; }
    public string? OwnerName { get; set; }
    public string? Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public Dictionary<string, string?> Values { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string?> DisplayValues { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<DynamicRecordAttachmentDto> Attachments { get; set; } = [];
    public List<DynamicRecordHistoryDto> History { get; set; } = [];
    public List<RelatedRecordsGroupDto> RelatedGroups { get; set; } = [];
}

public record DynamicRecordAttachmentDto(Guid Id, Guid MediaFileId, string FileName, string PublicUrl, string ContentType, long SizeBytes, string? Description, DateTimeOffset CreatedAt);
public record DynamicRecordHistoryDto(Guid Id, string Action, string? ChangesJson, string? PerformedBy, DateTimeOffset PerformedAt);
public class RelatedRecordsGroupDto
{
    public string ModuleName { get; set; } = string.Empty;
    public string ModuleSlug { get; set; } = string.Empty;
    public string ModuleIcon { get; set; } = "bi-link";
    public string RelationshipName { get; set; } = string.Empty;
    public List<DynamicRecordDto> Records { get; set; } = [];
}

public record LookupOptionDto(Guid Id, string Title, string RecordNumber);

public class CsvImportResultDto
{
    public int TotalRows { get; set; }
    public int ImportedCount { get; set; }
    public int FailedCount { get; set; }
    public List<string> Errors { get; set; } = [];
}

// ── CMS ────────────────────────────────────────────────────────
public class PageDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string ContentHtml { get; set; } = string.Empty;
    public string Template { get; set; } = "Default";
    public Guid? FeaturedImageId { get; set; }
    public string? FeaturedImageUrl { get; set; }
    public ContentStatus Status { get; set; } = ContentStatus.Draft;
    public bool IsHomePage { get; set; }
    public int SortOrder { get; set; }
    public string? AuthorName { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? ScheduledPublishAt { get; set; }
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }
    public string? MetaKeywords { get; set; }
    public string? CanonicalUrl { get; set; }
    public string? OgImageUrl { get; set; }
    public int CurrentVersion { get; set; } = 1;
    public string? ChangeNote { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public List<RevisionDto> Revisions { get; set; } = [];
}

public record RevisionDto(Guid Id, int VersionNumber, string Title, ContentStatus Status, string? ChangeNote, string? CreatedBy, DateTimeOffset CreatedAt);

public class PostDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Excerpt { get; set; }
    public string ContentHtml { get; set; } = string.Empty;
    public Guid? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public Guid? FeaturedImageId { get; set; }
    public string? FeaturedImageUrl { get; set; }
    public ContentStatus Status { get; set; } = ContentStatus.Draft;
    public string? AuthorName { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? ScheduledPublishAt { get; set; }
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }
    public string? MetaKeywords { get; set; }
    public int ViewCount { get; set; }
    public int CurrentVersion { get; set; } = 1;
    public string? ChangeNote { get; set; }
    public List<Guid> TagIds { get; set; } = [];
    public List<string> TagNames { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

public class CategoryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? ParentCategoryId { get; set; }
    public string? ParentCategoryName { get; set; }
    public int PostCount { get; set; }
}

public class TagDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int PostCount { get; set; }
}

public class MenuDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public MenuLocation Location { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public List<MenuItemDto> Items { get; set; } = [];
}

public class MenuItemDto
{
    public Guid Id { get; set; }
    public Guid MenuId { get; set; }
    public Guid? ParentItemId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Url { get; set; }
    public Guid? PageId { get; set; }
    public string? PageTitle { get; set; }
    public string? Icon { get; set; }
    public bool OpenInNewTab { get; set; }
    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }
    public List<MenuItemDto> Children { get; set; } = [];
}

public class MediaFileDto
{
    public Guid Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string PublicUrl { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public MediaCategory Category { get; set; }
    public string? AltText { get; set; }
    public string? Caption { get; set; }
    public Guid? FolderId { get; set; }
    public string? FolderName { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class MediaFolderDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? ParentFolderId { get; set; }
    public int FileCount { get; set; }
}

// ── Security / Users / Roles ───────────────────────────────────
public class UserListDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<string> Roles { get; set; } = [];
}

public class RoleDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int UserCount { get; set; }
    public List<string> PermissionCodes { get; set; } = [];
}

public class PermissionDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
}

public class ModulePermissionDto
{
    public Guid DynamicModuleId { get; set; }
    public string ModuleName { get; set; } = string.Empty;
    public string RoleId { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public bool CanView { get; set; }
    public bool CanCreate { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanExport { get; set; }
    public bool CanImport { get; set; }
    public RecordAccessScope RecordScope { get; set; } = RecordAccessScope.All;
}

// ── Platform: Forms, Workflows, Reports, Audit, Settings ───────
public class FormDefinitionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string SubmitButtonText { get; set; } = "Submit";
    public string SuccessMessage { get; set; } = "Thank you! Your submission has been received.";
    public Guid? TargetModuleId { get; set; }
    public string? TargetModuleName { get; set; }
    public string? NotificationEmail { get; set; }
    public bool IsPublished { get; set; }
    public bool EnableHoneypot { get; set; } = true;
    public int SubmissionCount { get; set; }
    public List<FormFieldDto> Fields { get; set; } = [];
}

public class FormFieldDto
{
    public Guid? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DynamicFieldType FieldType { get; set; } = DynamicFieldType.Text;
    public bool IsRequired { get; set; }
    public string? Placeholder { get; set; }
    public string? OptionsCsv { get; set; }
    public string? TargetModuleFieldName { get; set; }
    public int SortOrder { get; set; }
}

public class WorkflowDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? DynamicModuleId { get; set; }
    public string? ModuleName { get; set; }
    public WorkflowTriggerType TriggerType { get; set; }
    public bool IsActive { get; set; }
    public string? ConditionField { get; set; }
    public string? ConditionOperator { get; set; }
    public string? ConditionValue { get; set; }
    public WorkflowActionType? ActionType { get; set; }
    public string? ActionConfigJson { get; set; }
    public int ExecutionCount { get; set; }
    public DateTimeOffset? LastExecutedAt { get; set; }
}

public class ReportDefinitionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid DynamicModuleId { get; set; }
    public string? ModuleName { get; set; }
    public string? ModuleSlug { get; set; }
    public string? GroupByFieldName { get; set; }
    public string? MetricFieldName { get; set; }
    public ReportAggregateType AggregateType { get; set; } = ReportAggregateType.Count;
    public ReportChartType ChartType { get; set; } = ReportChartType.Bar;
    public bool ShowOnDashboard { get; set; }
}

public class ReportResultDto
{
    public ReportDefinitionDto Definition { get; set; } = null!;
    public decimal TotalValue { get; set; }
    public int RecordCount { get; set; }
    public List<ChartPointDto> Points { get; set; } = [];
}

public record AuditLogDto(Guid Id, string? UserName, string Action, string EntityName, string? EntityId, string? ChangesJson, string? IpAddress, DateTimeOffset Timestamp);

public record NotificationDto(Guid Id, string Title, string Message, string Type, string? LinkUrl, bool IsRead, DateTimeOffset CreatedAt);

public class AppSettingDto
{
    public Guid Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string? Value { get; set; }
    public string Category { get; set; } = "General";
    public bool IsSecret { get; set; }
    public string? Description { get; set; }
}

public record AuthTokenResponse(string AccessToken, DateTimeOffset ExpiresAt, string UserId, string Email, string FullName, List<string> Roles);
