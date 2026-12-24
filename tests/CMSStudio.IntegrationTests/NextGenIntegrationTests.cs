using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Entities.Platform;
using CMSStudio.Domain.Enums;
using CMSStudio.Infrastructure.Identity;
using CMSStudio.Infrastructure.Persistence;
using CMSStudio.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CMSStudio.IntegrationTests;

public class NextGenIntegrationTests
{
    private sealed class TestUser : ICurrentUserService
    {
        public string? UserId => "owner-1";
        public string? UserName => "Owner One";
        public string? Email => "owner1@test.local";
        public string? IpAddress => "127.0.0.1";
        public bool IsAuthenticated => true;
        public IReadOnlyList<string> Roles => [AppRoles.SuperAdmin];
    }

    private sealed class TestTenant(Guid id) : ITenantContext { public Guid TenantId { get; } = id; }

    private sealed class NoOpStorage : IFileStorageService
    {
        public Task<Application.Common.Result<MediaFileDto>> SaveFileAsync(Stream s, string f, string ct, long l, Guid? fid = null, string? alt = null, CancellationToken token = default)
            => Task.FromResult(Application.Common.Result<MediaFileDto>.Success(new MediaFileDto()));
        public Task<Application.Common.Result> DeleteFileAsync(string path, CancellationToken token = default)
            => Task.FromResult(Application.Common.Result.Success());
        public bool ValidateFileSignature(Stream s, string ext, out string cat) { cat = "Other"; return true; }
    }

    private static ServiceProvider BuildSp(string dbName, Guid? tenantId = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ICurrentUserService, TestUser>();
        services.AddScoped<ITenantContext>(_ => new TestTenant(tenantId ?? AuditableEntity.DefaultTenantId));
        services.AddDbContext<ApplicationDbContext>(opt => opt.UseInMemoryDatabase(dbName));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddIdentityCore<ApplicationUser>().AddRoles<ApplicationRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddSingleton<IExcelExportService, ExcelExportService>();
        services.AddScoped<IWorkflowService, WorkflowService>();
        services.AddScoped<IDynamicModuleService, DynamicModuleService>();
        services.AddScoped<IDynamicRecordService, DynamicRecordService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ITemplateService, TemplateService>();
        services.AddScoped<IDashboardBuilderService, DashboardBuilderService>();
        services.AddScoped<IFileStorageService>(_ => new NoOpStorage());
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task TemplateGallery_Import_Install_DuplicateReject_SafeUninstall()
    {
        var sp = BuildSp(Guid.NewGuid().ToString("N"));
        var tplSvc = sp.GetRequiredService<ITemplateService>();
        var modSvc = sp.GetRequiredService<IDynamicModuleService>();
        var recSvc = sp.GetRequiredService<IDynamicRecordService>();

        const string json = """
        {
          "schemaVersion": "1.0",
          "code": "mini-hr",
          "name": "Mini HR",
          "version": "1.0.0",
          "category": "HR",
          "modules": [
            {
              "name": "Candidate",
              "pluralName": "Candidates",
              "slug": "mini-candidates",
              "fields": [
                { "name": "name", "label": "Name", "fieldType": "Text", "isRequired": true, "isPrimaryTitle": true }
              ]
            }
          ],
          "reports": [
            { "name": "All Candidates", "moduleSlug": "mini-candidates", "aggregateType": "Count", "chartType": "Bar" }
          ],
          "workflows": [
            { "name": "Candidate Alert", "moduleSlug": "mini-candidates", "triggerType": "RecordCreated", "actionType": "CreateNotification" }
          ]
        }
        """;

        var imported = await tplSvc.ImportTemplateAsync(json);
        Assert.True(imported.Succeeded);
        var tplId = imported.Value!.Id;

        // Export round-trip
        var exported = await tplSvc.ExportTemplateJsonAsync(tplId);
        Assert.True(exported.Succeeded);
        Assert.Contains("mini-candidates", exported.Value!);

        // Install
        var installed = await tplSvc.InstallTemplateAsync(tplId);
        Assert.True(installed.Succeeded);
        Assert.NotNull(await modSvc.GetModuleBySlugAsync("mini-candidates"));

        // Duplicate install rejected
        Assert.False((await tplSvc.InstallTemplateAsync(tplId)).Succeeded);

        // Add record -> uninstall must be blocked
        var rec = await recSvc.CreateRecordAsync("mini-candidates", new Dictionary<string, string?> { ["name"] = "Alex" });
        Assert.True(rec.Succeeded);
        Assert.False((await tplSvc.UninstallTemplateAsync(tplId)).Succeeded);

        // Delete record -> uninstall succeeds cleanly
        Assert.True((await recSvc.DeleteRecordAsync("mini-candidates", rec.Value!.Id)).Succeeded);
        Assert.True((await tplSvc.UninstallTemplateAsync(tplId)).Succeeded);
        Assert.Null(await modSvc.GetModuleBySlugAsync("mini-candidates"));
    }

    [Fact]
    public async Task CustomDashboardBuilder_Crud_Sharing_And_Authorization()
    {
        var sp = BuildSp(Guid.NewGuid().ToString("N"));
        var dashSvc = sp.GetRequiredService<IDashboardBuilderService>();

        // Owner creates private dashboard
        var created = await dashSvc.SaveDashboardAsync(new UserDashboardDto
        {
            Name = "My Private Board",
            IsShared = false
        }, userId: "owner-1", userName: "Owner", roles: [AppRoles.Employee]);
        Assert.True(created.Succeeded);
        var dashId = created.Value!.Id;

        // Add KPI widget
        var w = await dashSvc.SaveWidgetAsync(new SaveWidgetRequest
        {
            UserDashboardId = dashId,
            Title = "Published Pages",
            WidgetKind = DashboardWidgetKind.KpiCard,
            DataSource = DashboardDataSource.CmsPages
        }, userId: "owner-1", roles: [AppRoles.Employee]);
        Assert.True(w.Succeeded);

        // Other non-admin user CANNOT view, edit, or delete private dashboard
        Assert.Null(await dashSvc.GetDashboardAsync(dashId, userId: "other-2", roles: [AppRoles.Employee]));
        Assert.False((await dashSvc.DeleteDashboardAsync(dashId, userId: "other-2", roles: [AppRoles.Employee])).Succeeded);

        // Owner duplicates dashboard
        var dup = await dashSvc.DuplicateDashboardAsync(dashId, userId: "owner-1", userName: "Owner", roles: [AppRoles.Employee]);
        Assert.True(dup.Succeeded);
        Assert.Single(dup.Value!.Widgets);

        // Render succeeds for owner
        var rendered = await dashSvc.RenderWidgetsAsync(dashId, 30, userId: "owner-1", roles: [AppRoles.Employee]);
        Assert.Single(rendered);
        Assert.True(rendered[0].IsAuthorized);
    }

    [Fact]
    public async Task TemplateAndDashboard_RespectTenantIsolation()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var spA = BuildSp(dbName, tenantA);
        var dashA = spA.GetRequiredService<IDashboardBuilderService>();
        await dashA.SaveDashboardAsync(new UserDashboardDto { Name = "Tenant A Board", IsShared = true }, "u1", "User 1", [AppRoles.SuperAdmin]);

        var spB = BuildSp(dbName, tenantB);
        var dashB = spB.GetRequiredService<IDashboardBuilderService>();
        Assert.Empty(await dashB.GetAccessibleDashboardsAsync("u2", [AppRoles.SuperAdmin]));
    }
}
