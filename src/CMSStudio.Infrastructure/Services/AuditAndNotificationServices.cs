using System.Net;
using System.Net.Mail;
using System.Text.Json;
using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Entities.Platform;
using CMSStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CMSStudio.Infrastructure.Services;

public sealed class DefaultTenantContext : ITenantContext
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
}

public sealed class AuditService(
    IApplicationDbContext db,
    ICurrentUserService currentUser) : IAuditService
{
    public async Task LogAsync(string action, string entityName, string? entityId, object? changes = null, CancellationToken ct = default)
    {
        var json = changes is null ? null : JsonSerializer.Serialize(changes);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUser.UserId,
            UserName = currentUser.UserName ?? currentUser.Email ?? "system",
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            ChangesJson = json,
            IpAddress = currentUser.IpAddress,
            Timestamp = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task LogActivityAsync(string category, string summary, string icon = "bi-activity", string? linkUrl = null, CancellationToken ct = default)
    {
        db.ActivityLogs.Add(new ActivityLog
        {
            UserId = currentUser.UserId,
            UserName = currentUser.UserName ?? currentUser.Email ?? "system",
            Category = category,
            Summary = summary,
            Icon = icon,
            LinkUrl = linkUrl,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }
}

public sealed class NotificationService(
    IApplicationDbContext db,
    UserManager<ApplicationUser> userManager) : INotificationService
{
    public async Task NotifyUserAsync(string userId, string title, string message, string type = "Info", string? linkUrl = null, CancellationToken ct = default)
    {
        db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            Type = type,
            LinkUrl = linkUrl,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task NotifyAdminsAsync(string title, string message, string type = "Info", string? linkUrl = null, CancellationToken ct = default)
    {
        var admins = new HashSet<string>();
        foreach (var roleName in new[] { AppRoles.SuperAdmin, AppRoles.Administrator })
        {
            var usersInRole = await userManager.GetUsersInRoleAsync(roleName);
            foreach (var u in usersInRole)
                admins.Add(u.Id);
        }

        foreach (var adminId in admins)
        {
            db.Notifications.Add(new Notification
            {
                UserId = adminId,
                Title = title,
                Message = message,
                Type = type,
                LinkUrl = linkUrl,
                CreatedAt = DateTimeOffset.UtcNow
            });
        }

        if (admins.Count > 0)
            await db.SaveChangesAsync(ct);
    }

    public Task<List<NotificationDto>> GetRecentAsync(string userId, int count = 15, CancellationToken ct = default) =>
        db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(count)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.Type, n.LinkUrl, n.IsRead, n.CreatedAt))
            .ToListAsync(ct);

    public Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default) =>
        db.Notifications.AsNoTracking().CountAsync(n => n.UserId == userId && !n.IsRead, ct);

    public async Task MarkAsReadAsync(Guid notificationId, string userId, CancellationToken ct = default)
    {
        var notif = await db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, ct);
        if (notif is not null && !notif.IsRead)
        {
            notif.IsRead = true;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task MarkAllAsReadAsync(string userId, CancellationToken ct = default)
    {
        var items = await db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ToListAsync(ct);
        foreach (var item in items)
            item.IsRead = true;
        if (items.Count > 0)
            await db.SaveChangesAsync(ct);
    }
}

public sealed class SettingsService(
    IApplicationDbContext db,
    IAuditService audit) : ISettingsService
{
    public async Task<List<AppSettingDto>> GetAllAsync(CancellationToken ct = default) =>
        await db.AppSettings
            .AsNoTracking()
            .OrderBy(s => s.Category).ThenBy(s => s.Key)
            .Select(s => new AppSettingDto
            {
                Id = s.Id,
                Key = s.Key,
                Value = s.IsSecret ? string.Empty : s.Value,
                Category = s.Category,
                IsSecret = s.IsSecret,
                Description = s.Description
            })
            .ToListAsync(ct);

    public Task<string?> GetValueAsync(string key, CancellationToken ct = default) =>
        db.AppSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(ct);

    public async Task<Result> SaveSettingsAsync(IDictionary<string, string?> settings, CancellationToken ct = default)
    {
        var existing = await db.AppSettings.ToListAsync(ct);
        var updatedKeys = new List<string>();

        foreach (var kv in settings)
        {
            var item = existing.FirstOrDefault(s => s.Key.Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
            if (item is null)
            {
                db.AppSettings.Add(new AppSetting
                {
                    Key = kv.Key,
                    Value = kv.Value,
                    Category = "General"
                });
                updatedKeys.Add(kv.Key);
            }
            else
            {
                // Preserve existing secrets if left blank on form submit
                if (item.IsSecret && string.IsNullOrEmpty(kv.Value))
                    continue;
                item.Value = kv.Value;
                updatedKeys.Add(kv.Key);
            }
        }

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("SettingsUpdated", nameof(AppSetting), null, new { Keys = updatedKeys }, ct);
        return Result.Success();
    }
}

public sealed class EmailService(
    ISettingsService settings,
    ILogger<EmailService> logger) : IEmailService
{
    public async Task<bool> SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        var host = await settings.GetValueAsync("Smtp:Host", ct);
        if (string.IsNullOrWhiteSpace(host))
        {
            logger.LogInformation("SMTP is not configured; email delivery skipped for {Recipient} ({Subject}).", toEmail, subject);
            return false;
        }

        try
        {
            var port = int.TryParse(await settings.GetValueAsync("Smtp:Port", ct), out var p) ? p : 587;
            var user = await settings.GetValueAsync("Smtp:Username", ct);
            var pass = await settings.GetValueAsync("Smtp:Password", ct);
            var from = await settings.GetValueAsync("Smtp:FromAddress", ct) ?? "noreply@cmsstudio.local";
            var enableSsl = !string.Equals(await settings.GetValueAsync("Smtp:EnableSsl", ct), "false", StringComparison.OrdinalIgnoreCase);

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl,
                Credentials = string.IsNullOrWhiteSpace(user) ? CredentialCache.DefaultNetworkCredentials : new NetworkCredential(user, pass)
            };

            using var msg = new MailMessage(from, toEmail, subject, htmlBody) { IsBodyHtml = true };
            await client.SendMailAsync(msg, ct);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed sending email to {Recipient} ({Subject}).", toEmail, subject);
            return false;
        }
    }
}
