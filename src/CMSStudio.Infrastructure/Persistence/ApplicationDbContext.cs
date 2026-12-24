using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Entities.CMS;
using CMSStudio.Domain.Entities.CRM;
using CMSStudio.Domain.Entities.Platform;
using CMSStudio.Domain.Entities.Security;
using CMSStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Infrastructure.Persistence;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>, IApplicationDbContext
{
    private readonly ICurrentUserService? _currentUser;
    private readonly ITenantContext? _tenantContext;

    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        ICurrentUserService? currentUser = null,
        ITenantContext? tenantContext = null)
        : base(options)
    {
        _currentUser = currentUser;
        _tenantContext = tenantContext;
    }

    public Guid ActiveTenantId => _tenantContext?.TenantId ?? AuditableEntity.DefaultTenantId;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
    public DbSet<ModulePermission> ModulePermissions => Set<ModulePermission>();
    public DbSet<LoginHistory> LoginHistories => Set<LoginHistory>();

    public DbSet<Page> Pages => Set<Page>();
    public DbSet<PageRevision> PageRevisions => Set<PageRevision>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PostTag> PostTags => Set<PostTag>();
    public DbSet<PostRevision> PostRevisions => Set<PostRevision>();
    public DbSet<Menu> Menus => Set<Menu>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<MediaFolder> MediaFolders => Set<MediaFolder>();
    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();

    public DbSet<DynamicModule> DynamicModules => Set<DynamicModule>();
    public DbSet<DynamicField> DynamicFields => Set<DynamicField>();
    public DbSet<DynamicFieldOption> DynamicFieldOptions => Set<DynamicFieldOption>();
    public DbSet<DynamicModuleView> DynamicModuleViews => Set<DynamicModuleView>();
    public DbSet<DynamicModuleRelationship> DynamicModuleRelationships => Set<DynamicModuleRelationship>();
    public DbSet<DynamicRecord> DynamicRecords => Set<DynamicRecord>();
    public DbSet<DynamicRecordValue> DynamicRecordValues => Set<DynamicRecordValue>();
    public DbSet<DynamicRecordAttachment> DynamicRecordAttachments => Set<DynamicRecordAttachment>();
    public DbSet<DynamicRecordHistory> DynamicRecordHistories => Set<DynamicRecordHistory>();

    public DbSet<FormDefinition> FormDefinitions => Set<FormDefinition>();
    public DbSet<FormField> FormFields => Set<FormField>();
    public DbSet<FormSubmission> FormSubmissions => Set<FormSubmission>();
    public DbSet<Workflow> Workflows => Set<Workflow>();
    public DbSet<WorkflowRule> WorkflowRules => Set<WorkflowRule>();
    public DbSet<WorkflowAction> WorkflowActions => Set<WorkflowAction>();
    public DbSet<WorkflowExecution> WorkflowExecutions => Set<WorkflowExecution>();
    public DbSet<ReportDefinition> ReportDefinitions => Set<ReportDefinition>();
    public DbSet<DashboardWidget> DashboardWidgets => Set<DashboardWidget>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();
    public DbSet<TemplatePackage> TemplatePackages => Set<TemplatePackage>();
    public DbSet<TemplateInstallationItem> TemplateInstallationItems => Set<TemplateInstallationItem>();
    public DbSet<UserDashboard> UserDashboards => Set<UserDashboard>();
    public DbSet<UserDashboardWidget> UserDashboardWidgets => Set<UserDashboardWidget>();
    public DbSet<SearchHistory> SearchHistories => Set<SearchHistory>();
    public DbSet<SavedModuleView> SavedModuleViews => Set<SavedModuleView>();
    public DbSet<RecordComment> RecordComments => Set<RecordComment>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Tenant & Security
        builder.Entity<Tenant>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Slug).HasMaxLength(80);
        });

        builder.Entity<Permission>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(120);
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.Category).HasMaxLength(80);
        });

        builder.Entity<RolePermission>(e =>
        {
            e.HasIndex(x => new { x.RoleId, x.PermissionId }).IsUnique();
            e.HasOne(x => x.Permission).WithMany(p => p.RolePermissions).HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UserPermission>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.PermissionId }).IsUnique();
            e.HasOne(x => x.Permission).WithMany(p => p.UserPermissions).HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ModulePermission>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.RoleId, x.DynamicModuleId }).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<LoginHistory>(e =>
        {
            e.HasIndex(x => x.AttemptedAt);
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
        });

        // CMS
        builder.Entity<Page>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Slug });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Slug).HasMaxLength(220);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.FeaturedImage).WithMany().HasForeignKey(x => x.FeaturedImageId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<PageRevision>(e =>
        {
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
            e.HasOne(x => x.Page).WithMany(p => p.Revisions).HasForeignKey(x => x.PageId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Category>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Slug });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.ParentCategory).WithMany(c => c.Children).HasForeignKey(x => x.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Tag>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Slug });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<Post>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Slug });
            e.HasIndex(x => new { x.TenantId, x.Status, x.PublishedAt });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.Title).HasMaxLength(220);
            e.Property(x => x.Slug).HasMaxLength(240);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Category).WithMany(c => c.Posts).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.FeaturedImage).WithMany().HasForeignKey(x => x.FeaturedImageId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<PostTag>(e =>
        {
            e.HasKey(x => new { x.PostId, x.TagId });
            e.HasOne(x => x.Post).WithMany(p => p.PostTags).HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Tag).WithMany(t => t.PostTags).HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PostRevision>(e =>
        {
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
            e.HasOne(x => x.Post).WithMany(p => p.Revisions).HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Menu>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Code });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<MenuItem>(e =>
        {
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Menu).WithMany(m => m.Items).HasForeignKey(x => x.MenuId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ParentItem).WithMany(m => m.Children).HasForeignKey(x => x.ParentItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Page).WithMany().HasForeignKey(x => x.PageId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<MediaFolder>(e =>
        {
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.ParentFolder).WithMany(f => f.Children).HasForeignKey(x => x.ParentFolderId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MediaFile>(e =>
        {
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Folder).WithMany(f => f.Files).HasForeignKey(x => x.FolderId).OnDelete(DeleteBehavior.SetNull);
        });

        // Dynamic CRM
        builder.Entity<DynamicModule>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Slug });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.DisplayName).HasMaxLength(100);
            e.Property(x => x.PluralName).HasMaxLength(100);
            e.Property(x => x.Slug).HasMaxLength(100);
            e.Property(x => x.Icon).HasMaxLength(60);
            e.Property(x => x.NavigationGroup).HasMaxLength(60);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<DynamicField>(e =>
        {
            e.HasIndex(x => new { x.DynamicModuleId, x.Name });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.Name).HasMaxLength(64);
            e.Property(x => x.Label).HasMaxLength(100);
            e.Property(x => x.MinValue).HasPrecision(18, 4);
            e.Property(x => x.MaxValue).HasPrecision(18, 4);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.DynamicModule).WithMany(m => m.Fields).HasForeignKey(x => x.DynamicModuleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DynamicFieldOption>(e =>
        {
            e.Property(x => x.Label).HasMaxLength(120);
            e.Property(x => x.Value).HasMaxLength(120);
            e.HasOne(x => x.DynamicField).WithMany(f => f.Options).HasForeignKey(x => x.DynamicFieldId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DynamicModuleView>(e =>
        {
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.DynamicModule).WithMany(m => m.Views).HasForeignKey(x => x.DynamicModuleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DynamicModuleRelationship>(e =>
        {
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.SourceModule).WithMany(m => m.SourceRelationships).HasForeignKey(x => x.SourceModuleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TargetModule).WithMany(m => m.TargetRelationships).HasForeignKey(x => x.TargetModuleId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DynamicRecord>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.DynamicModuleId, x.CreatedAt });
            e.HasIndex(x => new { x.TenantId, x.DynamicModuleId, x.DisplayTitle });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RecordNumber).HasMaxLength(40);
            e.Property(x => x.DisplayTitle).HasMaxLength(250);
            e.Property(x => x.Status).HasMaxLength(80);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.DynamicModule).WithMany(m => m.Records).HasForeignKey(x => x.DynamicModuleId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DynamicRecordValue>(e =>
        {
            e.HasIndex(x => new { x.DynamicRecordId, x.DynamicFieldId }).IsUnique();
            e.HasIndex(x => new { x.DynamicFieldId, x.TextValue });
            e.HasIndex(x => new { x.DynamicFieldId, x.DecimalValue });
            e.HasIndex(x => new { x.DynamicFieldId, x.DateTimeValue });
            e.HasIndex(x => new { x.DynamicFieldId, x.RelatedRecordId });
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
            e.Property(x => x.FieldName).HasMaxLength(64);
            e.Property(x => x.TextValue).HasMaxLength(450);
            e.Property(x => x.DecimalValue).HasPrecision(18, 4);
            e.HasOne(x => x.DynamicRecord).WithMany(r => r.Values).HasForeignKey(x => x.DynamicRecordId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.DynamicField).WithMany().HasForeignKey(x => x.DynamicFieldId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DynamicRecordAttachment>(e =>
        {
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.DynamicRecord).WithMany(r => r.Attachments).HasForeignKey(x => x.DynamicRecordId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DynamicRecordHistory>(e =>
        {
            e.HasIndex(x => new { x.DynamicRecordId, x.PerformedAt });
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
            e.HasOne(x => x.DynamicRecord).WithMany(r => r.History).HasForeignKey(x => x.DynamicRecordId).OnDelete(DeleteBehavior.Cascade);
        });

        // Platform
        builder.Entity<FormDefinition>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Slug });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<FormField>(e =>
        {
            e.HasOne(x => x.FormDefinition).WithMany(f => f.Fields).HasForeignKey(x => x.FormDefinitionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<FormSubmission>(e =>
        {
            e.HasIndex(x => new { x.FormDefinitionId, x.SubmittedAt });
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
            e.HasOne(x => x.FormDefinition).WithMany(f => f.Submissions).HasForeignKey(x => x.FormDefinitionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Workflow>(e =>
        {
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<WorkflowRule>(e =>
        {
            e.HasOne(x => x.Workflow).WithMany(w => w.Rules).HasForeignKey(x => x.WorkflowId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WorkflowAction>(e =>
        {
            e.HasOne(x => x.Workflow).WithMany(w => w.Actions).HasForeignKey(x => x.WorkflowId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WorkflowExecution>(e =>
        {
            e.HasIndex(x => new { x.WorkflowId, x.ExecutedAt });
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
            e.HasOne(x => x.Workflow).WithMany(w => w.Executions).HasForeignKey(x => x.WorkflowId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ReportDefinition>(e =>
        {
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<DashboardWidget>(e =>
        {
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<Notification>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
        });

        builder.Entity<EmailTemplate>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Code });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<AppSetting>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Key });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<AuditLog>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Timestamp });
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
        });

        builder.Entity<ActivityLog>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
        });

        // Next-Gen Platform: Template Gallery & Custom Dashboards
        builder.Entity<TemplatePackage>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.Code });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.Code).HasMaxLength(100);
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.Version).HasMaxLength(32);
            e.Property(x => x.Category).HasMaxLength(60);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<TemplateInstallationItem>(e =>
        {
            e.HasIndex(x => new { x.TemplatePackageId, x.ItemType });
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
            e.HasOne(x => x.TemplatePackage).WithMany(t => t.InstalledItems).HasForeignKey(x => x.TemplatePackageId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UserDashboard>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.OwnerId });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<UserDashboardWidget>(e =>
        {
            e.HasIndex(x => new { x.UserDashboardId, x.SortOrder });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.Title).HasMaxLength(120);
            e.Property(x => x.ColorHex).HasMaxLength(20);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.UserDashboard).WithMany(d => d.Widgets).HasForeignKey(x => x.UserDashboardId).OnDelete(DeleteBehavior.Cascade);
        });

        // v1.2 Productivity
        builder.Entity<SearchHistory>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.UserId, x.SearchedAt });
            e.HasQueryFilter(x => x.TenantId == ActiveTenantId);
            e.Property(x => x.Query).HasMaxLength(160);
        });

        builder.Entity<SavedModuleView>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.DynamicModuleId });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.ViewMode).HasMaxLength(20);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<RecordComment>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.DynamicRecordId, x.CreatedAt });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.ModuleSlug).HasMaxLength(100);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<NotificationPreference>(e =>
        {
            e.HasIndex(x => new { x.TenantId, x.UserId }).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == ActiveTenantId);
            e.Property(x => x.RowVersion).IsRowVersion();
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var user = _currentUser?.UserName ?? _currentUser?.Email ?? "system";
        var tenantId = ActiveTenantId;

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = entry.Entity.CreatedAt == default ? now : entry.Entity.CreatedAt;
                entry.Entity.CreatedBy ??= user;
                if (entry.Entity.TenantId == Guid.Empty)
                    entry.Entity.TenantId = tenantId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = user;
            }
            else if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Entity.IsDeleted = true;
                entry.Entity.DeletedAt = now;
                entry.Entity.DeletedBy = user;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ITenantEntity>())
        {
            if (entry.State == EntityState.Added && entry.Entity.TenantId == Guid.Empty)
                entry.Entity.TenantId = tenantId;
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
