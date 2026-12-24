namespace CMSStudio.Domain.Common;

public static class AppRoles
{
    public const string SuperAdmin = "Super Admin";
    public const string Administrator = "Administrator";
    public const string Editor = "Editor";
    public const string CrmManager = "CRM Manager";
    public const string Employee = "Employee";
    public const string Viewer = "Viewer";

    public static readonly string[] All =
    [
        SuperAdmin,
        Administrator,
        Editor,
        CrmManager,
        Employee,
        Viewer
    ];
}

public static class AppPermissions
{
    public const string DashboardView = "dashboard.view";

    public const string PagesView = "cms.pages.view";
    public const string PagesCreate = "cms.pages.create";
    public const string PagesEdit = "cms.pages.edit";
    public const string PagesDelete = "cms.pages.delete";
    public const string PagesPublish = "cms.pages.publish";

    public const string PostsView = "cms.posts.view";
    public const string PostsCreate = "cms.posts.create";
    public const string PostsEdit = "cms.posts.edit";
    public const string PostsDelete = "cms.posts.delete";
    public const string PostsPublish = "cms.posts.publish";

    public const string MediaView = "cms.media.view";
    public const string MediaCreate = "cms.media.create";
    public const string MediaDelete = "cms.media.delete";

    public const string MenusManage = "cms.menus.manage";
    public const string TaxonomyManage = "cms.taxonomy.manage";

    public const string ModulesView = "crm.modules.view";
    public const string ModulesCreate = "crm.modules.create";
    public const string ModulesEdit = "crm.modules.edit";
    public const string ModulesDelete = "crm.modules.delete";
    public const string ModulesPublish = "crm.modules.publish";

    public const string RecordsView = "crm.records.view";
    public const string RecordsCreate = "crm.records.create";
    public const string RecordsEdit = "crm.records.edit";
    public const string RecordsDelete = "crm.records.delete";
    public const string RecordsExport = "crm.records.export";
    public const string RecordsImport = "crm.records.import";

    public const string FormsView = "platform.forms.view";
    public const string FormsManage = "platform.forms.manage";

    public const string WorkflowsView = "platform.workflows.view";
    public const string WorkflowsManage = "platform.workflows.manage";

    public const string ReportsView = "platform.reports.view";
    public const string ReportsManage = "platform.reports.manage";
    public const string ReportsExport = "platform.reports.export";

    public const string TemplatesView = "platform.templates.view";
    public const string TemplatesManage = "platform.templates.manage";

    public const string DashboardsView = "platform.dashboards.view";
    public const string DashboardsManage = "platform.dashboards.manage";

    public const string UsersView = "security.users.view";
    public const string UsersManage = "security.users.manage";
    public const string RolesManage = "security.roles.manage";
    public const string AuditView = "security.audit.view";
    public const string SettingsManage = "system.settings.manage";

    public static string ForModule(string moduleSlug, string action) =>
        $"module.{moduleSlug.Trim().ToLowerInvariant()}.{action.Trim().ToLowerInvariant()}";

    public static readonly (string Code, string Name, string Category)[] Catalog =
    [
        (DashboardView, "View Dashboard", "Dashboard"),
        (PagesView, "View Pages", "CMS - Pages"),
        (PagesCreate, "Create Pages", "CMS - Pages"),
        (PagesEdit, "Edit Pages", "CMS - Pages"),
        (PagesDelete, "Delete Pages", "CMS - Pages"),
        (PagesPublish, "Publish Pages", "CMS - Pages"),
        (PostsView, "View Posts", "CMS - Blog"),
        (PostsCreate, "Create Posts", "CMS - Blog"),
        (PostsEdit, "Edit Posts", "CMS - Blog"),
        (PostsDelete, "Delete Posts", "CMS - Blog"),
        (PostsPublish, "Publish Posts", "CMS - Blog"),
        (MediaView, "View Media", "CMS - Media"),
        (MediaCreate, "Upload Media", "CMS - Media"),
        (MediaDelete, "Delete Media", "CMS - Media"),
        (MenusManage, "Manage Menus", "CMS - Navigation"),
        (TaxonomyManage, "Manage Categories & Tags", "CMS - Taxonomy"),
        (ModulesView, "View Dynamic Modules", "CRM - Builder"),
        (ModulesCreate, "Create Dynamic Modules", "CRM - Builder"),
        (ModulesEdit, "Edit Dynamic Modules", "CRM - Builder"),
        (ModulesDelete, "Delete Dynamic Modules", "CRM - Builder"),
        (ModulesPublish, "Publish Dynamic Modules", "CRM - Builder"),
        (RecordsView, "View CRM Records", "CRM - Records"),
        (RecordsCreate, "Create CRM Records", "CRM - Records"),
        (RecordsEdit, "Edit CRM Records", "CRM - Records"),
        (RecordsDelete, "Delete CRM Records", "CRM - Records"),
        (RecordsExport, "Export CRM Records", "CRM - Records"),
        (RecordsImport, "Import CRM Records", "CRM - Records"),
        (FormsView, "View Forms & Submissions", "Platform - Forms"),
        (FormsManage, "Manage Forms", "Platform - Forms"),
        (WorkflowsView, "View Workflows", "Platform - Workflows"),
        (WorkflowsManage, "Manage Workflows", "Platform - Workflows"),
        (ReportsView, "View Reports", "Platform - Reports"),
        (ReportsManage, "Manage Reports", "Platform - Reports"),
        (ReportsExport, "Export Reports", "Platform - Reports"),
        (TemplatesView, "View Template Gallery", "Platform - Templates"),
        (TemplatesManage, "Install & Manage Templates", "Platform - Templates"),
        (DashboardsView, "View Custom Dashboards", "Platform - Dashboards"),
        (DashboardsManage, "Create & Manage Dashboards", "Platform - Dashboards"),
        (UsersView, "View Users", "Security"),
        (UsersManage, "Manage Users", "Security"),
        (RolesManage, "Manage Roles & Permissions", "Security"),
        (AuditView, "View Audit Logs", "Security"),
        (SettingsManage, "Manage System Settings", "System")
    ];
}
