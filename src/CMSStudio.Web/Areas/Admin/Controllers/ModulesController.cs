using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.ModulesView)]
public class ModulesController(IDynamicModuleService modules) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        return View(await modules.GetModulesAsync(ct: ct));
    }

    [HttpGet, Authorize(Policy = "perm:" + AppPermissions.ModulesCreate)]
    public IActionResult Create()
    {
        return View("Edit", new DynamicModuleDetailDto { Icon = "bi-grid", NavigationGroup = "CRM Modules", DefaultPageSize = 20, SortOrder = 100 });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var module = await modules.GetModuleByIdAsync(id, ct);
        if (module is null) return NotFound();
        ViewBag.AllModules = await modules.GetModulesAsync(ct: ct);
        return View(module);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(DynamicModuleSaveRequest request, CancellationToken ct)
    {
        var res = await modules.SaveModuleAsync(request, ct);
        if (!res.Succeeded)
        {
            TempData["Error"] = string.Join(" ", res.Errors);
            if (request.Id.HasValue && request.Id != Guid.Empty)
                return RedirectToAction(nameof(Edit), new { id = request.Id.Value });
            return RedirectToAction(nameof(Create));
        }

        TempData["Success"] = $"Module '{res.Value!.PluralName}' saved.";
        return RedirectToAction(nameof(Edit), new { id = res.Value.Id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.ModulesEdit)]
    public async Task<IActionResult> SaveField(DynamicFieldSaveRequest request, CancellationToken ct)
    {
        var res = await modules.SaveFieldAsync(request, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded
            ? $"Field '{res.Value!.Label}' saved."
            : string.Join(" ", res.Errors);
        return RedirectToAction(nameof(Edit), new { id = request.DynamicModuleId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.ModulesEdit)]
    public async Task<IActionResult> DeleteField(Guid fieldId, Guid moduleId, CancellationToken ct)
    {
        var res = await modules.DeleteFieldAsync(fieldId, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Field removed." : res.Error;
        return RedirectToAction(nameof(Edit), new { id = moduleId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.ModulesEdit)]
    public async Task<IActionResult> ReorderFields(Guid id, [FromBody] List<Guid> orderedFieldIds, CancellationToken ct)
    {
        if (orderedFieldIds is null || orderedFieldIds.Count == 0)
            return BadRequest();
        await modules.ReorderFieldsAsync(id, orderedFieldIds, ct);
        return Ok(new { ok = true });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.ModulesPublish)]
    public async Task<IActionResult> Publish(Guid id, CancellationToken ct)
    {
        var res = await modules.PublishModuleAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded
            ? "Module published! It is now live in the sidebar."
            : res.Error;
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.ModulesPublish)]
    public async Task<IActionResult> Unpublish(Guid id, CancellationToken ct)
    {
        var res = await modules.UnpublishModuleAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Module unpublished." : res.Error;
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.ModulesDelete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var res = await modules.DeleteModuleAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Module deleted." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.ModulesEdit)]
    public async Task<IActionResult> AddRelationship(Guid sourceModuleId, Guid targetModuleId, string name, RelationshipType type, string? inverseLabel, CancellationToken ct)
    {
        var res = await modules.AddRelationshipAsync(sourceModuleId, targetModuleId, name, type, inverseLabel, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Relationship added." : res.Error;
        return RedirectToAction(nameof(Edit), new { id = sourceModuleId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.ModulesEdit)]
    public async Task<IActionResult> DeleteRelationship(Guid relationshipId, Guid moduleId, CancellationToken ct)
    {
        var res = await modules.DeleteRelationshipAsync(relationshipId, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Relationship deleted." : res.Error;
        return RedirectToAction(nameof(Edit), new { id = moduleId });
    }
}
