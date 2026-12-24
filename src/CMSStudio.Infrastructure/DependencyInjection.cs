using CMSStudio.Application.Interfaces;
using CMSStudio.Infrastructure.BackgroundJobs;
using CMSStudio.Infrastructure.Identity;
using CMSStudio.Infrastructure.Persistence;
using CMSStudio.Infrastructure.Services;
using CMSStudio.Infrastructure.Storage;
using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CMSStudio.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool enableBackgroundJobs = true)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Server=localhost;Database=CMSStudioDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;";

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<ITenantContext, DefaultTenantContext>();

        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = true;
            options.Password.RequiredLength = 8;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.User.RequireUniqueEmail = true;
        })
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();

        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddSingleton<IExcelExportService, ExcelExportService>();

        // Configurable File Storage Provider: Local (default), AzureBlob, or S3
        var storageProvider = configuration["Storage:Provider"]?.Trim() ?? "Local";
        if (storageProvider.Equals("AzureBlob", StringComparison.OrdinalIgnoreCase))
            services.AddScoped<IFileStorageService, AzureBlobStorageService>();
        else if (storageProvider.Equals("S3", StringComparison.OrdinalIgnoreCase))
            services.AddScoped<IFileStorageService, S3StorageService>();
        else
            services.AddScoped<IFileStorageService, LocalFileStorageService>();

        services.AddScoped<IDynamicModuleService, DynamicModuleService>();
        services.AddScoped<IDynamicRecordService, DynamicRecordService>();
        services.AddScoped<ICmsService, CmsService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IFormService, FormService>();
        services.AddScoped<IWorkflowService, WorkflowService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ITemplateService, TemplateService>();
        services.AddScoped<IDashboardBuilderService, DashboardBuilderService>();
        services.AddScoped<IGlobalSearchService, GlobalSearchService>();
        services.AddScoped<ISavedViewService, SavedViewService>();
        services.AddScoped<ICommentService, CommentService>();
        services.AddScoped<INotificationPreferenceService, NotificationPreferenceService>();

        // Configurable Background Jobs Runner: BuiltIn (default) or Hangfire (distributed SQL Server)
        var jobProvider = configuration["BackgroundJobs:Provider"]?.Trim() ?? "BuiltIn";
        if (enableBackgroundJobs)
        {
            if (jobProvider.Equals("Hangfire", StringComparison.OrdinalIgnoreCase))
            {
                services.AddHangfire(cfg => cfg
                    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UseSqlServerStorage(connectionString));
                services.AddHangfireServer();
                services.AddScoped<HangfireScheduledPublisher>();
            }
            else
            {
                services.AddHostedService<ScheduledPublishingService>();
            }
        }

        return services;
    }
}
