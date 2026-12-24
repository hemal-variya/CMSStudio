using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.TaxonomyManage)]
public class TaxonomyController(ICmsService cms) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Categories = await cms.GetCategoriesAsync(ct);
        ViewBag.Tags = await cms.GetTagsAsync(ct);
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCategory(CategoryDto model, CancellationToken ct)
    {
        var res = await cms.SaveCategoryAsync(model, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Category saved." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct)
    {
        var res = await cms.DeleteCategoryAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Category deleted." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTag(TagDto model, CancellationToken ct)
    {
        var res = await cms.SaveTagAsync(model, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Tag saved." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTag(Guid id, CancellationToken ct)
    {
        var res = await cms.DeleteTagAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Tag deleted." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.MenusManage)]
public class MenusController(ICmsService cms) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Pages = (await cms.GetPagesAsync(new QueryOptions { PageSize = 200 }, ct: ct)).Items;
        return View(await cms.GetMenusAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMenu(MenuDto model, CancellationToken ct)
    {
        var res = await cms.SaveMenuAsync(model, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Menu saved." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveItem(MenuItemDto model, CancellationToken ct)
    {
        var res = await cms.SaveMenuItemAsync(model, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Menu item saved." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteItem(Guid id, CancellationToken ct)
    {
        var res = await cms.DeleteMenuItemAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Menu item removed." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.MediaView)]
public class MediaController(ICmsService cms, IFileStorageService storage) : Controller
{
    public async Task<IActionResult> Index(string? q, Guid? folderId, MediaCategory? category, int page = 1, CancellationToken ct = default)
    {
        var files = await cms.GetMediaFilesAsync(new QueryOptions { Search = q, Page = page, PageSize = 24 }, folderId, category, ct);
        ViewBag.Folders = await cms.GetMediaFoldersAsync(ct);
        ViewBag.FolderId = folderId;
        ViewBag.Category = category;
        ViewBag.Search = q;
        return View(files);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.MediaCreate)]
    public async Task<IActionResult> Upload(List<IFormFile> files, Guid? folderId, string? altText, CancellationToken ct)
    {
        if (files is null || files.Count == 0)
        {
            TempData["Error"] = "Please select one or more files to upload.";
            return RedirectToAction(nameof(Index), new { folderId });
        }

        var ok = 0;
        var errors = new List<string>();
        foreach (var file in files)
        {
            await using var stream = file.OpenReadStream();
            var res = await storage.SaveFileAsync(stream, file.FileName, file.ContentType, file.Length, folderId, altText, ct);
            if (res.Succeeded) ok++;
            else errors.Add($"{file.FileName}: {res.Error}");
        }

        if (ok > 0) TempData["Success"] = $"Uploaded {ok} file(s).";
        if (errors.Count > 0) TempData["Error"] = string.Join(" | ", errors);
        return RedirectToAction(nameof(Index), new { folderId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.MediaCreate)]
    public async Task<IActionResult> CreateFolder(string name, Guid? parentId, CancellationToken ct)
    {
        var res = await cms.CreateMediaFolderAsync(name, parentId, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Folder '{name}' created." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.MediaDelete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var res = await cms.DeleteMediaFileAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "File deleted." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}
