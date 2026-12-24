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
    IFileStorageService storage,
    ISavedViewService savedViews,
    ICommentService comments) : Controller
{
    private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);
    private IReadOnlyList<string> CurrentRoles => User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

    [HttpGet("")]
    public async Task<IActionResult> Index(string slug, string? q, string? sortBy, string sortDir = "desc", int page = 1, Guid? viewId = null, CancellationToken ct = default)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null || !module.IsPublished) return NotFound();

        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "view", ct))
            return Forbid();

        var views = await savedViews.GetViewsForModuleAsync(module.Id, CurrentUserId, CurrentRoles, ct);
        var activeView = viewId.HasValue ? views.FirstOrDefault(v => v.Id == viewId.Value) : null;

        var opts = new QueryOptions
        {
            Search = q,
            SortBy = sortBy ?? activeView?.SortBy,
            SortDirection = activeView?.SortDirection ?? sortDir,
            Page = page,
            PageSize = module.DefaultPageSize
        };
        foreach (var key in Request.Query.Keys.Where(k => k.StartsWith("f_", StringComparison.OrdinalIgnoreCase)))
        {
            opts.Filters[key[2..]] = Request.Query[key].ToString();
        }

        var result = await records.GetRecordsAsync(slug, opts, CurrentUserId, ct);
        if (activeView is { Filters.Count: > 0 })
        {
            result.Items = result.Items.Where(r => AdvancedFilterEvaluator.Matches(r, activeView.FilterLogic, activeView.Filters)).ToList();
            result.TotalCount = result.Items.Count;
        }

        ViewBag.Module = module;
        ViewBag.Options = opts;
        ViewBag.SavedViews = views;
        ViewBag.ActiveView = activeView;
        ViewBag.LookupOptions = await LoadLookupsAsync(module, ct);
        ViewBag.CanCreate = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "create", ct);
        ViewBag.CanEdit = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "edit", ct);
        ViewBag.CanDelete = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "delete", ct);
        ViewBag.CanExport = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "export", ct);
        ViewBag.CanImport = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "import", ct);
        return View(result);
    }

    [HttpGet("Kanban")]
    public async Task<IActionResult> Kanban(string slug, string? groupBy, string? q, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null || !module.IsPublished) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "view", ct))
            return Forbid();

        var dropdownFields = module.Fields.Where(f => f.FieldType == DynamicFieldType.Dropdown && f.Options.Count > 0).ToList();
        var groupField = (!string.IsNullOrWhiteSpace(groupBy)
            ? dropdownFields.FirstOrDefault(f => f.Name.Equals(groupBy, StringComparison.OrdinalIgnoreCase))
            : null)
            ?? dropdownFields.FirstOrDefault(f => f.Name.Equals("status", StringComparison.OrdinalIgnoreCase))
            ?? dropdownFields.FirstOrDefault();

        if (groupField is null)
        {
            TempData["Error"] = "Add at least one Dropdown field (e.g. Status) to use Kanban view.";
            return RedirectToAction(nameof(Index), new { slug });
        }

        var data = await records.GetRecordsAsync(slug, new QueryOptions { Search = q, Page = 1, PageSize = 200 }, CurrentUserId, ct);
        var cols = groupField.Options.OrderBy(o => o.SortOrder)
            .Select(o => new KanbanColumnDto
            {
                Key = o.Value,
                Label = o.Label,
                Cards = data.Items.Where(r => string.Equals(r.Values.GetValueOrDefault(groupField.Name), o.Value, StringComparison.OrdinalIgnoreCase)).ToList()
            }).ToList();

        var unassigned = data.Items.Where(r => string.IsNullOrWhiteSpace(r.Values.GetValueOrDefault(groupField.Name)) ||
            !groupField.Options.Any(o => o.Value.Equals(r.Values.GetValueOrDefault(groupField.Name), StringComparison.OrdinalIgnoreCase))).ToList();
        if (unassigned.Count > 0)
            cols.Insert(0, new KanbanColumnDto { Key = "", Label = "Unassigned", Cards = unassigned });

        ViewBag.CanEdit = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "edit", ct);
        ViewBag.CanCreate = await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "create", ct);
        ViewBag.Search = q;
        return View(new KanbanBoardDto
        {
            Module = module,
            GroupByFieldName = groupField.Name,
            GroupByFieldLabel = groupField.Label,
            AvailableGroupFields = dropdownFields.Select(f => f.Name).ToList(),
            Columns = cols
        });
    }

    public sealed record MoveKanbanRequest(Guid RecordId, string FieldName, string NewValue);

    [HttpPost("MoveKanban")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveKanban(string slug, [FromBody] MoveKanbanRequest req, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "edit", ct))
            return Forbid();

        var res = await records.UpdateRecordAsync(slug, req.RecordId, new Dictionary<string, string?> { [req.FieldName] = req.NewValue }, ct);
        return res.Succeeded ? Ok(new { ok = true }) : BadRequest(new { error = res.Error });
    }

    [HttpGet("Calendar")]
    public async Task<IActionResult> Calendar(string slug, string? dateField, int? year, int? month, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null || !module.IsPublished) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "view", ct))
            return Forbid();

        var dateFields = module.Fields.Where(f => f.FieldType is DynamicFieldType.Date or DynamicFieldType.DateTime).ToList();
        var chosenField = !string.IsNullOrWhiteSpace(dateField)
            ? dateFields.FirstOrDefault(f => f.Name.Equals(dateField, StringComparison.OrdinalIgnoreCase))
            : dateFields.FirstOrDefault();

        var targetYear = year ?? DateTime.UtcNow.Year;
        var targetMonth = Math.Clamp(month ?? DateTime.UtcNow.Month, 1, 12);
        var data = await records.GetRecordsAsync(slug, new QueryOptions { Page = 1, PageSize = 200 }, CurrentUserId, ct);

        var events = new List<CalendarEventDto>();
        foreach (var r in data.Items)
        {
            DateTime dt;
            if (chosenField is not null && DateTime.TryParse(r.Values.GetValueOrDefault(chosenField.Name), out var parsed))
                dt = parsed.Date;
            else
                dt = r.CreatedAt.UtcDateTime.Date;

            if (dt.Year == targetYear && dt.Month == targetMonth)
            {
                events.Add(new CalendarEventDto
                {
                    RecordId = r.Id,
                    RecordNumber = r.RecordNumber,
                    Title = r.DisplayTitle,
                    Status = r.Status,
                    Date = dt,
                    Url = $"/Admin/Data/{slug}/Details/{r.Id}"
                });
            }
        }

        ViewBag.Module = module;
        ViewBag.DateFields = dateFields;
        ViewBag.SelectedDateField = chosenField?.Name ?? "_created";
        ViewBag.Year = targetYear;
        ViewBag.Month = targetMonth;
        return View(events);
    }

    [HttpPost("SaveView")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveView(string slug, string name, string? filterField, string? filterOp, string? filterVal, string filterLogic, bool isShared, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null || CurrentUserId is null) return NotFound();

        var filters = new List<FilterConditionDto>();
        if (!string.IsNullOrWhiteSpace(filterField))
            filters.Add(new FilterConditionDto { Field = filterField, Operator = filterOp ?? "Contains", Value = filterVal });

        var res = await savedViews.SaveViewAsync(new SavedModuleViewDto
        {
            DynamicModuleId = module.Id,
            Name = name,
            ViewMode = "Grid",
            FilterLogic = filterLogic == "OR" ? "OR" : "AND",
            Filters = filters,
            IsShared = isShared
        }, CurrentUserId, User.Identity?.Name, CurrentRoles, ct);

        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Saved view '{name}'." : res.Error;
        return RedirectToAction(nameof(Index), new { slug, viewId = res.Value?.Id });
    }

    [HttpPost("DeleteView")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteView(string slug, Guid viewId, CancellationToken ct)
    {
        if (CurrentUserId is null) return Forbid();
        var res = await savedViews.DeleteViewAsync(viewId, CurrentUserId, CurrentRoles, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "View deleted." : res.Error;
        return RedirectToAction(nameof(Index), new { slug });
    }

    [HttpPost("BulkStatus")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkStatus(string slug, List<Guid> ids, string newStatus, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null) return NotFound();
        if (CurrentUserId is null || !await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "edit", ct))
            return Forbid();

        var updated = 0;
        foreach (var id in ids ?? [])
        {
            var r = await records.UpdateRecordAsync(slug, id, new Dictionary<string, string?> { ["status"] = newStatus }, ct);
            if (r.Succeeded) updated++;
        }
        TempData["Success"] = $"Updated status to '{newStatus}' for {updated} record(s).";
        return RedirectToAction(nameof(Index), new { slug });
    }

    [HttpPost("Comment/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(string slug, Guid id, string body, CancellationToken ct)
    {
        var module = await modules.GetModuleBySlugAsync(slug, ct);
        if (module is null || CurrentUserId is null) return NotFound();
        if (!await permissions.CanAccessModuleAsync(CurrentUserId, module.Id, "view", ct)) return Forbid();

        var res = await comments.AddCommentAsync(slug, id, body, CurrentUserId, User.Identity?.Name ?? "user", ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Comment posted." : res.Error;
        return RedirectToAction(nameof(Details), new { slug, id });
    }

    [HttpPost("DeleteComment/{recordId:guid}/{commentId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(string slug, Guid recordId, Guid commentId, CancellationToken ct)
    {
        if (CurrentUserId is null) return Forbid();
        var res = await comments.DeleteCommentAsync(commentId, CurrentUserId, CurrentRoles, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Comment removed." : res.Error;
        return RedirectToAction(nameof(Details), new { slug, id = recordId });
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
        ViewBag.Comments = await comments.GetCommentsAsync(id, CurrentUserId, CurrentRoles, ct);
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
