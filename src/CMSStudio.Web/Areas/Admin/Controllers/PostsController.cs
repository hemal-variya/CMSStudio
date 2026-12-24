using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.PostsView)]
public class PostsController(ICmsService cms) : Controller
{
    public async Task<IActionResult> Index(string? q, string? status, int page = 1, CancellationToken ct = default)
    {
        var opts = new QueryOptions { Search = q, Page = page, PageSize = 15 };
        if (!string.IsNullOrWhiteSpace(status)) opts.Filters["status"] = status;
        ViewBag.Search = q;
        ViewBag.Status = status;
        return View(await cms.GetPostsAsync(opts, ct: ct));
    }

    [HttpGet, Authorize(Policy = "perm:" + AppPermissions.PostsCreate)]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        ViewBag.Categories = await cms.GetCategoriesAsync(ct);
        ViewBag.Tags = await cms.GetTagsAsync(ct);
        return View("Edit", new PostDto());
    }

    [HttpGet, Authorize(Policy = "perm:" + AppPermissions.PostsEdit)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var post = await cms.GetPostByIdAsync(id, ct);
        if (post is null) return NotFound();
        ViewBag.Categories = await cms.GetCategoriesAsync(ct);
        ViewBag.Tags = await cms.GetTagsAsync(ct);
        return View(post);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(PostDto model, List<Guid>? tagIds, CancellationToken ct)
    {
        model.TagIds = tagIds ?? [];
        var result = await cms.SavePostAsync(model, ct);
        if (!result.Succeeded)
        {
            ViewBag.Errors = result.Errors;
            ViewBag.Categories = await cms.GetCategoriesAsync(ct);
            ViewBag.Tags = await cms.GetTagsAsync(ct);
            return View("Edit", model);
        }
        TempData["Success"] = $"Post '{result.Value!.Title}' saved.";
        return RedirectToAction(nameof(Edit), new { id = result.Value.Id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.PostsPublish)]
    public async Task<IActionResult> SetStatus(Guid id, ContentStatus status, CancellationToken ct)
    {
        var res = await cms.SetPostStatusAsync(id, status, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Post marked as {status}." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.PostsDelete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var res = await cms.DeletePostAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Post deleted." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}
