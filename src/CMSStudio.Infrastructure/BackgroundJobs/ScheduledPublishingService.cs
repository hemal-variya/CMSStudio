using CMSStudio.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CMSStudio.Infrastructure.BackgroundJobs;

public sealed class ScheduledPublishingService(
    IServiceScopeFactory scopeFactory,
    ILogger<ScheduledPublishingService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
                using var scope = scopeFactory.CreateScope();
                var cms = scope.ServiceProvider.GetRequiredService<ICmsService>();
                var published = await cms.PublishDueScheduledContentAsync(stoppingToken);
                if (published > 0)
                    logger.LogInformation("Scheduled publisher published {Count} CMS content item(s).", published);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in scheduled content publishing background job.");
            }
        }
    }
}
