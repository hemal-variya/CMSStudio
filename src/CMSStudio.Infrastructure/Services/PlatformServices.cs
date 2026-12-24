using System.Text.Json;
using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Entities.CRM;
using CMSStudio.Domain.Entities.Platform;
using CMSStudio.Domain.Enums;
using CMSStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Infrastructure.Services;

public sealed class DashboardService(
    IApplicationDbContext db,
    UserManager<ApplicationUser> userManager) : IDashboardService
{
    public async Task<DashboardSummaryDto> GetSummaryAsync(int days = 30, CancellationToken ct = default)
    {
        var since = DateTimeOffset.UtcNow.AddDays(-Math.Clamp(days, 7, 365));

        var dto = new DashboardSummaryDto
        {
            TotalUsers = await userManager.Users.CountAsync(ct),
            TotalPages = await db.Pages.CountAsync(ct),
            PublishedPages = await db.Pages.CountAsync(p => p.Status == ContentStatus.Published, ct),
            DraftPages = await db.Pages.CountAsync(p => p.Status == ContentStatus.Draft, ct),
            TotalPosts = await db.Posts.CountAsync(ct),
            PublishedPosts = await db.Posts.CountAsync(p => p.Status == ContentStatus.Published, ct),
            TotalMediaFiles = await db.MediaFiles.CountAsync(ct),
            TotalModules = await db.DynamicModules.CountAsync(ct),
            PublishedModules = await db.DynamicModules.CountAsync(m => m.IsPublished && m.IsEnabled, ct),
            TotalRecords = await db.DynamicRecords.CountAsync(ct),
            TotalForms = await db.FormDefinitions.CountAsync(ct),
            TotalFormSubmissions = await db.FormSubmissions.CountAsync(ct),
            ActiveWorkflows = await db.Workflows.CountAsync(w => w.IsActive, ct)
        };

        var moduleCounts = await db.DynamicModules.AsNoTracking()
            .Where(m => m.IsPublished)
            .OrderByDescending(m => m.Records.Count(r => !r.IsDeleted))
            .Select(m => new ChartPointDto(m.PluralName, m.Records.Count(r => !r.IsDeleted), null))
            .Take(8)
            .ToListAsync(ct);
        dto.RecordsByModule = moduleCounts;

        var recentPostDates = await db.Posts.AsNoTracking()
            .Where(p => p.CreatedAt >= since)
            .Select(p => p.CreatedAt.Date)
            .ToListAsync(ct);
        var recentPageDates = await db.Pages.AsNoTracking()
            .Where(p => p.CreatedAt >= since)
            .Select(p => p.CreatedAt.Date)
            .ToListAsync(ct);
        var recentRecordDates = await db.DynamicRecords.AsNoTracking()
            .Where(r => r.CreatedAt >= since)
            .Select(r => r.CreatedAt.Date)
            .ToListAsync(ct);

        var combined = recentPostDates.Concat(recentPageDates).Concat(recentRecordDates)
            .GroupBy(d => new { d.Year, d.Month })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .Select(g => new ChartPointDto($"{new DateTime(g.Key.Year, g.Key.Month, 1):MMM yyyy}", g.Count(), null))
            .ToList();
        if (combined.Count == 0)
            combined.Add(new ChartPointDto(DateTimeOffset.UtcNow.ToString("MMM yyyy"), 0));
        dto.ContentPublishingTrend = combined;

        dto.RecentModules = await db.DynamicModules.AsNoTracking()
            .OrderByDescending(m => m.CreatedAt)
            .Take(5)
            .Select(m => new DynamicModuleListItemDto
            {
                Id = m.Id,
                Name = m.Name,
                DisplayName = m.DisplayName,
                PluralName = m.PluralName,
                Slug = m.Slug,
                Icon = m.Icon,
                NavigationGroup = m.NavigationGroup,
                IsPublished = m.IsPublished,
                IsEnabled = m.IsEnabled,
                FieldCount = m.Fields.Count(f => !f.IsDeleted),
                RecordCount = m.Records.Count(r => !r.IsDeleted),
                CreatedAt = m.CreatedAt
            }).ToListAsync(ct);

        dto.RecentActivities = await db.ActivityLogs.AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(10)
            .Select(a => new ActivityLogDto(a.Id, a.UserName, a.Category, a.Summary, a.Icon ?? "bi-activity", a.LinkUrl, a.CreatedAt))
            .ToListAsync(ct);

        dto.RecentRecords = await db.DynamicRecords.AsNoTracking()
            .Include(r => r.DynamicModule)
            .OrderByDescending(r => r.CreatedAt)
            .Take(8)
            .Select(r => new RecentRecordSummaryDto(r.Id, r.DynamicModule.Slug, r.DynamicModule.PluralName, r.DynamicModule.Icon, r.RecordNumber, r.DisplayTitle, r.Status, r.CreatedAt))
            .ToListAsync(ct);

        return dto;
    }
}

