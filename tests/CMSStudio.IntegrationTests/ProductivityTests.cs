using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;
using CMSStudio.Infrastructure.Identity;
using CMSStudio.Infrastructure.Persistence;
using CMSStudio.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CMSStudio.IntegrationTests;

public class ProductivityTests
{
    private sealed class TestUser : ICurrentUserService
    {
        public string? UserId => "user-a";
        public string? UserName => "Alice Admin";
        public string? Email => "alice@test.local";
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
        services.AddScoped<INotificationPreferenceService, NotificationPreferenceService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddSingleton<IExcelExportService, ExcelExportService>();
        services.AddScoped<IWorkflowService, WorkflowService>();
        services.AddScoped<IDynamicModuleService, DynamicModuleService>();
        services.AddScoped<IDynamicRecordService, DynamicRecordService>();
        services.AddScoped<ICmsService, CmsService>();
        services.AddScoped<IGlobalSearchService, GlobalSearchService>();
        services.AddScoped<ISavedViewService, SavedViewService>();
        services.AddScoped<ICommentService, CommentService>();
        services.AddScoped<IFileStorageService>(_ => new NoOpStorage());
        return services.BuildServiceProvider();
    }

    [Fact]
    public void SearchHighlight_EscapesHtmlBeforeHighlighting()
    {
        var result = SearchHighlightHelper.Highlight("<script>alert('Hemal')</script>", "Hemal");
        Assert.DoesNotContain("<script>", result);
        Assert.Contains("&lt;script&gt;", result);
        Assert.Contains("<mark", result);
    }

    [Fact]
    public void AdvancedFilterEvaluator_SupportsAndOrLogic()
    {
        var rec = new DynamicRecordDto
        {
            Status = "Qualified",
            Values = new(StringComparer.OrdinalIgnoreCase) { ["status"] = "Qualified", ["deal_value"] = "75000", ["city"] = "Ahmedabad" }
        };

        Assert.True(AdvancedFilterEvaluator.Matches(rec, "AND",
        [
            new FilterConditionDto { Field = "status", Operator = "Equals", Value = "qualified" },
            new FilterConditionDto { Field = "deal_value", Operator = "GreaterThan", Value = "50000" }
        ]));

        Assert.False(AdvancedFilterEvaluator.Matches(rec, "AND",
        [
            new FilterConditionDto { Field = "status", Operator = "Equals", Value = "Won" },
            new FilterConditionDto { Field = "city", Operator = "StartsWith", Value = "Ahme" }
        ]));

        Assert.True(AdvancedFilterEvaluator.Matches(rec, "OR",
        [
            new FilterConditionDto { Field = "status", Operator = "Equals", Value = "Won" },
            new FilterConditionDto { Field = "city", Operator = "StartsWith", Value = "Ahme" }
        ]));
    }

    [Fact]
    public async Task GlobalSearch_FindsAcrossModulesAndCms_SavesHistory_RespectsTenants()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var sp = BuildSp(dbName);
        var modSvc = sp.GetRequiredService<IDynamicModuleService>();
        var recSvc = sp.GetRequiredService<IDynamicRecordService>();
        var cmsSvc = sp.GetRequiredService<ICmsService>();
        var searchSvc = sp.GetRequiredService<IGlobalSearchService>();

        var mod = (await modSvc.SaveModuleAsync(new() { Name = "Lead", DisplayName = "Lead", PluralName = "Leads", Slug = "leads" })).Value!;
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = mod.Id, Name = "name", Label = "Name", FieldType = DynamicFieldType.Text, IsPrimaryTitle = true });
        await modSvc.PublishModuleAsync(mod.Id);
        await recSvc.CreateRecordAsync("leads", new Dictionary<string, string?> { ["name"] = "Hemal Variya" });
        await cmsSvc.SavePageAsync(new PageDto { Title = "About Hemal Studio", Slug = "about-hemal", Status = ContentStatus.Published });

        var res = await searchSvc.SearchAsync("Hemal", null, "user-a", [AppRoles.SuperAdmin]);
        Assert.Equal(2, res.TotalCount);
        Assert.Equal(1, res.CategoryCounts["Leads"]);
        Assert.Equal(1, res.CategoryCounts["Pages"]);
        Assert.Contains("Hemal", res.RecentQueries);

        // Tenant B cannot see Tenant A's search hits
        var spB = BuildSp(dbName, Guid.NewGuid());
        var searchB = spB.GetRequiredService<IGlobalSearchService>();
        var resB = await searchB.SearchAsync("Hemal", null, "user-b", [AppRoles.SuperAdmin]);
        Assert.Equal(0, resB.TotalCount);
    }

    [Fact]
    public async Task SavedViews_And_Comments_EnforceOwnershipAndMentions()
    {
        var sp = BuildSp(Guid.NewGuid().ToString("N"));
        var views = sp.GetRequiredService<ISavedViewService>();
        var comments = sp.GetRequiredService<ICommentService>();
        var userMgr = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var notifs = sp.GetRequiredService<INotificationService>();
        var prefs = sp.GetRequiredService<INotificationPreferenceService>();

        // Saved view ownership
        var sv = await views.SaveViewAsync(new SavedModuleViewDto
        {
            DynamicModuleId = Guid.NewGuid(),
            Name = "My View",
            IsShared = false,
            FilterLogic = "AND",
            Filters = [new FilterConditionDto { Field = "status", Operator = "Equals", Value = "Open" }]
        }, "owner-1", "Owner", [AppRoles.Employee]);
        Assert.True(sv.Succeeded);
        Assert.Null(await views.GetViewByIdAsync(sv.Value!.Id, "other-2", [AppRoles.Employee]));
        Assert.False((await views.DeleteViewAsync(sv.Value.Id, "other-2", [AppRoles.Employee])).Succeeded);

        // Mention notification
        var bob = new ApplicationUser { UserName = "bob@test.local", Email = "bob@test.local", FullName = "Bob Builder", IsActive = true };
        await userMgr.CreateAsync(bob, "Pass@12345!");

        var recId = Guid.NewGuid();
        var c = await comments.AddCommentAsync("leads", recId, "Hey @bob please review this deal!", "alice-1", "Alice");
        Assert.True(c.Succeeded);
        Assert.Equal(1, await notifs.GetUnreadCountAsync(bob.Id));

        // Other non-admin user cannot edit/delete Alice's comment
        Assert.False((await comments.DeleteCommentAsync(c.Value!.Id, bob.Id, [AppRoles.Employee])).Succeeded);

        // Preferences respected when mentions muted
        await prefs.SaveAsync(bob.Id, new NotificationPreferenceDto { InAppEnabled = true, CommentMentions = false });
        await comments.AddCommentAsync("leads", recId, "Second ping @bob", "alice-1", "Alice");
        Assert.Equal(1, await notifs.GetUnreadCountAsync(bob.Id));
    }
}
