using System.Text;
using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Entities.CRM;
using CMSStudio.Domain.Enums;
using CMSStudio.Infrastructure.Identity;
using CMSStudio.Infrastructure.Persistence;
using CMSStudio.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CMSStudio.IntegrationTests;

public class PlatformIntegrationTests
{
    private sealed class TestUser : ICurrentUserService
    {
        public string? UserId => "test-user";
        public string? UserName => "Test Admin";
        public string? Email => "admin@test.local";
        public string? IpAddress => "127.0.0.1";
        public bool IsAuthenticated => true;
        public IReadOnlyList<string> Roles => [AppRoles.SuperAdmin];
    }

    private sealed class TestTenant(Guid id) : ITenantContext
    {
        public Guid TenantId { get; } = id;
    }

    private static (ApplicationDbContext Db, ServiceProvider Sp) BuildFixture(string dbName, Guid? tenantId = null)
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
        services.AddScoped<ICmsService, CmsService>();
        services.AddScoped<IFormService, FormService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IFileStorageService>(_ => new NoOpStorage());

        var sp = services.BuildServiceProvider();
        return (sp.GetRequiredService<ApplicationDbContext>(), sp);
    }

    private sealed class NoOpStorage : IFileStorageService
    {
        public Task<Result<MediaFileDto>> SaveFileAsync(Stream s, string f, string ct, long l, Guid? fid = null, string? alt = null, CancellationToken token = default)
            => Task.FromResult(Result<MediaFileDto>.Success(new MediaFileDto()));
        public Task<Result> DeleteFileAsync(string path, CancellationToken token = default) => Task.FromResult(Result.Success());
        public bool ValidateFileSignature(Stream s, string ext, out string cat) { cat = "Other"; return true; }
    }

    [Fact]
    public async Task DynamicModuleBuilder_And_CrudEngine_EndToEnd()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var (_, sp) = BuildFixture(dbName);
        var modSvc = sp.GetRequiredService<IDynamicModuleService>();
        var recSvc = sp.GetRequiredService<IDynamicRecordService>();
        var repSvc = sp.GetRequiredService<IReportService>();

        // 1. Create module
        var created = await modSvc.SaveModuleAsync(new() { Name = "Employee", DisplayName = "Employee", PluralName = "Employees", Slug = "employees", AutoNumberPrefix = "EMP-" });
        Assert.True(created.Succeeded);
        var modId = created.Value!.Id;

        // Publishing with zero fields must fail
        Assert.False((await modSvc.PublishModuleAsync(modId)).Succeeded);

        // 2. Add fields including formula, unique email, dropdown
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = modId, Name = "name", Label = "Name", FieldType = DynamicFieldType.Text, IsRequired = true, IsPrimaryTitle = true });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = modId, Name = "email", Label = "Email", FieldType = DynamicFieldType.Email, IsRequired = true, IsUnique = true });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = modId, Name = "department", Label = "Department", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Engineering,Sales", IsFilterable = true });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = modId, Name = "base_pay", Label = "Base Pay", FieldType = DynamicFieldType.Currency });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = modId, Name = "bonus", Label = "Bonus", FieldType = DynamicFieldType.Currency });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = modId, Name = "total_comp", Label = "Total Comp", FieldType = DynamicFieldType.Formula, FormulaExpression = "[base_pay] + [bonus]" });

        // 3. Publish
        Assert.True((await modSvc.PublishModuleAsync(modId)).Succeeded);

        // 4. Create record & verify formula + auto-number
        var rec = await recSvc.CreateRecordAsync("employees", new Dictionary<string, string?>
        {
            ["name"] = "Riya Sharma",
            ["email"] = "riya@company.com",
            ["department"] = "Engineering",
            ["base_pay"] = "100000",
            ["bonus"] = "15000"
        });
        Assert.True(rec.Succeeded);
        Assert.Equal("EMP-0001", rec.Value!.RecordNumber);
        Assert.Equal("115000", rec.Value.Values["total_comp"]);

        // 5. Duplicate unique email must fail
        var dup = await recSvc.CreateRecordAsync("employees", new Dictionary<string, string?>
        {
            ["name"] = "Other",
            ["email"] = "riya@company.com",
            ["department"] = "Sales"
        });
        Assert.False(dup.Succeeded);

        // 6. Module with records cannot be deleted
        Assert.False((await modSvc.DeleteModuleAsync(modId)).Succeeded);

        // 7. CSV import (1 valid, 1 invalid email)
        var csv = "Name,Email,Department\nKaran Patel,karan@company.com,Sales\nBad Row,not-an-email,Sales";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var imp = await recSvc.ImportCsvAsync("employees", ms);
        Assert.True(imp.Succeeded);
        Assert.Equal(1, imp.Value!.ImportedCount);
        Assert.Equal(1, imp.Value.FailedCount);

        // 8. Filter by department & export CSV
        var filtered = await recSvc.GetRecordsAsync("employees", new QueryOptions { Filters = { ["department"] = "Engineering" } });
        Assert.Equal(1, filtered.TotalCount);
        var exportedBytes = await recSvc.ExportCsvAsync("employees", new QueryOptions());
        var exportedText = Encoding.UTF8.GetString(exportedBytes);
        Assert.Contains("Riya Sharma", exportedText);
        Assert.Contains("Karan Patel", exportedText);

        // 9. Grouped report
        var rep = await repSvc.SaveReportAsync(new() { Name = "By Dept", DynamicModuleId = modId, GroupByFieldName = "department", AggregateType = ReportAggregateType.Count });
        var run = await repSvc.RunReportAsync(rep.Value!.Id);
        Assert.True(run.Succeeded);
        Assert.Equal(2, run.Value!.RecordCount);
    }

    [Fact]
    public async Task Cms_DraftPage_IsNeverExposedPublicly()
    {
        var (_, sp) = BuildFixture(Guid.NewGuid().ToString("N"));
        var cms = sp.GetRequiredService<ICmsService>();

        await cms.SavePageAsync(new PageDto { Title = "Secret Draft", Slug = "secret-draft", Status = ContentStatus.Draft, ContentHtml = "<p>Internal</p>" });
        await cms.SavePageAsync(new PageDto { Title = "Public Page", Slug = "public-page", Status = ContentStatus.Published, ContentHtml = "<p>Hello</p>" });

        Assert.Null(await cms.GetPublishedPageBySlugAsync("secret-draft"));
        Assert.NotNull(await cms.GetPublishedPageBySlugAsync("public-page"));
    }

    [Fact]
    public async Task TenantIsolation_HidesOtherTenantsRecords()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var (dbA, _) = BuildFixture(dbName, tenantA);
        dbA.DynamicModules.Add(new DynamicModule { Name = "Note", DisplayName = "Note", PluralName = "Notes", Slug = "notes" });
        await dbA.SaveChangesAsync();

        var (dbB, _) = BuildFixture(dbName, tenantB);
        Assert.Empty(await dbB.DynamicModules.ToListAsync());
    }
}