public sealed class FormService(
    IApplicationDbContext db,
    IDynamicRecordService recordService,
    INotificationService notifications,
    IAuditService audit,
    IExcelExportService excel) : IFormService
{
    public async Task<List<FormDefinitionDto>> GetFormsAsync(CancellationToken ct = default)
    {
        var forms = await db.FormDefinitions.AsNoTracking()
            .Include(f => f.Fields.OrderBy(x => x.SortOrder))
            .Include(f => f.Submissions)
            .OrderByDescending(f => f.CreatedAt)
            .ToListAsync(ct);

        var modIds = forms.Where(f => f.TargetModuleId.HasValue).Select(f => f.TargetModuleId!.Value).Distinct().ToList();
        var modNames = modIds.Count > 0
            ? await db.DynamicModules.AsNoTracking().Where(m => modIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.PluralName, ct)
            : new Dictionary<Guid, string>();

        return forms.Select(f => Map(f, f.TargetModuleId.HasValue && modNames.TryGetValue(f.TargetModuleId.Value, out var n) ? n : null)).ToList();
    }

    public async Task<FormDefinitionDto?> GetFormByIdAsync(Guid id, CancellationToken ct = default)
    {
        var f = await db.FormDefinitions.AsNoTracking()
            .Include(x => x.Fields.OrderBy(y => y.SortOrder))
            .Include(x => x.Submissions)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        return f is null ? null : Map(f, null);
    }

    public async Task<FormDefinitionDto?> GetPublishedFormBySlugAsync(string slug, CancellationToken ct = default)
    {
        var clean = SlugHelper.GenerateSlug(slug);
        var f = await db.FormDefinitions.AsNoTracking()
            .Include(x => x.Fields.OrderBy(y => y.SortOrder))
            .FirstOrDefaultAsync(x => x.Slug == clean && x.IsPublished, ct);
        return f is null ? null : Map(f, null);
    }

    public async Task<Result<FormDefinitionDto>> SaveFormAsync(FormDefinitionDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return Result<FormDefinitionDto>.Failure("Form name is required.");
        var slug = SlugHelper.GenerateSlug(string.IsNullOrWhiteSpace(dto.Slug) ? dto.Name : dto.Slug);
        var dup = await db.FormDefinitions.AnyAsync(f => f.Slug == slug && f.Id != dto.Id, ct);
        if (dup) return Result<FormDefinitionDto>.Failure($"A form with slug '{slug}' already exists.");

        FormDefinition entity;
        var isNew = dto.Id == Guid.Empty;
        if (isNew)
        {
            entity = new FormDefinition();
            db.FormDefinitions.Add(entity);
        }
        else
        {
            entity = await db.FormDefinitions.Include(f => f.Fields).FirstOrDefaultAsync(f => f.Id == dto.Id, ct) ?? null!;
            if (entity is null) return Result<FormDefinitionDto>.Failure("Form not found.");
        }

        entity.Name = dto.Name.Trim();
        entity.Slug = slug;
        entity.Description = dto.Description?.Trim();
        entity.SubmitButtonText = string.IsNullOrWhiteSpace(dto.SubmitButtonText) ? "Submit" : dto.SubmitButtonText.Trim();
        entity.SuccessMessage = string.IsNullOrWhiteSpace(dto.SuccessMessage) ? "Thank you! Your submission has been received." : dto.SuccessMessage.Trim();
        entity.TargetModuleId = dto.TargetModuleId;
        entity.NotificationEmail = dto.NotificationEmail?.Trim();
        entity.IsPublished = dto.IsPublished;
        entity.EnableHoneypot = dto.EnableHoneypot;

        if (dto.Fields.Count > 0)
        {
            if (entity.Fields.Count > 0)
                db.FormFields.RemoveRange(entity.Fields);

            for (var i = 0; i < dto.Fields.Count; i++)
            {
                var fld = dto.Fields[i];
                if (string.IsNullOrWhiteSpace(fld.Label)) continue;
                db.FormFields.Add(new FormField
                {
                    FormDefinitionId = entity.Id,
                    Name = SlugHelper.ToSafeFieldName(string.IsNullOrWhiteSpace(fld.Name) ? fld.Label : fld.Name),
                    Label = fld.Label.Trim(),
                    FieldType = fld.FieldType,
                    IsRequired = fld.IsRequired,
                    Placeholder = fld.Placeholder?.Trim(),
                    OptionsCsv = fld.OptionsCsv?.Trim(),
                    TargetModuleFieldName = fld.TargetModuleFieldName?.Trim(),
                    SortOrder = (i + 1) * 10
                });
            }
        }

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(isNew ? "FormCreated" : "FormUpdated", nameof(FormDefinition), entity.Id.ToString(), new { entity.Name, entity.Slug }, ct);
        return Result<FormDefinitionDto>.Success((await GetFormByIdAsync(entity.Id, ct))!);
    }

    public async Task<Result> DeleteFormAsync(Guid id, CancellationToken ct = default)
    {
        var form = await db.FormDefinitions.FirstOrDefaultAsync(f => f.Id == id, ct);
        if (form is null) return Result.Failure("Form not found.");
        db.FormDefinitions.Remove(form);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<Guid>> SubmitFormAsync(string slug, IDictionary<string, string?> values, string? ipAddress, string? userAgent, string? honeypot, CancellationToken ct = default)
    {
        var form = await db.FormDefinitions
            .Include(f => f.Fields.OrderBy(x => x.SortOrder))
            .FirstOrDefaultAsync(f => f.Slug == slug && f.IsPublished, ct);
        if (form is null) return Result<Guid>.Failure("Form not found.");

        if (form.EnableHoneypot && !string.IsNullOrWhiteSpace(honeypot))
            return Result<Guid>.Success(Guid.Empty); // silently drop spam bots

        var errors = new List<string>();
        var sanitized = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in form.Fields)
        {
            values.TryGetValue(field.Name, out var raw);
            var trimmed = raw?.Trim();
            if (field.IsRequired && string.IsNullOrEmpty(trimmed))
                errors.Add($"{field.Label} is required.");
            sanitized[field.Name] = trimmed;
        }
        if (errors.Count > 0) return Result<Guid>.Failure(errors);

        Guid? createdRecordId = null;
        if (form.TargetModuleId.HasValue)
        {
            var module = await db.DynamicModules.AsNoTracking().FirstOrDefaultAsync(m => m.Id == form.TargetModuleId.Value, ct);
            if (module is not null)
            {
                var mapped = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                foreach (var field in form.Fields)
                {
                    var key = !string.IsNullOrWhiteSpace(field.TargetModuleFieldName) ? field.TargetModuleFieldName : field.Name;
                    mapped[key] = sanitized.GetValueOrDefault(field.Name);
                }
                var recRes = await recordService.CreateRecordAsync(module.Slug, mapped, ct: ct);
                if (recRes.Succeeded && recRes.Value is not null)
                    createdRecordId = recRes.Value.Id;
            }
        }

        var submission = new FormSubmission
        {
            FormDefinitionId = form.Id,
            DataJson = JsonSerializer.Serialize(sanitized),
            CreatedDynamicRecordId = createdRecordId,
            SubmitterIp = ipAddress,
            UserAgent = userAgent?.Length > 300 ? userAgent[..300] : userAgent,
            SubmittedAt = DateTimeOffset.UtcNow
        };
        db.FormSubmissions.Add(submission);
        await db.SaveChangesAsync(ct);

        await notifications.NotifyAdminsAsync($"New submission: {form.Name}", "A visitor submitted a public form.", "Info", $"/Admin/Forms/Submissions/{form.Id}", ct);
        return Result<Guid>.Success(submission.Id);
    }

    public Task<List<FormSubmission>> GetSubmissionsAsync(Guid formId, CancellationToken ct = default) =>
        db.FormSubmissions.AsNoTracking()
            .Where(s => s.FormDefinitionId == formId)
            .OrderByDescending(s => s.SubmittedAt)
            .Take(200)
            .ToListAsync(ct);

    public async Task<byte[]> ExportSubmissionsCsvAsync(Guid formId, CancellationToken ct = default)
    {
        var form = await db.FormDefinitions.AsNoTracking().Include(f => f.Fields.OrderBy(x => x.SortOrder)).FirstOrDefaultAsync(f => f.Id == formId, ct);
        if (form is null) return [];
        var subs = await GetSubmissionsAsync(formId, ct);
        var headers = new List<string> { "Submitted At" };
        headers.AddRange(form.Fields.Select(f => f.Label));
        var rows = subs.Select(s =>
        {
            Dictionary<string, string?> dict;
            try { dict = JsonSerializer.Deserialize<Dictionary<string, string?>>(s.DataJson) ?? []; }
            catch { dict = []; }
            var row = new List<string?> { s.SubmittedAt.ToString("yyyy-MM-dd HH:mm") };
            row.AddRange(form.Fields.Select(f => dict.GetValueOrDefault(f.Name)));
            return (IReadOnlyList<string?>)row;
        });
        return CsvSafeHelper.BuildCsvBytes(headers, rows);
    }

    public async Task<byte[]> ExportSubmissionsExcelAsync(Guid formId, CancellationToken ct = default)
    {
        var form = await db.FormDefinitions.AsNoTracking().Include(f => f.Fields.OrderBy(x => x.SortOrder)).FirstOrDefaultAsync(f => f.Id == formId, ct);
        if (form is null) return [];
        var subs = await GetSubmissionsAsync(formId, ct);
        var headers = new List<string> { "Submitted At" };
        headers.AddRange(form.Fields.Select(f => f.Label));
        var rows = subs.Select(s =>
        {
            Dictionary<string, string?> dict;
            try { dict = JsonSerializer.Deserialize<Dictionary<string, string?>>(s.DataJson) ?? []; }
            catch { dict = []; }
            var row = new List<string?> { s.SubmittedAt.ToString("yyyy-MM-dd HH:mm") };
            row.AddRange(form.Fields.Select(f => dict.GetValueOrDefault(f.Name)));
            return (IReadOnlyList<string?>)row;
        });
        return excel.BuildWorkbook(form.Name, headers, rows);
    }

    private static FormDefinitionDto Map(FormDefinition f, string? targetModuleName) => new()
    {
        Id = f.Id,
        Name = f.Name,
        Slug = f.Slug,
        Description = f.Description,
        SubmitButtonText = f.SubmitButtonText,
        SuccessMessage = f.SuccessMessage,
        TargetModuleId = f.TargetModuleId,
        TargetModuleName = targetModuleName,
        NotificationEmail = f.NotificationEmail,
        IsPublished = f.IsPublished,
        EnableHoneypot = f.EnableHoneypot,
        SubmissionCount = f.Submissions.Count,
        Fields = f.Fields.OrderBy(x => x.SortOrder).Select(x => new FormFieldDto
        {
            Id = x.Id,
            Name = x.Name,
            Label = x.Label,
            FieldType = x.FieldType,
            IsRequired = x.IsRequired,
            Placeholder = x.Placeholder,
            OptionsCsv = x.OptionsCsv,
            TargetModuleFieldName = x.TargetModuleFieldName,
            SortOrder = x.SortOrder
        }).ToList()
    };
}

