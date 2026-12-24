using System.Security.Claims;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.DashboardView)]
public class DashboardController(
    IDashboardService dashboard,
    IReportService reports,
    INotificationService notifications) : Controller
{
    public async Task<IActionResult> Index(int days = 30, CancellationToken ct = default)
    {
        ViewBag.Days = days;
        var summary = await dashboard.GetSummaryAsync(days, ct);
        var allReports = await reports.GetReportsAsync(ct);
        ViewBag.DashboardReports = allReports.Where(r => r.ShowOnDashboard).Take(3).ToList();
        return View(summary);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNotificationsRead(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(userId))
            await notifications.MarkAllAsReadAsync(userId, ct);
        return Redirect(Request.Headers.Referer.ToString() is { Length: > 0 } refUrl ? refUrl : Url.Action("Index")!);
    }
}
