using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.FormsView)]
public class FormsController(IFormService forms, IDynamicModuleService modules) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Modules = await modules.GetModulesAsync(publishedOnly: true, ct);
        return View(await forms.GetFormsAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.FormsManage)]
    public async Task<IActionResult> Save(FormDefinitionDto model, string? fieldsRaw, CancellationToken ct)
    {
        // Parse compact field lines: "label|type|required|targetField"
        if (!string.IsNullOrWhiteSpace(fieldsRaw))
        {
            model.Fields = [];
            foreach (var line in fieldsRaw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = line.Split('|', StringSplitOptions.TrimEntries);
                var label = parts[0];
                var type = parts.Length > 1 && Enum.TryParse<DynamicFieldType>(parts[1], true, out var ft) ? ft : DynamicFieldType.Text;
                var req = parts.Length > 2 && (parts[2].Equals("true", StringComparison.OrdinalIgnoreCase) || parts[2].Equals("required", StringComparison.OrdinalIgnoreCase) || parts[2] == "1");
                var target = parts.Length > 3 ? parts[3] : null;
                model.Fields.Add(new FormFieldDto { Label = label, Name = label, FieldType = type, IsRequired = req, TargetModuleFieldName = target });
            }
        }

        var res = await forms.SaveFormAsync(model, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Form '{model.Name}' saved." : string.Join(" ", res.Errors);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Submissions(Guid id, CancellationToken ct)
    {
        var form = await forms.GetFormByIdAsync(id, ct);
        if (form is null) return NotFound();
        ViewBag.Form = form;
        return View(await forms.GetSubmissionsAsync(id, ct));
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(Guid id, CancellationToken ct)
    {
        var bytes = await forms.ExportSubmissionsCsvAsync(id, ct);
        return File(bytes, "text/csv", $"form-submissions-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet]
    public async Task<IActionResult> ExportExcel(Guid id, CancellationToken ct)
    {
        var bytes = await forms.ExportSubmissionsExcelAsync(id, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"form-submissions-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.FormsManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var res = await forms.DeleteFormAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Form deleted." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.WorkflowsView)]
public class WorkflowsController(IWorkflowService workflows, IDynamicModuleService modules) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Modules = await modules.GetModulesAsync(publishedOnly: true, ct);
        ViewBag.Executions = await workflows.GetExecutionsAsync(30, ct);
        return View(await workflows.GetWorkflowsAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.WorkflowsManage)]
    public async Task<IActionResult> Save(WorkflowDto model, CancellationToken ct)
    {
        var res = await workflows.SaveWorkflowAsync(model, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Workflow '{model.Name}' saved." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.WorkflowsManage)]
    public async Task<IActionResult> Toggle(Guid id, bool isActive, CancellationToken ct)
    {
        await workflows.ToggleWorkflowAsync(id, isActive, ct);
        TempData["Success"] = isActive ? "Workflow activated." : "Workflow paused.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.WorkflowsManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await workflows.DeleteWorkflowAsync(id, ct);
        TempData["Success"] = "Workflow deleted.";
        return RedirectToAction(nameof(Index));
    }
}

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.ReportsView)]
public class ReportsController(IReportService reports, IDynamicModuleService modules) : Controller
{
    public async Task<IActionResult> Index(Guid? runId, CancellationToken ct)
    {
        var list = await reports.GetReportsAsync(ct);
        ViewBag.Modules = await modules.GetModulesAsync(publishedOnly: true, ct);
        var activeId = runId ?? list.FirstOrDefault()?.Id;
        if (activeId.HasValue)
        {
            var res = await reports.RunReportAsync(activeId.Value, ct: ct);
            if (res.Succeeded) ViewBag.ActiveReport = res.Value;
        }
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.ReportsManage)]
    public async Task<IActionResult> Save(ReportDefinitionDto model, CancellationToken ct)
    {
        var res = await reports.SaveReportAsync(model, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Report '{model.Name}' saved." : res.Error;
        return RedirectToAction(nameof(Index), new { runId = res.Value?.Id });
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(Guid id, CancellationToken ct)
    {
        var res = await reports.ExportReportCsvAsync(id, ct);
        if (!res.Succeeded) return NotFound();
        return File(res.Value!, "text/csv", $"report-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet]
    public async Task<IActionResult> ExportExcel(Guid id, CancellationToken ct)
    {
        var res = await reports.ExportReportExcelAsync(id, ct);
        if (!res.Succeeded) return NotFound();
        return File(res.Value!, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"report-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "perm:" + AppPermissions.ReportsManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await reports.DeleteReportAsync(id, ct);
        TempData["Success"] = "Report deleted.";
        return RedirectToAction(nameof(Index));
    }
}

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.AuditView)]
public class AuditController(IApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? q, string? entity, CancellationToken ct)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(a => a.Action.Contains(q) || (a.UserName != null && a.UserName.Contains(q)) || a.EntityName.Contains(q));
        if (!string.IsNullOrWhiteSpace(entity))
            query = query.Where(a => a.EntityName == entity);

        ViewBag.Search = q;
        ViewBag.Entity = entity;
        ViewBag.Entities = await db.AuditLogs.AsNoTracking().Select(a => a.EntityName).Distinct().OrderBy(x => x).ToListAsync(ct);
        var logs = await query.OrderByDescending(a => a.Timestamp).Take(200).ToListAsync(ct);
        return View(logs);
    }
}

[Area("Admin")]
[Authorize(Policy = "perm:" + AppPermissions.SettingsManage)]
public class SettingsController(ISettingsService settings, IApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.EmailTemplates = await db.EmailTemplates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);
        return View(await settings.GetAllAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(CancellationToken ct)
    {
        var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in Request.Form.Keys.Where(k => k.StartsWith("cfg_", StringComparison.OrdinalIgnoreCase)))
        {
            dict[key[4..]] = Request.Form[key].ToString();
        }
        await settings.SaveSettingsAsync(dict, ct);
        TempData["Success"] = "Settings saved successfully.";
        return RedirectToAction(nameof(Index));
    }
}
