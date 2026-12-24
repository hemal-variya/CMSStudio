using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Entities.CRM;
using CMSStudio.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Infrastructure.Services;

public sealed class DynamicModuleService(
    IApplicationDbContext db,
    IPermissionService permissions,
    IAuditService audit) : IDynamicModuleService
{
    public async Task<List<DynamicModuleListItemDto>> GetModulesAsync(bool publishedOnly = false, CancellationToken ct = default)
    {
        var query = db.DynamicModules.AsNoTracking();
        if (publishedOnly)
            query = query.Where(m => m.IsPublished && m.IsEnabled);

        return await query
            .OrderBy(m => m.NavigationGroup)
            .ThenBy(m => m.SortOrder)
            .ThenBy(m => m.DisplayName)
            .Select(m => new DynamicModuleListItemDto
            {
                Id = m.Id,
                Name = m.Name,
                DisplayName = m.DisplayName,
                PluralName = m.PluralName,
                Slug = m.Slug,
                Description = m.Description,
                Icon = m.Icon,
                NavigationGroup = m.NavigationGroup,
                SortOrder = m.SortOrder,
                IsPublished = m.IsPublished,
                IsEnabled = m.IsEnabled,
                FieldCount = m.Fields.Count(f => !f.IsDeleted),
                RecordCount = m.Records.Count(r => !r.IsDeleted),
                CreatedAt = m.CreatedAt,
                PublishedAt = m.PublishedAt
            })
            .ToListAsync(ct);
    }

    public async Task<List<DynamicModuleListItemDto>> GetSidebarModulesForUserAsync(string userId, CancellationToken ct = default)
    {
        var modules = await GetModulesAsync(publishedOnly: true, ct);
        var visible = new List<DynamicModuleListItemDto>();
        foreach (var mod in modules)
        {
            if (await permissions.CanAccessModuleAsync(userId, mod.Id, "view", ct))
                visible.Add(mod);
        }
        return visible;
    }

    public async Task<DynamicModuleDetailDto?> GetModuleByIdAsync(Guid id, CancellationToken ct = default)
    {
        var module = await db.DynamicModules
            .AsNoTracking()
            .Include(m => m.Fields.Where(f => !f.IsDeleted).OrderBy(f => f.SortOrder))
                .ThenInclude(f => f.Options.OrderBy(o => o.SortOrder))
            .Include(m => m.SourceRelationships.Where(r => !r.IsDeleted))
                .ThenInclude(r => r.TargetModule)
            .Include(m => m.TargetRelationships.Where(r => !r.IsDeleted))
                .ThenInclude(r => r.SourceModule)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        return module is null ? null : await MapDetailAsync(module, ct);
    }

    public async Task<DynamicModuleDetailDto?> GetModuleBySlugAsync(string slug, CancellationToken ct = default)
    {
        var clean = SlugHelper.GenerateSlug(slug);
        var module = await db.DynamicModules
            .AsNoTracking()
            .Include(m => m.Fields.Where(f => !f.IsDeleted).OrderBy(f => f.SortOrder))
                .ThenInclude(f => f.Options.OrderBy(o => o.SortOrder))
            .Include(m => m.SourceRelationships.Where(r => !r.IsDeleted))
                .ThenInclude(r => r.TargetModule)
            .Include(m => m.TargetRelationships.Where(r => !r.IsDeleted))
                .ThenInclude(r => r.SourceModule)
            .FirstOrDefaultAsync(m => m.Slug == clean, ct);

        return module is null ? null : await MapDetailAsync(module, ct);
    }

    public async Task<Result<DynamicModuleDetailDto>> SaveModuleAsync(DynamicModuleSaveRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return Result<DynamicModuleDetailDto>.Failure("Module name is required.");

        var slug = SlugHelper.GenerateSlug(string.IsNullOrWhiteSpace(request.Slug) ? request.PluralName : request.Slug);
        if (string.IsNullOrWhiteSpace(slug))
            return Result<DynamicModuleDetailDto>.Failure("A valid module slug is required.");

        var duplicateSlug = await db.DynamicModules.AnyAsync(m => m.Slug == slug && m.Id != request.Id, ct);
        if (duplicateSlug)
            return Result<DynamicModuleDetailDto>.Failure($"A module with slug '{slug}' already exists.");

        DynamicModule module;
        var isNew = !request.Id.HasValue || request.Id == Guid.Empty;
        if (isNew)
        {
            module = new DynamicModule
            {
                Name = request.Name.Trim(),
                DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? request.Name.Trim() : request.DisplayName.Trim(),
                PluralName = string.IsNullOrWhiteSpace(request.PluralName) ? request.Name.Trim() + "s" : request.PluralName.Trim(),
                Slug = slug,
                Description = request.Description?.Trim(),
                Icon = string.IsNullOrWhiteSpace(request.Icon) ? "bi-grid" : request.Icon.Trim(),
                NavigationGroup = string.IsNullOrWhiteSpace(request.NavigationGroup) ? "CRM Modules" : request.NavigationGroup.Trim(),
                SortOrder = request.SortOrder,
                IsEnabled = request.IsEnabled,
                DefaultPageSize = Math.Clamp(request.DefaultPageSize, 5, 200),
                DefaultSortField = request.DefaultSortField?.Trim(),
                DefaultSortDirection = request.DefaultSortDirection == "asc" ? "asc" : "desc",
                AutoNumberPrefix = string.IsNullOrWhiteSpace(request.AutoNumberPrefix)
                    ? slug[..Math.Min(3, slug.Length)].ToUpperInvariant() + "-"
                    : request.AutoNumberPrefix.Trim().ToUpperInvariant()
            };
            db.DynamicModules.Add(module);
        }
        else
        {
            module = await db.DynamicModules.FirstOrDefaultAsync(m => m.Id == request.Id!.Value, ct)
                ?? null!;
            if (module is null)
                return Result<DynamicModuleDetailDto>.Failure("Module not found.");

            module.Name = request.Name.Trim();
            module.DisplayName = request.DisplayName.Trim();
            module.PluralName = request.PluralName.Trim();
            module.Slug = slug;
            module.Description = request.Description?.Trim();
            module.Icon = string.IsNullOrWhiteSpace(request.Icon) ? "bi-grid" : request.Icon.Trim();
            module.NavigationGroup = string.IsNullOrWhiteSpace(request.NavigationGroup) ? "CRM Modules" : request.NavigationGroup.Trim();
            module.SortOrder = request.SortOrder;
            module.IsEnabled = request.IsEnabled;
            module.DefaultPageSize = Math.Clamp(request.DefaultPageSize, 5, 200);
            module.DefaultSortField = request.DefaultSortField?.Trim();
            module.DefaultSortDirection = request.DefaultSortDirection == "asc" ? "asc" : "desc";
            module.AutoNumberPrefix = request.AutoNumberPrefix?.Trim().ToUpperInvariant();
        }

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(isNew ? "ModuleCreated" : "ModuleUpdated", nameof(DynamicModule), module.Id.ToString(), new { module.DisplayName, module.Slug }, ct);
        if (isNew)
            await audit.LogActivityAsync("CRM", $"Created module '{module.PluralName}'", module.Icon, $"/Admin/Modules/Edit/{module.Id}", ct);

        var detail = await GetModuleByIdAsync(module.Id, ct);
        return Result<DynamicModuleDetailDto>.Success(detail!);
    }

    public async Task<Result<DynamicFieldDto>> SaveFieldAsync(DynamicFieldSaveRequest request, CancellationToken ct = default)
    {
        var module = await db.DynamicModules.FirstOrDefaultAsync(m => m.Id == request.DynamicModuleId, ct);
        if (module is null)
            return Result<DynamicFieldDto>.Failure("Module not found.");

        var safeName = SlugHelper.ToSafeFieldName(string.IsNullOrWhiteSpace(request.Name) ? request.Label : request.Name);
        if (!SlugHelper.IsSafeIdentifier(safeName))
            return Result<DynamicFieldDto>.Failure("Field name must start with a letter and contain only letters, digits, or underscores.");

        var duplicate = await db.DynamicFields.AnyAsync(
            f => f.DynamicModuleId == request.DynamicModuleId && f.Name == safeName && f.Id != request.Id, ct);
        if (duplicate)
            return Result<DynamicFieldDto>.Failure($"A field named '{safeName}' already exists in this module.");

        if (request.FieldType is DynamicFieldType.Lookup or DynamicFieldType.Relation && !request.TargetModuleId.HasValue)
            return Result<DynamicFieldDto>.Failure("Lookup and Relationship fields must specify a target module.");

        DynamicField field;
        var isNew = !request.Id.HasValue || request.Id == Guid.Empty;
        if (isNew)
        {
            var maxOrder = await db.DynamicFields
                .Where(f => f.DynamicModuleId == request.DynamicModuleId)
                .Select(f => (int?)f.SortOrder)
                .MaxAsync(ct) ?? 0;

            field = new DynamicField
            {
                DynamicModuleId = request.DynamicModuleId,
                SortOrder = request.SortOrder > 0 ? request.SortOrder : maxOrder + 10,
                GridOrder = request.GridOrder > 0 ? request.GridOrder : maxOrder + 10
            };
            db.DynamicFields.Add(field);
        }
        else
        {
            field = await db.DynamicFields
                .Include(f => f.Options)
                .FirstOrDefaultAsync(f => f.Id == request.Id!.Value, ct) ?? null!;
            if (field is null)
                return Result<DynamicFieldDto>.Failure("Field not found.");
        }

        field.Name = safeName;
        field.Label = string.IsNullOrWhiteSpace(request.Label) ? safeName : request.Label.Trim();
        field.FieldType = request.FieldType;
        field.SectionName = string.IsNullOrWhiteSpace(request.SectionName) ? "General" : request.SectionName.Trim();
        field.TabName = string.IsNullOrWhiteSpace(request.TabName) ? "Details" : request.TabName.Trim();
        field.ColumnSpan = Math.Clamp(request.ColumnSpan, 2, 12);
        field.IsRequired = request.IsRequired;
        field.IsUnique = request.IsUnique;
        field.IsReadOnly = request.IsReadOnly;
        field.IsVisible = request.IsVisible;
        field.IsSearchable = request.IsSearchable;
        field.IsFilterable = request.IsFilterable;
        field.ShowInGrid = request.ShowInGrid;
        field.ShowInExport = request.ShowInExport;
        field.IsPrimaryTitle = request.IsPrimaryTitle;
        field.DefaultValue = request.DefaultValue?.Trim();
        field.Placeholder = request.Placeholder?.Trim();
        field.HelpText = request.HelpText?.Trim();
        field.MinValue = request.MinValue;
        field.MaxValue = request.MaxValue;
        field.MaxLength = request.MaxLength;
        field.RegexPattern = request.RegexPattern?.Trim();
        field.ValidationMessage = request.ValidationMessage?.Trim();
        field.FormulaExpression = request.FormulaExpression?.Trim();
        field.AutoNumberPrefix = request.AutoNumberPrefix?.Trim();
        field.ConditionalVisibilityJson = request.ConditionalVisibilityJson?.Trim();
        field.TargetModuleId = request.TargetModuleId;
        field.TargetDisplayField = request.TargetDisplayField?.Trim();
        if (request.SortOrder > 0) field.SortOrder = request.SortOrder;
        if (request.GridOrder > 0) field.GridOrder = request.GridOrder;

        // If marked primary title, clear flag from sibling fields
        if (field.IsPrimaryTitle)
        {
            var others = await db.DynamicFields
                .Where(f => f.DynamicModuleId == module.Id && f.Id != field.Id && f.IsPrimaryTitle)
                .ToListAsync(ct);
            foreach (var o in others) o.IsPrimaryTitle = false;
        }

        // Sync options for dropdown / radio / multi-select / checkbox
        var optionList = request.Options.Where(o => !string.IsNullOrWhiteSpace(o.Label)).ToList();
        if (optionList.Count == 0 && !string.IsNullOrWhiteSpace(request.OptionsCsv))
        {
            optionList = request.OptionsCsv
                .Split([',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select((opt, idx) => new DynamicFieldOptionDto
                {
                    Label = opt,
                    Value = opt,
                    SortOrder = (idx + 1) * 10
                })
                .ToList();
        }

        if (request.FieldType is DynamicFieldType.Dropdown or DynamicFieldType.MultiSelect or DynamicFieldType.Radio or DynamicFieldType.Checkbox)
        {
            if (field.Options.Count > 0)
                db.DynamicFieldOptions.RemoveRange(field.Options);

            for (var i = 0; i < optionList.Count; i++)
            {
                var opt = optionList[i];
                db.DynamicFieldOptions.Add(new DynamicFieldOption
                {
                    DynamicFieldId = field.Id,
                    Label = opt.Label.Trim(),
                    Value = string.IsNullOrWhiteSpace(opt.Value) ? opt.Label.Trim() : opt.Value.Trim(),
                    Color = opt.Color,
                    IsDefault = opt.IsDefault,
                    SortOrder = (i + 1) * 10
                });
            }
        }

        // Auto-register relationship metadata for Lookup/Relation fields
        if (isNew && field.FieldType is DynamicFieldType.Lookup or DynamicFieldType.Relation && field.TargetModuleId.HasValue)
        {
            var existsRel = await db.DynamicModuleRelationships.AnyAsync(
                r => r.SourceModuleId == module.Id && r.TargetModuleId == field.TargetModuleId.Value && r.SourceFieldId == field.Id, ct);
            if (!existsRel)
            {
                db.DynamicModuleRelationships.Add(new DynamicModuleRelationship
                {
                    Name = field.Label,
                    SourceModuleId = module.Id,
                    TargetModuleId = field.TargetModuleId.Value,
                    SourceFieldId = field.Id,
                    RelationshipType = RelationshipType.OneToMany,
                    InverseLabel = module.PluralName
                });
            }
        }

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(isNew ? "FieldCreated" : "FieldUpdated", nameof(DynamicField), field.Id.ToString(), new { Module = module.Slug, field.Name, Type = field.FieldType.ToString() }, ct);

        return Result<DynamicFieldDto>.Success(MapField(field, null));
    }

    public async Task<Result> DeleteFieldAsync(Guid fieldId, CancellationToken ct = default)
    {
        var field = await db.DynamicFields.FirstOrDefaultAsync(f => f.Id == fieldId, ct);
        if (field is null)
            return Result.Failure("Field not found.");

        db.DynamicFields.Remove(field);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("FieldDeleted", nameof(DynamicField), fieldId.ToString(), new { field.Name }, ct);
        return Result.Success();
    }

    public async Task<Result> ReorderFieldsAsync(Guid moduleId, IReadOnlyList<Guid> orderedFieldIds, CancellationToken ct = default)
    {
        var fields = await db.DynamicFields.Where(f => f.DynamicModuleId == moduleId).ToListAsync(ct);
        for (var i = 0; i < orderedFieldIds.Count; i++)
        {
            var f = fields.FirstOrDefault(x => x.Id == orderedFieldIds[i]);
            if (f is not null)
            {
                f.SortOrder = (i + 1) * 10;
                f.GridOrder = (i + 1) * 10;
            }
        }
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> PublishModuleAsync(Guid moduleId, CancellationToken ct = default)
    {
        var module = await db.DynamicModules
            .Include(m => m.Fields.Where(f => !f.IsDeleted))
            .FirstOrDefaultAsync(m => m.Id == moduleId, ct);

        if (module is null)
            return Result.Failure("Module not found.");
        if (!module.Fields.Any())
            return Result.Failure("Add at least one field before publishing this module.");

        if (!module.Fields.Any(f => f.IsPrimaryTitle))
        {
            var candidate = module.Fields.OrderBy(f => f.SortOrder).FirstOrDefault(f =>
                f.FieldType is DynamicFieldType.Text or DynamicFieldType.Email or DynamicFieldType.AutoNumber)
                ?? module.Fields.OrderBy(f => f.SortOrder).First();
            candidate.IsPrimaryTitle = true;
        }

        module.IsPublished = true;
        module.IsEnabled = true;
        module.PublishedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("ModulePublished", nameof(DynamicModule), module.Id.ToString(), new { module.DisplayName, module.Slug }, ct);
        await audit.LogActivityAsync("CRM", $"Published module '{module.PluralName}' to sidebar", module.Icon, $"/Admin/Data/{module.Slug}", ct);
        return Result.Success();
    }

    public async Task<Result> UnpublishModuleAsync(Guid moduleId, CancellationToken ct = default)
    {
        var module = await db.DynamicModules.FirstOrDefaultAsync(m => m.Id == moduleId, ct);
        if (module is null)
            return Result.Failure("Module not found.");

        module.IsPublished = false;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("ModuleUnpublished", nameof(DynamicModule), module.Id.ToString(), new { module.Slug }, ct);
        return Result.Success();
    }

    public async Task<Result> DeleteModuleAsync(Guid moduleId, CancellationToken ct = default)
    {
        var module = await db.DynamicModules.FirstOrDefaultAsync(m => m.Id == moduleId, ct);
        if (module is null)
            return Result.Failure("Module not found.");

        var hasRecords = await db.DynamicRecords.AnyAsync(r => r.DynamicModuleId == moduleId, ct);
        if (hasRecords)
            return Result.Failure("Cannot delete a module that contains records. Deactivate or remove its records first.");

        module.IsDeleted = true;
        module.DeletedAt = DateTimeOffset.UtcNow;
        module.IsPublished = false;
        module.IsEnabled = false;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("ModuleDeleted", nameof(DynamicModule), moduleId.ToString(), new { module.Slug }, ct);
        return Result.Success();
    }

    public async Task<Result<DynamicRelationshipDto>> AddRelationshipAsync(
        Guid sourceModuleId, Guid targetModuleId, string name, RelationshipType type, string? inverseLabel, CancellationToken ct = default)
    {
        var source = await db.DynamicModules.FirstOrDefaultAsync(m => m.Id == sourceModuleId, ct);
        var target = await db.DynamicModules.FirstOrDefaultAsync(m => m.Id == targetModuleId, ct);
        if (source is null || target is null)
            return Result<DynamicRelationshipDto>.Failure("Source or target module not found.");

        var rel = new DynamicModuleRelationship
        {
            SourceModuleId = sourceModuleId,
            TargetModuleId = targetModuleId,
            Name = string.IsNullOrWhiteSpace(name) ? target.DisplayName : name.Trim(),
            RelationshipType = type,
            InverseLabel = string.IsNullOrWhiteSpace(inverseLabel) ? source.PluralName : inverseLabel.Trim()
        };
        db.DynamicModuleRelationships.Add(rel);
        await db.SaveChangesAsync(ct);

        return Result<DynamicRelationshipDto>.Success(new DynamicRelationshipDto
        {
            Id = rel.Id,
            Name = rel.Name,
            SourceModuleId = source.Id,
            SourceModuleName = source.PluralName,
            SourceModuleSlug = source.Slug,
            TargetModuleId = target.Id,
            TargetModuleName = target.PluralName,
            TargetModuleSlug = target.Slug,
            RelationshipType = rel.RelationshipType,
            InverseLabel = rel.InverseLabel
        });
    }

    public async Task<Result> DeleteRelationshipAsync(Guid relationshipId, CancellationToken ct = default)
    {
        var rel = await db.DynamicModuleRelationships.FirstOrDefaultAsync(r => r.Id == relationshipId, ct);
        if (rel is null) return Result.Failure("Relationship not found.");
        db.DynamicModuleRelationships.Remove(rel);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<DynamicModuleDetailDto> MapDetailAsync(DynamicModule module, CancellationToken ct)
    {
        var targetIds = module.Fields.Where(f => f.TargetModuleId.HasValue).Select(f => f.TargetModuleId!.Value).Distinct().ToList();
        var targetNames = targetIds.Count > 0
            ? await db.DynamicModules.AsNoTracking().Where(m => targetIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.PluralName, ct)
            : new Dictionary<Guid, string>();

        var recordCount = await db.DynamicRecords.AsNoTracking().CountAsync(r => r.DynamicModuleId == module.Id, ct);

        var rels = module.SourceRelationships.Select(r => new DynamicRelationshipDto
        {
            Id = r.Id,
            Name = r.Name,
            SourceModuleId = module.Id,
            SourceModuleName = module.PluralName,
            SourceModuleSlug = module.Slug,
            TargetModuleId = r.TargetModuleId,
            TargetModuleName = r.TargetModule?.PluralName ?? "",
            TargetModuleSlug = r.TargetModule?.Slug ?? "",
            SourceFieldId = r.SourceFieldId,
            RelationshipType = r.RelationshipType,
            InverseLabel = r.InverseLabel
        }).ToList();

        rels.AddRange(module.TargetRelationships.Select(r => new DynamicRelationshipDto
        {
            Id = r.Id,
            Name = r.InverseLabel ?? r.Name,
            SourceModuleId = r.SourceModuleId,
            SourceModuleName = r.SourceModule?.PluralName ?? "",
            SourceModuleSlug = r.SourceModule?.Slug ?? "",
            TargetModuleId = module.Id,
            TargetModuleName = module.PluralName,
            TargetModuleSlug = module.Slug,
            SourceFieldId = r.SourceFieldId,
            RelationshipType = r.RelationshipType,
            InverseLabel = r.Name
        }));

        return new DynamicModuleDetailDto
        {
            Id = module.Id,
            Name = module.Name,
            DisplayName = module.DisplayName,
            PluralName = module.PluralName,
            Slug = module.Slug,
            Description = module.Description,
            Icon = module.Icon,
            NavigationGroup = module.NavigationGroup,
            SortOrder = module.SortOrder,
            IsPublished = module.IsPublished,
            IsEnabled = module.IsEnabled,
            DefaultPageSize = module.DefaultPageSize,
            DefaultSortField = module.DefaultSortField,
            DefaultSortDirection = module.DefaultSortDirection,
            AutoNumberPrefix = module.AutoNumberPrefix,
            FieldCount = module.Fields.Count,
            RecordCount = recordCount,
            CreatedAt = module.CreatedAt,
            PublishedAt = module.PublishedAt,
            Fields = module.Fields.OrderBy(f => f.SortOrder).Select(f =>
                MapField(f, f.TargetModuleId.HasValue && targetNames.TryGetValue(f.TargetModuleId.Value, out var nm) ? nm : null)).ToList(),
            Relationships = rels
        };
    }

    private static DynamicFieldDto MapField(DynamicField f, string? targetModuleName) => new()
    {
        Id = f.Id,
        DynamicModuleId = f.DynamicModuleId,
        Name = f.Name,
        Label = f.Label,
        FieldType = f.FieldType,
        SectionName = f.SectionName,
        TabName = f.TabName,
        ColumnSpan = f.ColumnSpan,
        IsRequired = f.IsRequired,
        IsUnique = f.IsUnique,
        IsReadOnly = f.IsReadOnly,
        IsVisible = f.IsVisible,
        IsSearchable = f.IsSearchable,
        IsFilterable = f.IsFilterable,
        ShowInGrid = f.ShowInGrid,
        ShowInExport = f.ShowInExport,
        IsPrimaryTitle = f.IsPrimaryTitle,
        DefaultValue = f.DefaultValue,
        Placeholder = f.Placeholder,
        HelpText = f.HelpText,
        MinValue = f.MinValue,
        MaxValue = f.MaxValue,
        MaxLength = f.MaxLength,
        RegexPattern = f.RegexPattern,
        ValidationMessage = f.ValidationMessage,
        FormulaExpression = f.FormulaExpression,
        AutoNumberPrefix = f.AutoNumberPrefix,
        ConditionalVisibilityJson = f.ConditionalVisibilityJson,
        TargetModuleId = f.TargetModuleId,
        TargetModuleName = targetModuleName,
        TargetDisplayField = f.TargetDisplayField,
        SortOrder = f.SortOrder,
        GridOrder = f.GridOrder,
        Options = f.Options.OrderBy(o => o.SortOrder).Select(o => new DynamicFieldOptionDto
        {
            Id = o.Id,
            Label = o.Label,
            Value = o.Value,
            Color = o.Color,
            IsDefault = o.IsDefault,
            SortOrder = o.SortOrder
        }).ToList()
    };
}
