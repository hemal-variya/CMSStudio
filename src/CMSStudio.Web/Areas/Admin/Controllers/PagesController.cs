using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.PagesView)]
public class PagesController(ICmsService cms) : Controller
{
    public async Task<IActionResult> Index(string? q, string? status, int page = 1, CancellationToken ct = default)
    {
        var opts = new QueryOptions { Search = q, Page = page, PageSize = 15 };
        if (!string.IsNullOrWhiteSpace(status)) opts.Filters["status"] = status;
        var result = await cms.GetPagesAsync(opts, ct: ct);
        ViewBag.Search = q;
        ViewBag.Status = status;
        return View(result);
    }

    [HttpGet, Authorize(Policy = "perm:" + AppPermissions.PagesCreate)]
    public IActionResult Create() => View("Edit", new PageDto());

    [HttpGet, Authorize(Policy = "perm:" + AppPermissions.PagesEdit)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var page = await cms.GetPageByIdAsync(id, ct);
        if (page is null) return NotFound();
        return View(page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(PageDto model, CancellationToken ct)
    {
        var result = await cms.SavePageAsync(model, ct);
        if (!result.Succeeded)
        {
            ViewBag.Errors = result.Errors;
            return View("Edit", model);
        }
        TempData["Success"] = $"Page '{result.Value!.Title}' saved.";
        return RedirectToAction(nameof(Edit), new { id = result.Value.Id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.PagesPublish)]
    public async Task<IActionResult> SetStatus(Guid id, ContentStatus status, CancellationToken ct)
    {
        var res = await cms.SetPageStatusAsync(id, status, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Page marked as {status}." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.PagesDelete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var res = await cms.DeletePageAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Page deleted." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Preview(Guid id, CancellationToken ct)
    {
        var page = await cms.GetPageByIdAsync(id, ct);
        if (page is null) return NotFound();
        return View("~/Views/Home/Page.cshtml", page);
    }
}
