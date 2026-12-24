using System.Security.Claims;
using System.Text;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.TemplatesView)]
public class TemplatesController(ITemplateService templates) : Controller
{
    public async Task<IActionResult> Index(string? q, string? category, CancellationToken ct)
    {
        var all = await templates.GetTemplatesAsync(ct: ct);
        ViewBag.Categories = all.Select(t => t.Category).Distinct().OrderBy(c => c).ToList();
        ViewBag.Search = q;
        ViewBag.ActiveCategory = category;

        var filtered = await templates.GetTemplatesAsync(q, category, ct);
        return View(filtered);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var detail = await templates.GetTemplateByIdAsync(id, ct);
        if (detail is null) return NotFound();
        return View(detail);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.TemplatesManage)]
    public async Task<IActionResult> Install(Guid id, CancellationToken ct)
    {
        var res = await templates.InstallTemplateAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded
            ? "Template installed! Its modules, reports, and workflows are now live in the sidebar."
            : res.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.TemplatesManage)]
    public async Task<IActionResult> Uninstall(Guid id, CancellationToken ct)
    {
        var res = await templates.UninstallTemplateAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Template uninstalled cleanly." : res.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.TemplatesManage)]
    public async Task<IActionResult> Duplicate(Guid id, CancellationToken ct)
    {
        var res = await templates.DuplicateTemplateAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded
            ? $"Duplicated as '{res.Value!.Name}'."
            : string.Join(" ", res.Errors);
        return res.Succeeded ? RedirectToAction(nameof(Details), new { id = res.Value!.Id }) : RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Export(Guid id, CancellationToken ct)
    {
        var res = await templates.ExportTemplateJsonAsync(id, ct);
        if (!res.Succeeded) return NotFound();
        var detail = await templates.GetTemplateByIdAsync(id, ct);
        return File(Encoding.UTF8.GetBytes(res.Value!), "application/json", $"{detail?.Code ?? "template"}.json");
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.TemplatesManage)]
    public async Task<IActionResult> Import(IFormFile? jsonFile, string? rawJson, CancellationToken ct)
    {
        var payload = rawJson;
        if (jsonFile is { Length: > 0 })
        {
            if (jsonFile.Length > 512 * 1024)
            {
                TempData["Error"] = "Template JSON file exceeds 512 KB limit.";
                return RedirectToAction(nameof(Index));
            }
            using var reader = new StreamReader(jsonFile.OpenReadStream());
            payload = await reader.ReadToEndAsync(ct);
        }

        var res = await templates.ImportTemplateAsync(payload ?? string.Empty, isSystem: false, ct);
        if (!res.Succeeded)
        {
            TempData["Error"] = string.Join(" | ", res.Errors);
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"Template '{res.Value!.Name}' imported and ready to install.";
        return RedirectToAction(nameof(Details), new { id = res.Value.Id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.TemplatesManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var res = await templates.DeleteTemplateAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Template deleted." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.DashboardsView)]
public class DashboardsController(
    IDashboardBuilderService dashboards,
    IDynamicModuleService modules) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private string? UserName => User.Identity?.Name;
    private IReadOnlyList<string> Roles => User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

    public async Task<IActionResult> Index(Guid? id, int? days, CancellationToken ct)
    {
        var accessible = await dashboards.GetAccessibleDashboardsAsync(UserId, Roles, ct);
        var active = id.HasValue
            ? accessible.FirstOrDefault(d => d.Id == id.Value) ?? accessible.FirstOrDefault()
            : accessible.FirstOrDefault();

        ViewBag.AllDashboards = accessible;
        ViewBag.Modules = await modules.GetModulesAsync(publishedOnly: true, ct);
        ViewBag.AllRoles = AppRoles.All;

        if (active is not null)
        {
            var rangeDays = days ?? active.DateRangeDays;
            ViewBag.Days = rangeDays;
            ViewBag.RenderedWidgets = await dashboards.RenderWidgetsAsync(active.Id, rangeDays, UserId, Roles, ct);
        }
        return View(active);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.DashboardsManage)]
    public async Task<IActionResult> Save(UserDashboardDto model, CancellationToken ct)
    {
        var res = await dashboards.SaveDashboardAsync(model, UserId, UserName, Roles, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Dashboard '{res.Value!.Name}' saved." : res.Error;
        return RedirectToAction(nameof(Index), new { id = res.Succeeded ? res.Value!.Id : model.Id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.DashboardsManage)]
    public async Task<IActionResult> Duplicate(Guid id, CancellationToken ct)
    {
        var res = await dashboards.DuplicateDashboardAsync(id, UserId, UserName, Roles, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Duplicated as '{res.Value!.Name}'." : res.Error;
        return RedirectToAction(nameof(Index), new { id = res.Succeeded ? res.Value!.Id : id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.DashboardsManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var res = await dashboards.DeleteDashboardAsync(id, UserId, Roles, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Dashboard deleted." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.DashboardsManage)]
    public async Task<IActionResult> SaveWidget(SaveWidgetRequest request, CancellationToken ct)
    {
        var res = await dashboards.SaveWidgetAsync(request, UserId, Roles, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Widget '{request.Title}' added." : res.Error;
        return RedirectToAction(nameof(Index), new { id = request.UserDashboardId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.DashboardsManage)]
    public async Task<IActionResult> DeleteWidget(Guid widgetId, Guid dashboardId, CancellationToken ct)
    {
        var res = await dashboards.DeleteWidgetAsync(widgetId, UserId, Roles, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Widget removed." : res.Error;
        return RedirectToAction(nameof(Index), new { id = dashboardId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.DashboardsManage)]
    public async Task<IActionResult> ReorderWidgets(Guid id, [FromBody] List<Guid> orderedWidgetIds, CancellationToken ct)
    {
        if (orderedWidgetIds is null || orderedWidgetIds.Count == 0) return BadRequest();
        var res = await dashboards.ReorderWidgetsAsync(id, orderedWidgetIds, UserId, Roles, ct);
        return res.Succeeded ? Ok(new { ok = true }) : Forbid();
    }
}
