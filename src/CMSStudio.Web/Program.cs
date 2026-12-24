using System.Threading.RateLimiting;
using CMSStudio.Application;
using CMSStudio.Application.Interfaces;
using CMSStudio.Infrastructure;
using CMSStudio.Infrastructure.BackgroundJobs;
using CMSStudio.Infrastructure.Persistence;
using CMSStudio.Web.Services;
using Hangfire;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("Logs/cmsstudio-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14)
    .CreateLogger();

builder.Host.UseSerilog();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, enableBackgroundJobs: !builder.Environment.IsEnvironment("Testing"));

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "CMSStudio.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.LoginPath = "/Admin/Account/Login";
    options.LogoutPath = "/Admin/Account/Logout";
    options.AccessDeniedPath = "/Admin/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 12;
        opt.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("public-form", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 10;
        opt.QueueLimit = 0;
    });
});

builder.Services.AddControllersWithViews();

var app = builder.Build();

if (!app.Environment.IsEnvironment("Testing"))
{
    await DbInitializer.InitializeAsync(app.Services, app.Environment);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseSerilogRequestLogging();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (string.Equals(app.Configuration["BackgroundJobs:Provider"], "Hangfire", StringComparison.OrdinalIgnoreCase) &&
    !app.Environment.IsEnvironment("Testing"))
{
    app.UseHangfireDashboard("/Admin/Jobs", new DashboardOptions
    {
        Authorization = [new AdminOnlyHangfireAuthFilter()]
    });
    RecurringJob.AddOrUpdate<HangfireScheduledPublisher>(
        "cms-scheduled-publish",
        job => job.RunAsync(),
        Cron.Minutely);
}

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program;
