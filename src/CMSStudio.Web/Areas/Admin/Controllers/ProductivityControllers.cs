using System.Security.Claims;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public class SearchController(IGlobalSearchService search) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private IReadOnlyList<string> Roles => User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? category, int page = 1, CancellationToken ct = default)
    {
        var resp = await search.SearchAsync(q ?? string.Empty, category, UserId, Roles, page, 20, recordHistory: !string.IsNullOrWhiteSpace(q), ct);
        ViewBag.ActiveCategory = category;
        return View(resp);
    }

    [HttpGet]
    public async Task<IActionResult> Suggest(string? q, CancellationToken ct)
    {
        var hits = await search.SuggestAsync(q ?? string.Empty, UserId, Roles, 8, ct);
        return Json(hits.Select(h => new { h.Category, h.Title, h.Subtitle, h.Icon, h.Url, h.Badge }));
    }
}

[Area("Admin")]
[Authorize]
public class NotificationsController(
    INotificationService notifications,
    INotificationPreferenceService preferences,
    IApplicationDbContext db) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    [HttpGet]
    public async Task<IActionResult> Index(string filter = "all", CancellationToken ct = default)
    {
        var query = db.Notifications.AsNoTracking().Where(n => n.UserId == UserId);
        if (filter == "unread") query = query.Where(n => !n.IsRead);
        else if (filter == "read") query = query.Where(n => n.IsRead);

        var items = await query.OrderByDescending(n => n.CreatedAt).Take(100).ToListAsync(ct);
        ViewBag.Filter = filter;
        ViewBag.UnreadCount = await notifications.GetUnreadCountAsync(UserId, ct);
        ViewBag.Preferences = await preferences.GetAsync(UserId, ct);
        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await notifications.MarkAsReadAsync(id, UserId, ct);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await notifications.MarkAllAsReadAsync(UserId, ct);
        TempData["Success"] = "All notifications marked as read.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == UserId, ct);
        if (n is not null)
        {
            db.Notifications.Remove(n);
            await db.SaveChangesAsync(ct);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePreferences(NotificationPreferenceDto model, CancellationToken ct)
    {
        await preferences.SaveAsync(UserId, model, ct);
        TempData["Success"] = "Notification preferences saved.";
        return RedirectToAction(nameof(Index));
    }
}