public sealed class WorkflowService(
    IApplicationDbContext db,
    INotificationService notifications,
    IEmailService emailService,
    IAuditService audit) : IWorkflowService
{
    public async Task<List<WorkflowDto>> GetWorkflowsAsync(CancellationToken ct = default)
    {
        var items = await db.Workflows.AsNoTracking()
            .Include(w => w.Rules.OrderBy(r => r.SortOrder))
            .Include(w => w.Actions.OrderBy(a => a.SortOrder))
            .Include(w => w.Executions)
            .OrderByDescending(w => w.CreatedAt)
            .ToListAsync(ct);

        var modIds = items.Where(w => w.DynamicModuleId.HasValue).Select(w => w.DynamicModuleId!.Value).Distinct().ToList();
        var modNames = modIds.Count > 0
            ? await db.DynamicModules.AsNoTracking().Where(m => modIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.PluralName, ct)
            : new Dictionary<Guid, string>();

        return items.Select(w =>
        {
            var r = w.Rules.FirstOrDefault();
            var a = w.Actions.FirstOrDefault();
            return new WorkflowDto
            {
                Id = w.Id,
                Name = w.Name,
                Description = w.Description,
                DynamicModuleId = w.DynamicModuleId,
                ModuleName = w.DynamicModuleId.HasValue && modNames.TryGetValue(w.DynamicModuleId.Value, out var nm) ? nm : "All",
                TriggerType = w.TriggerType,
                IsActive = w.IsActive,
                ConditionField = r?.FieldName,
                ConditionOperator = r?.Operator,
                ConditionValue = r?.CompareValue,
                ActionType = a?.ActionType,
                ActionConfigJson = a?.ConfigJson,
                ExecutionCount = w.Executions.Count,
                LastExecutedAt = w.Executions.OrderByDescending(e => e.ExecutedAt).FirstOrDefault()?.ExecutedAt
            };
        }).ToList();
    }

    public async Task<Result<WorkflowDto>> SaveWorkflowAsync(WorkflowDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return Result<WorkflowDto>.Failure("Workflow name is required.");

        var wf = dto.Id == Guid.Empty ? new Workflow() : await db.Workflows.Include(w => w.Rules).Include(w => w.Actions).FirstOrDefaultAsync(w => w.Id == dto.Id, ct);
        if (wf is null) return Result<WorkflowDto>.Failure("Workflow not found.");

        wf.Name = dto.Name.Trim();
        wf.Description = dto.Description?.Trim();
        wf.DynamicModuleId = dto.DynamicModuleId;
        wf.TriggerType = dto.TriggerType;
        wf.IsActive = dto.IsActive;

        if (dto.Id == Guid.Empty) db.Workflows.Add(wf);
        else
        {
            db.WorkflowRules.RemoveRange(wf.Rules);
            db.WorkflowActions.RemoveRange(wf.Actions);
        }

        if (!string.IsNullOrWhiteSpace(dto.ConditionField))
        {
            db.WorkflowRules.Add(new WorkflowRule
            {
                WorkflowId = wf.Id,
                FieldName = dto.ConditionField.Trim(),
                Operator = string.IsNullOrWhiteSpace(dto.ConditionOperator) ? "Equals" : dto.ConditionOperator,
                CompareValue = dto.ConditionValue?.Trim(),
                SortOrder = 1
            });
        }

        if (dto.ActionType.HasValue)
        {
            db.WorkflowActions.Add(new WorkflowAction
            {
                WorkflowId = wf.Id,
                ActionType = dto.ActionType.Value,
                ConfigJson = string.IsNullOrWhiteSpace(dto.ActionConfigJson) ? "{}" : dto.ActionConfigJson,
                SortOrder = 1
            });
        }

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("WorkflowSaved", nameof(Workflow), wf.Id.ToString(), new { wf.Name, wf.TriggerType }, ct);
        dto.Id = wf.Id;
        return Result<WorkflowDto>.Success(dto);
    }

    public async Task<Result> ToggleWorkflowAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        var wf = await db.Workflows.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (wf is null) return Result.Failure("Workflow not found.");
        wf.IsActive = isActive;
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeleteWorkflowAsync(Guid id, CancellationToken ct = default)
    {
        var wf = await db.Workflows.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (wf is null) return Result.Failure("Workflow not found.");
        db.Workflows.Remove(wf);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<List<WorkflowExecution>> GetExecutionsAsync(int take = 50, CancellationToken ct = default) =>
        db.WorkflowExecutions.AsNoTracking()
            .Include(e => e.Workflow)
            .OrderByDescending(e => e.ExecutedAt)
            .Take(take)
            .ToListAsync(ct);

    public async Task ExecuteForRecordAsync(WorkflowTriggerType trigger, Guid moduleId, DynamicRecord record, CancellationToken ct = default)
    {
        var active = await db.Workflows
            .Include(w => w.Rules)
            .Include(w => w.Actions)
            .Where(w => w.IsActive && w.TriggerType == trigger && (w.DynamicModuleId == null || w.DynamicModuleId == moduleId))
            .ToListAsync(ct);

        if (active.Count == 0) return;

        var valLookup = record.Values.ToDictionary(v => v.FieldName, v => v.TextValue ?? v.LongTextValue ?? string.Empty, StringComparer.OrdinalIgnoreCase);
        valLookup["status"] = valLookup.GetValueOrDefault("status") ?? record.Status ?? string.Empty;

        foreach (var wf in active)
        {
            if (!EvaluateRules(wf.Rules, valLookup))
            {
                db.WorkflowExecutions.Add(new WorkflowExecution
                {
                    WorkflowId = wf.Id,
                    TargetRecordId = record.Id,
                    Status = WorkflowExecutionStatus.Skipped,
                    Details = "Condition rules did not match."
                });
                continue;
            }

            try
            {
                var notes = new List<string>();
                foreach (var action in wf.Actions.OrderBy(a => a.SortOrder))
                {
                    Dictionary<string, string?> cfg;
                    try { cfg = JsonSerializer.Deserialize<Dictionary<string, string?>>(action.ConfigJson) ?? []; }
                    catch { cfg = []; }

                    switch (action.ActionType)
                    {
                        case WorkflowActionType.CreateNotification:
                            var msg = (cfg.GetValueOrDefault("message") ?? $"Workflow '{wf.Name}' triggered for {record.DisplayTitle}")
                                .Replace("{title}", record.DisplayTitle)
                                .Replace("{number}", record.RecordNumber);
                            await notifications.NotifyAdminsAsync(wf.Name, msg, "Success", null, ct);
                            notes.Add("Admin notification created.");
                            break;

                        case WorkflowActionType.SendEmail:
                            var to = cfg.GetValueOrDefault("to");
                            if (!string.IsNullOrWhiteSpace(to))
                            {
                                var sent = await emailService.SendAsync(to, cfg.GetValueOrDefault("subject") ?? wf.Name,
                                    $"<p>Record <strong>{System.Net.WebUtility.HtmlEncode(record.DisplayTitle)}</strong> ({record.RecordNumber}) triggered workflow <em>{System.Net.WebUtility.HtmlEncode(wf.Name)}</em>.</p>", ct);
                                notes.Add(sent ? $"Email sent to {to}." : $"Email queued/skipped (SMTP unconfigured) for {to}.");
                            }
                            break;

                        case WorkflowActionType.UpdateField:
                            notes.Add("Field rule logged.");
                            break;

                        default:
                            notes.Add($"{action.ActionType} recorded.");
                            break;
                    }
                }

                db.WorkflowExecutions.Add(new WorkflowExecution
                {
                    WorkflowId = wf.Id,
                    TargetRecordId = record.Id,
                    Status = WorkflowExecutionStatus.Succeeded,
                    Details = string.Join(" ", notes)
                });
            }
            catch (Exception ex)
            {
                db.WorkflowExecutions.Add(new WorkflowExecution
                {
                    WorkflowId = wf.Id,
                    TargetRecordId = record.Id,
                    Status = WorkflowExecutionStatus.Failed,
                    Details = ex.Message
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public static bool EvaluateRules(IEnumerable<WorkflowRule> rules, IDictionary<string, string> values)
    {
        foreach (var rule in rules)
        {
            values.TryGetValue(rule.FieldName, out var actual);
            actual ??= string.Empty;
            var expected = rule.CompareValue ?? string.Empty;

            var match = rule.Operator.ToLowerInvariant() switch
            {
                "equals" => actual.Equals(expected, StringComparison.OrdinalIgnoreCase),
                "notequals" => !actual.Equals(expected, StringComparison.OrdinalIgnoreCase),
                "contains" => actual.Contains(expected, StringComparison.OrdinalIgnoreCase),
                "isempty" => string.IsNullOrWhiteSpace(actual),
                "isnotempty" => !string.IsNullOrWhiteSpace(actual),
                "greaterthan" => decimal.TryParse(actual, out var a1) && decimal.TryParse(expected, out var b1) && a1 > b1,
                "lessthan" => decimal.TryParse(actual, out var a2) && decimal.TryParse(expected, out var b2) && a2 < b2,
                _ => false
            };

            if (!match) return false;
        }
        return true;
    }
}

public sealed class ReportService(IApplicationDbContext db, IExcelExportService excel) : IReportService
{
    public async Task<List<ReportDefinitionDto>> GetReportsAsync(CancellationToken ct = default)
    {
        var reps = await db.ReportDefinitions.AsNoTracking().OrderByDescending(r => r.CreatedAt).ToListAsync(ct);
        var modIds = reps.Select(r => r.DynamicModuleId).Distinct().ToList();
        var mods = await db.DynamicModules.AsNoTracking().Where(m => modIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct);

        return reps.Select(r =>
        {
            mods.TryGetValue(r.DynamicModuleId, out var m);
            return new ReportDefinitionDto
            {
                Id = r.Id,
                Name = r.Name,
                Description = r.Description,
                DynamicModuleId = r.DynamicModuleId,
                ModuleName = m?.PluralName,
                ModuleSlug = m?.Slug,
                GroupByFieldName = r.GroupByFieldName,
                MetricFieldName = r.MetricFieldName,
                AggregateType = r.AggregateType,
                ChartType = r.ChartType,
                ShowOnDashboard = r.ShowOnDashboard
            };
        }).ToList();
    }

    public async Task<Result<ReportDefinitionDto>> SaveReportAsync(ReportDefinitionDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return Result<ReportDefinitionDto>.Failure("Report name is required.");
        var entity = dto.Id == Guid.Empty ? new ReportDefinition() : await db.ReportDefinitions.FirstOrDefaultAsync(r => r.Id == dto.Id, ct);
        if (entity is null) return Result<ReportDefinitionDto>.Failure("Report not found.");
        entity.Name = dto.Name.Trim();
        entity.Description = dto.Description?.Trim();
        entity.DynamicModuleId = dto.DynamicModuleId;
        entity.GroupByFieldName = dto.GroupByFieldName?.Trim();
        entity.MetricFieldName = dto.MetricFieldName?.Trim();
        entity.AggregateType = dto.AggregateType;
        entity.ChartType = dto.ChartType;
        entity.ShowOnDashboard = dto.ShowOnDashboard;
        if (dto.Id == Guid.Empty) db.ReportDefinitions.Add(entity);
        await db.SaveChangesAsync(ct);
        dto.Id = entity.Id;
        return Result<ReportDefinitionDto>.Success(dto);
    }

    public async Task<Result> DeleteReportAsync(Guid id, CancellationToken ct = default)
    {
        var r = await db.ReportDefinitions.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (r is null) return Result.Failure("Report not found.");
        db.ReportDefinitions.Remove(r);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<ReportResultDto>> RunReportAsync(Guid reportId, DateTimeOffset? from = null, DateTimeOffset? to = null, CancellationToken ct = default)
    {
        var rep = await db.ReportDefinitions.AsNoTracking().FirstOrDefaultAsync(r => r.Id == reportId, ct);
        if (rep is null) return Result<ReportResultDto>.Failure("Report not found.");

        var module = await db.DynamicModules.AsNoTracking().FirstOrDefaultAsync(m => m.Id == rep.DynamicModuleId, ct);
        if (module is null) return Result<ReportResultDto>.Failure("Target module not found.");

        var query = db.DynamicRecords.AsNoTracking().Include(r => r.Values).Where(r => r.DynamicModuleId == module.Id);
        if (from.HasValue) query = query.Where(r => r.CreatedAt >= from.Value);
        if (to.HasValue) query = query.Where(r => r.CreatedAt <= to.Value);

        var records = await query.ToListAsync(ct);
        var groups = records.GroupBy(r =>
        {
            if (string.IsNullOrWhiteSpace(rep.GroupByFieldName)) return "All Records";
            var val = r.Values.FirstOrDefault(v => v.FieldName.Equals(rep.GroupByFieldName, StringComparison.OrdinalIgnoreCase))?.TextValue;
            return string.IsNullOrWhiteSpace(val) ? "(Unspecified)" : val;
        });

        var points = new List<ChartPointDto>();
        foreach (var g in groups.OrderByDescending(x => x.Count()))
        {
            decimal metric;
            if (rep.AggregateType == ReportAggregateType.Count || string.IsNullOrWhiteSpace(rep.MetricFieldName))
            {
                metric = g.Count();
            }
            else
            {
                var nums = g.Select(r => r.Values.FirstOrDefault(v => v.FieldName.Equals(rep.MetricFieldName, StringComparison.OrdinalIgnoreCase))?.DecimalValue)
                    .Where(d => d.HasValue)
                    .Select(d => d!.Value)
                    .ToList();
                metric = nums.Count == 0 ? 0 : rep.AggregateType switch
                {
                    ReportAggregateType.Sum => nums.Sum(),
                    ReportAggregateType.Average => Math.Round(nums.Average(), 2),
                    ReportAggregateType.Min => nums.Min(),
                    ReportAggregateType.Max => nums.Max(),
                    _ => g.Count()
                };
            }
            points.Add(new ChartPointDto(g.Key, metric));
        }

        return Result<ReportResultDto>.Success(new ReportResultDto
        {
            Definition = new ReportDefinitionDto
            {
                Id = rep.Id,
                Name = rep.Name,
                Description = rep.Description,
                DynamicModuleId = rep.DynamicModuleId,
                ModuleName = module.PluralName,
                ModuleSlug = module.Slug,
                GroupByFieldName = rep.GroupByFieldName,
                MetricFieldName = rep.MetricFieldName,
                AggregateType = rep.AggregateType,
                ChartType = rep.ChartType,
                ShowOnDashboard = rep.ShowOnDashboard
            },
            TotalValue = points.Sum(p => p.Value),
            RecordCount = records.Count,
            Points = points
        });
    }

    public async Task<Result<byte[]>> ExportReportCsvAsync(Guid reportId, CancellationToken ct = default)
    {
        var run = await RunReportAsync(reportId, ct: ct);
        if (!run.Succeeded || run.Value is null) return Result<byte[]>.Failure(run.Error ?? "Failed to run report.");

        var headers = new[] { run.Value.Definition.GroupByFieldName ?? "Group", run.Value.Definition.AggregateType.ToString() };
        var rows = run.Value.Points.Select(p => (IReadOnlyList<string?>)[p.Label, p.Value.ToString("0.##")]);
        return Result<byte[]>.Success(CsvSafeHelper.BuildCsvBytes(headers, rows));
    }

    public async Task<Result<byte[]>> ExportReportExcelAsync(Guid reportId, CancellationToken ct = default)
    {
        var run = await RunReportAsync(reportId, ct: ct);
        if (!run.Succeeded || run.Value is null) return Result<byte[]>.Failure(run.Error ?? "Failed to run report.");

        var headers = new[] { run.Value.Definition.GroupByFieldName ?? "Group", run.Value.Definition.AggregateType.ToString() };
        var rows = run.Value.Points.Select(p => (IReadOnlyList<string?>)[p.Label, p.Value.ToString("0.##")]);
        return Result<byte[]>.Success(excel.BuildWorkbook(run.Value.Definition.Name, headers, rows));
    }
}
