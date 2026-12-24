using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Domain.Entities.CMS;
using CMSStudio.Domain.Entities.CRM;
using CMSStudio.Domain.Entities.Platform;
using CMSStudio.Domain.Entities.Security;
using CMSStudio.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Application.Interfaces;

public interface IApplicationDbContext
{
    DbSet<Tenant> Tenants { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<UserPermission> UserPermissions { get; }
    DbSet<ModulePermission> ModulePermissions { get; }
    DbSet<LoginHistory> LoginHistories { get; }

    DbSet<Page> Pages { get; }
    DbSet<PageRevision> PageRevisions { get; }
    DbSet<Category> Categories { get; }
    DbSet<Tag> Tags { get; }
    DbSet<Post> Posts { get; }
    DbSet<PostTag> PostTags { get; }
    DbSet<PostRevision> PostRevisions { get; }
    DbSet<Menu> Menus { get; }
    DbSet<MenuItem> MenuItems { get; }
    DbSet<MediaFolder> MediaFolders { get; }
    DbSet<MediaFile> MediaFiles { get; }

    DbSet<DynamicModule> DynamicModules { get; }
    DbSet<DynamicField> DynamicFields { get; }
    DbSet<DynamicFieldOption> DynamicFieldOptions { get; }
    DbSet<DynamicModuleView> DynamicModuleViews { get; }
    DbSet<DynamicModuleRelationship> DynamicModuleRelationships { get; }
    DbSet<DynamicRecord> DynamicRecords { get; }
    DbSet<DynamicRecordValue> DynamicRecordValues { get; }
    DbSet<DynamicRecordAttachment> DynamicRecordAttachments { get; }
    DbSet<DynamicRecordHistory> DynamicRecordHistories { get; }

    DbSet<FormDefinition> FormDefinitions { get; }
    DbSet<FormField> FormFields { get; }
    DbSet<FormSubmission> FormSubmissions { get; }
    DbSet<Workflow> Workflows { get; }
    DbSet<WorkflowRule> WorkflowRules { get; }
    DbSet<WorkflowAction> WorkflowActions { get; }
    DbSet<WorkflowExecution> WorkflowExecutions { get; }
    DbSet<ReportDefinition> ReportDefinitions { get; }
    DbSet<DashboardWidget> DashboardWidgets { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<EmailTemplate> EmailTemplates { get; }
    DbSet<AppSetting> AppSettings { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<ActivityLog> ActivityLogs { get; }
    DbSet<TemplatePackage> TemplatePackages { get; }
    DbSet<TemplateInstallationItem> TemplateInstallationItems { get; }
    DbSet<UserDashboard> UserDashboards { get; }
    DbSet<UserDashboardWidget> UserDashboardWidgets { get; }
    DbSet<SearchHistory> SearchHistories { get; }
    DbSet<SavedModuleView> SavedModuleViews { get; }
    DbSet<RecordComment> RecordComments { get; }
    DbSet<NotificationPreference> NotificationPreferences { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface ICurrentUserService
{
    string? UserId { get; }
    string? UserName { get; }
    string? Email { get; }
    string? IpAddress { get; }
    bool IsAuthenticated { get; }
    IReadOnlyList<string> Roles { get; }
}

public interface ITenantContext
{
    Guid TenantId { get; }
}

public interface IFileStorageService
{
    Task<Result<MediaFileDto>> SaveFileAsync(Stream stream, string originalFileName, string contentType, long length, Guid? folderId = null, string? altText = null, CancellationToken ct = default);
    Task<Result> DeleteFileAsync(string storedPath, CancellationToken ct = default);
    bool ValidateFileSignature(Stream stream, string extension, out string detectedCategory);
}

public interface IExcelExportService
{
    byte[] BuildWorkbook(string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string?>> rows);
}

public interface IAuditService
{
    Task LogAsync(string action, string entityName, string? entityId, object? changes = null, CancellationToken ct = default);
    Task LogActivityAsync(string category, string summary, string icon = "bi-activity", string? linkUrl = null, CancellationToken ct = default);
}

public interface INotificationService
{
    Task NotifyUserAsync(string userId, string title, string message, string type = "Info", string? linkUrl = null, CancellationToken ct = default);
    Task NotifyAdminsAsync(string title, string message, string type = "Info", string? linkUrl = null, CancellationToken ct = default);
    Task<List<NotificationDto>> GetRecentAsync(string userId, int count = 15, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default);
    Task MarkAsReadAsync(Guid notificationId, string userId, CancellationToken ct = default);
    Task MarkAllAsReadAsync(string userId, CancellationToken ct = default);
}

public interface IEmailService
{
    Task<bool> SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default);
}

public interface IPermissionService
{
    Task<bool> HasPermissionAsync(string userId, string permissionCode, CancellationToken ct = default);
    Task<HashSet<string>> GetUserPermissionsAsync(string userId, CancellationToken ct = default);
    Task<bool> CanAccessModuleAsync(string userId, Guid moduleId, string action, CancellationToken ct = default);
    Task<RecordAccessScope> GetRecordScopeAsync(string userId, Guid moduleId, CancellationToken ct = default);
}

public interface IJwtTokenService
{
    Task<AuthTokenResponse> CreateTokenAsync(string userId, string email, string fullName, IList<string> roles, CancellationToken ct = default);
}

public interface IDynamicModuleService
{
    Task<List<DynamicModuleListItemDto>> GetModulesAsync(bool publishedOnly = false, CancellationToken ct = default);
    Task<List<DynamicModuleListItemDto>> GetSidebarModulesForUserAsync(string userId, CancellationToken ct = default);
    Task<DynamicModuleDetailDto?> GetModuleByIdAsync(Guid id, CancellationToken ct = default);
    Task<DynamicModuleDetailDto?> GetModuleBySlugAsync(string slug, CancellationToken ct = default);
    Task<Result<DynamicModuleDetailDto>> SaveModuleAsync(DynamicModuleSaveRequest request, CancellationToken ct = default);
    Task<Result<DynamicFieldDto>> SaveFieldAsync(DynamicFieldSaveRequest request, CancellationToken ct = default);
    Task<Result> DeleteFieldAsync(Guid fieldId, CancellationToken ct = default);
    Task<Result> ReorderFieldsAsync(Guid moduleId, IReadOnlyList<Guid> orderedFieldIds, CancellationToken ct = default);
    Task<Result> PublishModuleAsync(Guid moduleId, CancellationToken ct = default);
    Task<Result> UnpublishModuleAsync(Guid moduleId, CancellationToken ct = default);
    Task<Result> DeleteModuleAsync(Guid moduleId, CancellationToken ct = default);
    Task<Result<DynamicRelationshipDto>> AddRelationshipAsync(Guid sourceModuleId, Guid targetModuleId, string name, RelationshipType type, string? inverseLabel, CancellationToken ct = default);
    Task<Result> DeleteRelationshipAsync(Guid relationshipId, CancellationToken ct = default);
}

public interface IDynamicRecordService
{
    Task<PagedResult<DynamicRecordDto>> GetRecordsAsync(string moduleSlug, QueryOptions options, string? currentUserId = null, CancellationToken ct = default);
    Task<DynamicRecordDto?> GetRecordByIdAsync(string moduleSlug, Guid recordId, CancellationToken ct = default);
    Task<Result<DynamicRecordDto>> CreateRecordAsync(string moduleSlug, IDictionary<string, string?> values, string? ownerId = null, CancellationToken ct = default);
    Task<Result<DynamicRecordDto>> UpdateRecordAsync(string moduleSlug, Guid recordId, IDictionary<string, string?> values, CancellationToken ct = default);
    Task<Result> DeleteRecordAsync(string moduleSlug, Guid recordId, CancellationToken ct = default);
    Task<Result<int>> BulkDeleteAsync(string moduleSlug, IReadOnlyList<Guid> recordIds, CancellationToken ct = default);
    Task<List<LookupOptionDto>> GetLookupOptionsAsync(Guid targetModuleId, string? search = null, CancellationToken ct = default);
    Task<byte[]> ExportCsvAsync(string moduleSlug, QueryOptions options, CancellationToken ct = default);
    Task<byte[]> ExportExcelAsync(string moduleSlug, QueryOptions options, CancellationToken ct = default);
    Task<Result<CsvImportResultDto>> ImportCsvAsync(string moduleSlug, Stream csvStream, CancellationToken ct = default);
    Task<Result<DynamicRecordAttachmentDto>> AddAttachmentAsync(string moduleSlug, Guid recordId, Guid mediaFileId, string? description, CancellationToken ct = default);
    Task<Result> DeleteAttachmentAsync(Guid attachmentId, CancellationToken ct = default);
}

public interface ICmsService
{
    Task<PagedResult<PageDto>> GetPagesAsync(QueryOptions options, bool publishedOnly = false, CancellationToken ct = default);
    Task<PageDto?> GetPageByIdAsync(Guid id, CancellationToken ct = default);
    Task<PageDto?> GetPublishedPageBySlugAsync(string slug, CancellationToken ct = default);
    Task<PageDto?> GetHomePageAsync(CancellationToken ct = default);
    Task<Result<PageDto>> SavePageAsync(PageDto dto, CancellationToken ct = default);
    Task<Result> SetPageStatusAsync(Guid id, ContentStatus status, CancellationToken ct = default);
    Task<Result> DeletePageAsync(Guid id, CancellationToken ct = default);

    Task<PagedResult<PostDto>> GetPostsAsync(QueryOptions options, bool publishedOnly = false, string? categorySlug = null, string? tagSlug = null, CancellationToken ct = default);
    Task<PostDto?> GetPostByIdAsync(Guid id, CancellationToken ct = default);
    Task<PostDto?> GetPublishedPostBySlugAsync(string slug, CancellationToken ct = default);
    Task<Result<PostDto>> SavePostAsync(PostDto dto, CancellationToken ct = default);
    Task<Result> SetPostStatusAsync(Guid id, ContentStatus status, CancellationToken ct = default);
    Task<Result> DeletePostAsync(Guid id, CancellationToken ct = default);

    Task<List<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default);
    Task<Result<CategoryDto>> SaveCategoryAsync(CategoryDto dto, CancellationToken ct = default);
    Task<Result> DeleteCategoryAsync(Guid id, CancellationToken ct = default);

    Task<List<TagDto>> GetTagsAsync(CancellationToken ct = default);
    Task<Result<TagDto>> SaveTagAsync(TagDto dto, CancellationToken ct = default);
    Task<Result> DeleteTagAsync(Guid id, CancellationToken ct = default);

    Task<List<MenuDto>> GetMenusAsync(CancellationToken ct = default);
    Task<MenuDto?> GetMenuByCodeAsync(string code, bool enabledOnly = false, CancellationToken ct = default);
    Task<Result<MenuDto>> SaveMenuAsync(MenuDto dto, CancellationToken ct = default);
    Task<Result<MenuItemDto>> SaveMenuItemAsync(MenuItemDto dto, CancellationToken ct = default);
    Task<Result> DeleteMenuItemAsync(Guid itemId, CancellationToken ct = default);

    Task<List<MediaFolderDto>> GetMediaFoldersAsync(CancellationToken ct = default);
    Task<Result<MediaFolderDto>> CreateMediaFolderAsync(string name, Guid? parentId = null, CancellationToken ct = default);
    Task<PagedResult<MediaFileDto>> GetMediaFilesAsync(QueryOptions options, Guid? folderId = null, MediaCategory? category = null, CancellationToken ct = default);
    Task<Result> DeleteMediaFileAsync(Guid id, CancellationToken ct = default);

    Task<int> PublishDueScheduledContentAsync(CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(int days = 30, CancellationToken ct = default);
}

public interface IFormService
{
    Task<List<FormDefinitionDto>> GetFormsAsync(CancellationToken ct = default);
    Task<FormDefinitionDto?> GetFormByIdAsync(Guid id, CancellationToken ct = default);
    Task<FormDefinitionDto?> GetPublishedFormBySlugAsync(string slug, CancellationToken ct = default);
    Task<Result<FormDefinitionDto>> SaveFormAsync(FormDefinitionDto dto, CancellationToken ct = default);
    Task<Result> DeleteFormAsync(Guid id, CancellationToken ct = default);
    Task<Result<Guid>> SubmitFormAsync(string slug, IDictionary<string, string?> values, string? ipAddress, string? userAgent, string? honeypot, CancellationToken ct = default);
    Task<List<FormSubmission>> GetSubmissionsAsync(Guid formId, CancellationToken ct = default);
    Task<byte[]> ExportSubmissionsCsvAsync(Guid formId, CancellationToken ct = default);
    Task<byte[]> ExportSubmissionsExcelAsync(Guid formId, CancellationToken ct = default);
}

public interface IWorkflowService
{
    Task<List<WorkflowDto>> GetWorkflowsAsync(CancellationToken ct = default);
    Task<Result<WorkflowDto>> SaveWorkflowAsync(WorkflowDto dto, CancellationToken ct = default);
    Task<Result> ToggleWorkflowAsync(Guid id, bool isActive, CancellationToken ct = default);
    Task<Result> DeleteWorkflowAsync(Guid id, CancellationToken ct = default);
    Task<List<WorkflowExecution>> GetExecutionsAsync(int take = 50, CancellationToken ct = default);
    Task ExecuteForRecordAsync(WorkflowTriggerType trigger, Guid moduleId, DynamicRecord record, CancellationToken ct = default);
}

public interface IReportService
{
    Task<List<ReportDefinitionDto>> GetReportsAsync(CancellationToken ct = default);
    Task<Result<ReportDefinitionDto>> SaveReportAsync(ReportDefinitionDto dto, CancellationToken ct = default);
    Task<Result> DeleteReportAsync(Guid id, CancellationToken ct = default);
    Task<Result<ReportResultDto>> RunReportAsync(Guid reportId, DateTimeOffset? from = null, DateTimeOffset? to = null, CancellationToken ct = default);
    Task<Result<byte[]>> ExportReportCsvAsync(Guid reportId, CancellationToken ct = default);
    Task<Result<byte[]>> ExportReportExcelAsync(Guid reportId, CancellationToken ct = default);
}

public interface ISettingsService
{
    Task<List<AppSettingDto>> GetAllAsync(CancellationToken ct = default);
    Task<string?> GetValueAsync(string key, CancellationToken ct = default);
    Task<Result> SaveSettingsAsync(IDictionary<string, string?> settings, CancellationToken ct = default);
}

public interface ITemplateService
{
    Task<List<TemplateListItemDto>> GetTemplatesAsync(string? search = null, string? category = null, CancellationToken ct = default);
    Task<TemplateDetailDto?> GetTemplateByIdAsync(Guid id, CancellationToken ct = default);
    Task<Result<TemplateDetailDto>> ImportTemplateAsync(string manifestJson, bool isSystem = false, CancellationToken ct = default);
    Task<Result<TemplateDetailDto>> DuplicateTemplateAsync(Guid id, CancellationToken ct = default);
    Task<Result> InstallTemplateAsync(Guid id, CancellationToken ct = default);
    Task<Result> UninstallTemplateAsync(Guid id, CancellationToken ct = default);
    Task<Result<string>> ExportTemplateJsonAsync(Guid id, CancellationToken ct = default);
    Task<Result> DeleteTemplateAsync(Guid id, CancellationToken ct = default);
}

public interface IDashboardBuilderService
{
    Task<List<UserDashboardDto>> GetAccessibleDashboardsAsync(string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<UserDashboardDto?> GetDashboardAsync(Guid id, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result<UserDashboardDto>> SaveDashboardAsync(UserDashboardDto dto, string userId, string? userName, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result<UserDashboardDto>> DuplicateDashboardAsync(Guid id, string userId, string? userName, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result> DeleteDashboardAsync(Guid id, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result<DashboardWidgetItemDto>> SaveWidgetAsync(SaveWidgetRequest request, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result> DeleteWidgetAsync(Guid widgetId, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result> ReorderWidgetsAsync(Guid dashboardId, IReadOnlyList<Guid> orderedWidgetIds, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<List<RenderedDashboardWidgetDto>> RenderWidgetsAsync(Guid dashboardId, int dateRangeDays, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
}

public interface IGlobalSearchService
{
    Task<GlobalSearchResponseDto> SearchAsync(string query, string? category, string userId, IReadOnlyList<string> roles, int page = 1, int pageSize = 20, bool recordHistory = true, CancellationToken ct = default);
    Task<List<GlobalSearchHitDto>> SuggestAsync(string query, string userId, IReadOnlyList<string> roles, int limit = 8, CancellationToken ct = default);
    Task<List<string>> GetRecentQueriesAsync(string userId, int count = 8, CancellationToken ct = default);
}

public interface ISavedViewService
{
    Task<List<SavedModuleViewDto>> GetViewsForModuleAsync(Guid moduleId, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<SavedModuleViewDto?> GetViewByIdAsync(Guid id, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result<SavedModuleViewDto>> SaveViewAsync(SavedModuleViewDto dto, string userId, string? userName, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result<SavedModuleViewDto>> DuplicateViewAsync(Guid id, string userId, string? userName, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result> DeleteViewAsync(Guid id, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
}

public interface ICommentService
{
    Task<List<RecordCommentDto>> GetCommentsAsync(Guid recordId, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result<RecordCommentDto>> AddCommentAsync(string moduleSlug, Guid recordId, string body, string userId, string userName, CancellationToken ct = default);
    Task<Result<RecordCommentDto>> UpdateCommentAsync(Guid commentId, string body, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<Result> DeleteCommentAsync(Guid commentId, string userId, IReadOnlyList<string> roles, CancellationToken ct = default);
}

public interface INotificationPreferenceService
{
    Task<NotificationPreferenceDto> GetAsync(string userId, CancellationToken ct = default);
    Task SaveAsync(string userId, NotificationPreferenceDto dto, CancellationToken ct = default);
}
