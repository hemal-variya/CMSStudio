using System.Text.Json;
using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Entities.CRM;
using CMSStudio.Domain.Entities.Platform;
using CMSStudio.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Infrastructure.Services;

public sealed class TemplateService(
    IApplicationDbContext db,
    IDynamicModuleService modules,
    IReportService reports,
    IWorkflowService workflows,
    ICurrentUserService currentUser,
    IAuditService audit) : ITemplateService
{
    private static readonly JsonSerializerOptions PrettyJson = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<List<TemplateListItemDto>> GetTemplatesAsync(string? search = null, string? category = null, CancellationToken ct = default)
    {
        var query = db.TemplatePackages.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t => t.Name.Contains(term) || t.Description.Contains(term) || t.Code.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(t => t.Category == category);

        var items = await query.OrderByDescending(t => t.IsInstalled).ThenBy(t => t.Category).ThenBy(t => t.Name).ToListAsync(ct);
        return items.Select(MapListItem).ToList();
    }

    public async Task<TemplateDetailDto?> GetTemplateByIdAsync(Guid id, CancellationToken ct = default)
    {
        var t = await db.TemplatePackages.AsNoTracking()
            .Include(x => x.InstalledItems)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return null;

        var parsed = TemplateManifestValidator.ParseAndValidate(t.ManifestJson);
        var manifest = parsed.Succeeded ? parsed.Value! : new TemplateManifestDto { Name = t.Name, Code = t.Code, Description = t.Description };

        return new TemplateDetailDto
        {
            Id = t.Id,
            Code = t.Code,
            Name = t.Name,
            Version = t.Version,
            SchemaVersion = t.SchemaVersion,
            MinPlatformVersion = t.MinPlatformVersion,
            Category = t.Category,
            Description = t.Description,
            Icon = t.Icon,
            Author = t.Author,
            IsSystem = t.IsSystem,
            IsInstalled = t.IsInstalled,
            InstalledAt = t.InstalledAt,
            ManifestJson = t.ManifestJson,
            Manifest = manifest,
            ModuleCount = manifest.Modules.Count,
            FieldCount = manifest.Modules.Sum(m => m.Fields.Count),
            ReportCount = manifest.Reports.Count,
            WorkflowCount = manifest.Workflows.Count,
            InstalledItemSummaries = t.InstalledItems.OrderBy(i => i.ItemType).Select(i => $"{i.ItemType}: {i.ItemKey}").ToList()
        };
    }

    public async Task<Result<TemplateDetailDto>> ImportTemplateAsync(string manifestJson, bool isSystem = false, CancellationToken ct = default)
    {
        var parsed = TemplateManifestValidator.ParseAndValidate(manifestJson);
        if (!parsed.Succeeded)
            return Result<TemplateDetailDto>.Failure(parsed.Errors);

        var manifest = parsed.Value!;
        var code = SlugHelper.GenerateSlug(manifest.Code);
        if (await db.TemplatePackages.AnyAsync(t => t.Code == code, ct))
            return Result<TemplateDetailDto>.Failure($"A template with code '{code}' already exists.");

        var normalizedJson = JsonSerializer.Serialize(manifest, PrettyJson);
        var pkg = new TemplatePackage
        {
            Code = code,
            Name = manifest.Name.Trim(),
            Version = manifest.Version.Trim(),
            SchemaVersion = manifest.SchemaVersion.Trim(),
            MinPlatformVersion = manifest.MinPlatformVersion,
            Category = string.IsNullOrWhiteSpace(manifest.Category) ? "Business" : manifest.Category.Trim(),
            Description = manifest.Description?.Trim() ?? string.Empty,
            Icon = string.IsNullOrWhiteSpace(manifest.Icon) ? "bi-box-seam" : manifest.Icon.Trim(),
            Author = string.IsNullOrWhiteSpace(manifest.Author) ? "Community" : manifest.Author.Trim(),
            ManifestJson = normalizedJson,
            IsSystem = isSystem
        };

        db.TemplatePackages.Add(pkg);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("TemplateImported", nameof(TemplatePackage), pkg.Id.ToString(), new { pkg.Code, pkg.Version }, ct);
        return Result<TemplateDetailDto>.Success((await GetTemplateByIdAsync(pkg.Id, ct))!);
    }

    public async Task<Result<TemplateDetailDto>> DuplicateTemplateAsync(Guid id, CancellationToken ct = default)
    {
        var orig = await db.TemplatePackages.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct);
        if (orig is null) return Result<TemplateDetailDto>.Failure("Template not found.");

        var parsed = TemplateManifestValidator.ParseAndValidate(orig.ManifestJson);
        if (!parsed.Succeeded) return Result<TemplateDetailDto>.Failure(parsed.Errors);

        var copy = parsed.Value!;
        var suffix = Guid.NewGuid().ToString("N")[..4];
        copy.Code = $"{copy.Code}-copy-{suffix}";
        copy.Name = $"{copy.Name} (Copy)";
        foreach (var m in copy.Modules)
            m.Slug = $"{m.Slug}-{suffix}";
        foreach (var r in copy.Relationships)
        {
            r.SourceModuleSlug = $"{r.SourceModuleSlug}-{suffix}";
            r.TargetModuleSlug = $"{r.TargetModuleSlug}-{suffix}";
        }
        foreach (var rep in copy.Reports)
            rep.ModuleSlug = $"{rep.ModuleSlug}-{suffix}";
        foreach (var wf in copy.Workflows)
            wf.ModuleSlug = $"{wf.ModuleSlug}-{suffix}";

        return await ImportTemplateAsync(JsonSerializer.Serialize(copy, PrettyJson), isSystem: false, ct);
    }

    public async Task<Result> InstallTemplateAsync(Guid id, CancellationToken ct = default)
    {
        var pkg = await db.TemplatePackages.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (pkg is null) return Result.Failure("Template not found.");
        if (pkg.IsInstalled) return Result.Failure($"Template '{pkg.Name}' is already installed.");

        var parsed = TemplateManifestValidator.ParseAndValidate(pkg.ManifestJson);
        if (!parsed.Succeeded) return Result.Failure(parsed.Errors);
        var manifest = parsed.Value!;

        // Check slug conflicts before starting mutation
        foreach (var modDef in manifest.Modules)
        {
            var slug = SlugHelper.GenerateSlug(string.IsNullOrWhiteSpace(modDef.Slug) ? modDef.PluralName : modDef.Slug);
            if (await db.DynamicModules.AnyAsync(m => m.Slug == slug, ct))
                return Result.Failure($"Installation aborted: module slug '{slug}' already exists.");
        }

        var useTx = db is DbContext ctx && ctx.Database.IsRelational();
        await using var tx = useTx ? await ((DbContext)db).Database.BeginTransactionAsync(ct) : null;
        var createdModules = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var trackedItems = new List<TemplateInstallationItem>();

        try
        {
            // Pass 1: Create modules & non-lookup fields
            foreach (var modDef in manifest.Modules)
            {
                var slug = SlugHelper.GenerateSlug(string.IsNullOrWhiteSpace(modDef.Slug) ? modDef.PluralName : modDef.Slug);
                var saved = await modules.SaveModuleAsync(new DynamicModuleSaveRequest
                {
                    Name = modDef.Name,
                    DisplayName = string.IsNullOrWhiteSpace(modDef.DisplayName) ? modDef.Name : modDef.DisplayName,
                    PluralName = string.IsNullOrWhiteSpace(modDef.PluralName) ? modDef.Name + "s" : modDef.PluralName,
                    Slug = slug,
                    Description = modDef.Description,
                    Icon = modDef.Icon,
                    NavigationGroup = string.IsNullOrWhiteSpace(modDef.NavigationGroup) ? manifest.Name : modDef.NavigationGroup,
                    AutoNumberPrefix = modDef.AutoNumberPrefix
                }, ct);

                if (!saved.Succeeded)
                    throw new InvalidOperationException(string.Join(" ", saved.Errors));

                createdModules[slug] = saved.Value!.Id;
                trackedItems.Add(new TemplateInstallationItem { TemplatePackageId = pkg.Id, ItemType = "Module", ItemId = saved.Value.Id, ItemKey = slug });
            }

            // Pass 2: Add all fields (now all target modules exist for Lookup/Relation!)
            foreach (var modDef in manifest.Modules)
            {
                var slug = SlugHelper.GenerateSlug(string.IsNullOrWhiteSpace(modDef.Slug) ? modDef.PluralName : modDef.Slug);
                var modId = createdModules[slug];
                var sort = 10;

                foreach (var f in modDef.Fields)
                {
                    var fType = Enum.Parse<DynamicFieldType>(f.FieldType, true);
                    Guid? targetModId = null;
                    if (fType is DynamicFieldType.Lookup or DynamicFieldType.Relation && !string.IsNullOrWhiteSpace(f.TargetModuleSlug))
                    {
                        var tSlug = SlugHelper.GenerateSlug(f.TargetModuleSlug);
                        if (createdModules.TryGetValue(tSlug, out var localId))
                            targetModId = localId;
                        else
                        {
                            var existing = await db.DynamicModules.AsNoTracking().FirstOrDefaultAsync(m => m.Slug == tSlug, ct);
                            targetModId = existing?.Id;
                        }
                        if (!targetModId.HasValue)
                            throw new InvalidOperationException($"Field '{f.Name}' references missing module '{f.TargetModuleSlug}'.");
                    }

                    var fRes = await modules.SaveFieldAsync(new DynamicFieldSaveRequest
                    {
                        DynamicModuleId = modId,
                        Name = f.Name,
                        Label = f.Label,
                        FieldType = fType,
                        IsRequired = f.IsRequired,
                        IsUnique = f.IsUnique,
                        IsReadOnly = f.IsReadOnly,
                        IsPrimaryTitle = f.IsPrimaryTitle,
                        IsFilterable = f.IsFilterable,
                        ShowInGrid = f.ShowInGrid,
                        ColumnSpan = f.ColumnSpan > 0 ? f.ColumnSpan : 6,
                        DefaultValue = f.DefaultValue,
                        OptionsCsv = f.OptionsCsv,
                        FormulaExpression = f.FormulaExpression,
                        AutoNumberPrefix = f.AutoNumberPrefix,
                        TargetModuleId = targetModId,
                        SortOrder = sort
                    }, ct);

                    if (!fRes.Succeeded)
                        throw new InvalidOperationException(string.Join(" ", fRes.Errors));
                    sort += 10;
                }

                var pub = await modules.PublishModuleAsync(modId, ct);
                if (!pub.Succeeded)
                    throw new InvalidOperationException(pub.Error ?? $"Failed publishing '{slug}'.");
            }

            // Pass 3: Explicit relationships
            foreach (var rel in manifest.Relationships)
            {
                var srcSlug = SlugHelper.GenerateSlug(rel.SourceModuleSlug);
                var tgtSlug = SlugHelper.GenerateSlug(rel.TargetModuleSlug);
                if (createdModules.TryGetValue(srcSlug, out var srcId) && createdModules.TryGetValue(tgtSlug, out var tgtId))
                {
                    var relRes = await modules.AddRelationshipAsync(srcId, tgtId, rel.Name, Enum.Parse<RelationshipType>(rel.RelationshipType, true), rel.InverseLabel, ct);
                    if (relRes.Succeeded)
                        trackedItems.Add(new TemplateInstallationItem { TemplatePackageId = pkg.Id, ItemType = "Relationship", ItemId = relRes.Value!.Id, ItemKey = rel.Name });
                }
            }

            // Pass 4: Reports
            foreach (var rep in manifest.Reports)
            {
                var mSlug = SlugHelper.GenerateSlug(rep.ModuleSlug);
                if (createdModules.TryGetValue(mSlug, out var modId))
                {
                    var repRes = await reports.SaveReportAsync(new ReportDefinitionDto
                    {
                        Name = rep.Name,
                        Description = rep.Description,
                        DynamicModuleId = modId,
                        GroupByFieldName = rep.GroupByFieldName,
                        MetricFieldName = rep.MetricFieldName,
                        AggregateType = Enum.Parse<ReportAggregateType>(rep.AggregateType, true),
                        ChartType = Enum.Parse<ReportChartType>(rep.ChartType, true)
                    }, ct);
                    if (repRes.Succeeded)
                        trackedItems.Add(new TemplateInstallationItem { TemplatePackageId = pkg.Id, ItemType = "Report", ItemId = repRes.Value!.Id, ItemKey = rep.Name });
                }
            }

            // Pass 5: Workflows
            foreach (var wf in manifest.Workflows)
            {
                var mSlug = SlugHelper.GenerateSlug(wf.ModuleSlug);
                if (createdModules.TryGetValue(mSlug, out var modId))
                {
                    var wfRes = await workflows.SaveWorkflowAsync(new WorkflowDto
                    {
                        Name = wf.Name,
                        Description = wf.Description,
                        DynamicModuleId = modId,
                        TriggerType = Enum.Parse<WorkflowTriggerType>(wf.TriggerType, true),
                        IsActive = true,
                        ConditionField = wf.ConditionField,
                        ConditionOperator = wf.ConditionOperator,
                        ConditionValue = wf.ConditionValue,
                        ActionType = Enum.Parse<WorkflowActionType>(wf.ActionType, true),
                        ActionConfigJson = wf.ActionConfigJson
                    }, ct);
                    if (wfRes.Succeeded)
                        trackedItems.Add(new TemplateInstallationItem { TemplatePackageId = pkg.Id, ItemType = "Workflow", ItemId = wfRes.Value!.Id, ItemKey = wf.Name });
                }
            }

            db.TemplateInstallationItems.AddRange(trackedItems);
            pkg.IsInstalled = true;
            pkg.InstalledAt = DateTimeOffset.UtcNow;
            pkg.InstalledBy = currentUser.UserName ?? currentUser.Email ?? "system";
            await db.SaveChangesAsync(ct);

            if (tx is not null) await tx.CommitAsync(ct);

            await audit.LogAsync("TemplateInstalled", nameof(TemplatePackage), pkg.Id.ToString(), new { pkg.Code, pkg.Version, ItemCount = trackedItems.Count }, ct);
            await audit.LogActivityAsync("Templates", $"Installed template '{pkg.Name}' ({createdModules.Count} module(s))", pkg.Icon, $"/Admin/Templates/Details/{pkg.Id}", ct);
            return Result.Success();
        }
        catch (Exception ex)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return Result.Failure($"Template installation failed and was rolled back: {ex.Message}");
        }
    }

    public async Task<Result> UninstallTemplateAsync(Guid id, CancellationToken ct = default)
    {
        var pkg = await db.TemplatePackages.Include(t => t.InstalledItems).FirstOrDefaultAsync(t => t.Id == id, ct);
        if (pkg is null) return Result.Failure("Template not found.");
        if (!pkg.IsInstalled) return Result.Failure("Template is not currently installed.");

        // Block uninstall if any created module contains records
        var modItems = pkg.InstalledItems.Where(i => i.ItemType == "Module").ToList();
        foreach (var mi in modItems)
        {
            if (await db.DynamicRecords.AnyAsync(r => r.DynamicModuleId == mi.ItemId, ct))
                return Result.Failure($"Cannot uninstall '{pkg.Name}' because module '{mi.ItemKey}' still contains records. Delete those records first.");
        }

        foreach (var wi in pkg.InstalledItems.Where(i => i.ItemType == "Workflow"))
            await workflows.DeleteWorkflowAsync(wi.ItemId, ct);

        foreach (var ri in pkg.InstalledItems.Where(i => i.ItemType == "Report"))
            await reports.DeleteReportAsync(ri.ItemId, ct);

        foreach (var rel in pkg.InstalledItems.Where(i => i.ItemType == "Relationship"))
            await modules.DeleteRelationshipAsync(rel.ItemId, ct);

        foreach (var mi in modItems)
            await modules.DeleteModuleAsync(mi.ItemId, ct);

        db.TemplateInstallationItems.RemoveRange(pkg.InstalledItems);
        pkg.IsInstalled = false;
        pkg.InstalledAt = null;
        pkg.InstalledBy = null;
        await db.SaveChangesAsync(ct);

        await audit.LogAsync("TemplateUninstalled", nameof(TemplatePackage), pkg.Id.ToString(), new { pkg.Code }, ct);
        return Result.Success();
    }

    public async Task<Result<string>> ExportTemplateJsonAsync(Guid id, CancellationToken ct = default)
    {
        var pkg = await db.TemplatePackages.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct);
        return pkg is null ? Result<string>.Failure("Template not found.") : Result<string>.Success(pkg.ManifestJson);
    }

    public async Task<Result> DeleteTemplateAsync(Guid id, CancellationToken ct = default)
    {
        var pkg = await db.TemplatePackages.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (pkg is null) return Result.Failure("Template not found.");
        if (pkg.IsInstalled) return Result.Failure("Uninstall this template before deleting it from the gallery.");
        if (pkg.IsSystem) return Result.Failure("Built-in gallery templates cannot be deleted.");

        db.TemplatePackages.Remove(pkg);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static TemplateListItemDto MapListItem(TemplatePackage t)
    {
        var parsed = TemplateManifestValidator.ParseAndValidate(t.ManifestJson);
        var m = parsed.Succeeded ? parsed.Value! : new TemplateManifestDto();
        return new TemplateListItemDto
        {
            Id = t.Id,
            Code = t.Code,
            Name = t.Name,
            Version = t.Version,
            Category = t.Category,
            Description = t.Description,
            Icon = t.Icon,
            Author = t.Author,
            IsSystem = t.IsSystem,
            IsInstalled = t.IsInstalled,
            InstalledAt = t.InstalledAt,
            ModuleCount = m.Modules.Count,
            FieldCount = m.Modules.Sum(x => x.Fields.Count),
            ReportCount = m.Reports.Count,
            WorkflowCount = m.Workflows.Count
        };
    }
}
