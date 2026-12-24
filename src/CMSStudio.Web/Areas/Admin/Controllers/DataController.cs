using System.Security.Claims;
using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
[Route("Admin/Data/{slug}")]
public class DataController(
    IDynamicModuleService modules,
    IDynamicRecordService records,
    IPermissionService permissions,
    IFileStorageService storage) : Controller
{
    private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet("")]
    public async Task<IActionResult> Index(string slug, string? q, string? sortBy, string sortDir = "desc", int page = 1, CancellationToken ct = default)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null || !module.IsPublished) return NotFound();

        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "view", ct))
            return Forbid();

        var opts = new QueryOptions { Search = q, SortBy = sortBy, SortDirection = sortDir, Page = page, PageSize = module.DefaultPageSize };
        foreach (var key in Request.Query.Keys.Where(k => k.StartsWith("f_", StringComparison.OrdinalIgnoreCase)))
        {
            opts.Filters[key[2..]] = Request.Query[key].ToString();
        }

        var result = await records.GetRecordsAsync(slug, opts, CurrentUserId, ct);
        ViewBag.Module = module;
        ViewBag.Options = opts;
        ViewBag.LookupOptions = await LoadLookupsAsync(module, ct);
        ViewBag.CanCreate = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "create", ct);
        ViewBag.CanEdit = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "edit", ct);
        ViewBag.CanDelete = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "delete", ct);
        ViewBag.CanExport = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "export", ct);
        ViewBag.CanImport = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "import", ct);
        return View(result);
    }

    [HttpGet("Create")]
    public async Task<IActionResult> Create(string slug, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null || !module.IsPublished) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "create", ct))
            return Forbid();

        ViewBag.Module = module;
        ViewBag.LookupOptions = await LoadLookupsAsync(module, ct);
        return View("Form", new DynamicRecordDto { ModuleSlug = module.Slug, DynamicModuleId = module.Id });
    }

    [HttpGet("Edit/{id:guid}")]
    public async Task<IActionResult> Edit(string slug, Guid id, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null || !module.IsPublished) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "edit", ct))
            return Forbid();

        var record = await records.GetRecordByIdAsync(slug, id, ct);
        if (record is null) return NotFound();

        ViewBag.Module = module;
        ViewBag.LookupOptions = await LoadLookupsAsync(module, ct);
        return View("Form", record);
    }

    [HttpPost("Save")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(string slug, Guid? id, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null || !module.IsPublished) return NotFound();

        var action = id.HasValue && id != Guid.Empty ? "edit" : "create";
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, action, ct))
            return Forbid();

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in module.Fields)
        {
            if (field.FieldType is DynamicFieldType.Boolean or DynamicFieldType.Checkbox)
            {
                values[field.Name] = Request.Form[field.Name].Contains("true", StringComparer.OrdinalIgnoreCase) ? "true" : "false";
            }
            else if (field.FieldType == DynamicFieldType.MultiSelect)
            {
                values[field.Name] = string.Join(",", Request.Form[field.Name].Where(x => !string.IsNullOrWhiteSpace(x)));
            }
            else
            {
                values[field.Name] = Request.Form[field.Name].ToString();
            }
        }

        var res = id.HasValue && id != Guid.Empty
            ? await records.UpdateRecordAsync(slug, id.Value, values, ct)
            : await records.CreateRecordAsync(slug, values, CurrentUserId, ct);

        if (!res.Succeeded)
        {
            ViewBag.Module = module;
            ViewBag.Errors = res.Errors;
            ViewBag.LookupOptions = await LoadLookupsAsync(module, ct);
            return View("Form", new DynamicRecordDto { Id = id ?? Guid.Empty, ModuleSlug = module.Slug, DynamicModuleId = module.Id, Values = values });
        }

        TempData["Success"] = $"{module.DisplayName} '{res.Value!.DisplayTitle}' saved.";
        return RedirectToAction(nameof(Details), new { slug, id = res.Value.Id });
    }

    [HttpGet("Details/{id:guid}")]
    public async Task<IActionResult> Details(string slug, Guid id, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null || !module.IsPublished) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "view", ct))
            return Forbid();

        var record = await records.GetRecordByIdAsync(slug, id, ct);
        if (record is null) return NotFound();

        ViewBag.Module = module;
        ViewBag.CanEdit = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "edit", ct);
        ViewBag.CanDelete = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "delete", ct);
        return View(record);
    }

    [HttpPost("Delete/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string slug, Guid id, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "delete", ct))
            return Forbid();

        var res = await records.DeleteRecordAsync(slug, id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"{module.DisplayName} deleted." : res.Error;
        return RedirectToAction(nameof(Index), new { slug });
    }

    [HttpPost("BulkDelete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkDelete(string slug, List<Guid> ids, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "delete", ct))
            return Forbid();

        if (ids is { Count: > 0 })
        {
            var res = await records.BulkDeleteAsync(slug, ids, ct);
            TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Deleted {res.Value} record(s)." : res.Error;
        }
        return RedirectToAction(nameof(Index), new { slug });
    }

    [HttpGet("ExportCsv")]
    public async Task<IActionResult> ExportCsv(string slug, string? q, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "export", ct))
            return Forbid();

        var opts = new QueryOptions { Search = q };
        foreach (var key in Request.Query.Keys.Where(k => k.StartsWith("f_", StringComparison.OrdinalIgnoreCase)))
            opts.Filters[key[2..]] = Request.Query[key].ToString();

        var bytes = await records.ExportCsvAsync(slug, opts, ct);
        return File(bytes, "text/csv", $"{module.Slug}-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet("ExportExcel")]
    public async Task<IActionResult> ExportExcel(string slug, string? q, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "export", ct))
            return Forbid();

        var opts = new QueryOptions { Search = q };
        foreach (var key in Request.Query.Keys.Where(k => k.StartsWith("f_", StringComparison.OrdinalIgnoreCase)))
            opts.Filters[key[2..]] = Request.Query[key].ToString();

        var bytes = await records.ExportExcelAsync(slug, opts, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{module.Slug}-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpPost("ImportCsv")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportCsv(string slug, IFormFile file, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "import", ct))
            return Forbid();

        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Please select a CSV file to import.";
            return RedirectToAction(nameof(Index), new { slug });
        }

        await using var stream = file.OpenReadStream();
        var res = await records.ImportCsvAsync(slug, stream, ct);
        if (!res.Succeeded)
        {
            TempData["Error"] = res.Error;
        }
        else
        {
            var msg = $"Imported {res.Value!.ImportedCount} of {res.Value.TotalRows} row(s).";
            if (res.Value.FailedCount > 0)
            {
                TempData["Error"] = $"{msg} Failed: {res.Value.FailedCount}. First errors: {string.Join(" | ", res.Value.Errors.Take(3))}";
            }
            else
            {
                TempData["Success"] = msg;
            }
        }
        return RedirectToAction(nameof(Index), new { slug });
    }

    [HttpPost("Attach/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Attach(string slug, Guid id, IFormFile file, string? description, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "edit", ct))
            return Forbid();

        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Please choose a file.";
            return RedirectToAction(nameof(Details), new { slug, id });
        }

        await using var stream = file.OpenReadStream();
        var upload = await storage.SaveFileAsync(stream, file.FileName, file.ContentType, file.Length, null, description, ct);
        if (!upload.Succeeded)
        {
            TempData["Error"] = upload.Error;
            return RedirectToAction(nameof(Details), new { slug, id });
        }

        await records.AddAttachmentAsync(slug, id, upload.Value!.Id, description, ct);
        TempData["Success"] = "Attachment uploaded.";
        return RedirectToAction(nameof(Details), new { slug, id });
    }

    private async Task<Dictionary<Guid, List<LookupOptionDto>>> LoadLookupsAsync(DynamicModuleDetailDto module, CancellationToken ct)
    {
        var map = new Dictionary<Guid, List<LookupOptionDto>>();
        foreach (var f in module.Fields.Where(x => x.FieldType is DynamicFieldType.Lookup or DynamicFieldType.Relation && x.TargetModuleId.HasValue))
        {
            var tid = f.TargetModuleId!.Value;
            if (!map.ContainsKey(tid))
                map[tid] = await records.GetLookupOptionsAsync(tid, ct: ct);
        }
        return map;
    }
}
