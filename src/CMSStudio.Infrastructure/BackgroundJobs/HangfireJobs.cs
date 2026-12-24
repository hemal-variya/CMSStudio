using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using Hangfire;
using Hangfire.Dashboard;
using Microsoft.Extensions.Logging;

namespace CMSStudio.Infrastructure.BackgroundJobs;

public sealed class HangfireScheduledPublisher(
    ICmsService cms,
    ILogger<HangfireScheduledPublisher> logger)
{
    [AutomaticRetry(Attempts = 3)]
    public async Task RunAsync()
    {
        var count = await cms.PublishDueScheduledContentAsync();
        if (count > 0)
            logger.LogInformation("[Hangfire] Published {Count} scheduled CMS content item(s).", count);
    }
}

public sealed class AdminOnlyHangfireAuthFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        return httpContext.User.Identity?.IsAuthenticated == true &&
               (httpContext.User.IsInRole(AppRoles.SuperAdmin) || httpContext.User.IsInRole(AppRoles.Administrator));
    }
}
