using System.Text.Json;
using CMSStudio.Application.DTOs;
using CMSStudio.Domain.Enums;

namespace CMSStudio.Application.Common;

public static class TemplateManifestValidator
{
    public const int MaxManifestBytes = 512 * 1024; // 512 KB limit against malicious payloads
    private static readonly HashSet<string> SupportedSchemaVersions = ["1.0"];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static Result<TemplateManifestDto> ParseAndValidate(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return Result<TemplateManifestDto>.Failure("Template manifest JSON cannot be empty.");

        if (System.Text.Encoding.UTF8.GetByteCount(rawJson) > MaxManifestBytes)
            return Result<TemplateManifestDto>.Failure("Template manifest exceeds maximum allowed size of 512 KB.");

        TemplateManifestDto? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<TemplateManifestDto>(rawJson, JsonOptions);
        }
        catch (Exception ex)
        {
            return Result<TemplateManifestDto>.Failure($"Invalid template JSON: {ex.Message}");
        }

        if (manifest is null)
            return Result<TemplateManifestDto>.Failure("Template manifest could not be deserialized.");

        var errors = Validate(manifest);
        return errors.Count > 0
            ? Result<TemplateManifestDto>.Failure(errors)
            : Result<TemplateManifestDto>.Success(manifest);
    }

    public static List<string> Validate(TemplateManifestDto manifest)
    {
        var errors = new List<string>();

        if (!SupportedSchemaVersions.Contains(manifest.SchemaVersion?.Trim() ?? string.Empty))
            errors.Add($"Unsupported schemaVersion '{manifest.SchemaVersion}'. Supported versions: {string.Join(", ", SupportedSchemaVersions)}.");

        if (string.IsNullOrWhiteSpace(manifest.Code) || string.IsNullOrWhiteSpace(SlugHelper.GenerateSlug(manifest.Code)))
            errors.Add("Template code is required and must produce a valid slug.");

        if (string.IsNullOrWhiteSpace(manifest.Name))
            errors.Add("Template name is required.");

        if (string.IsNullOrWhiteSpace(manifest.Version) || !Version.TryParse(manifest.Version.Trim().TrimStart('v', 'V'), out _))
            errors.Add($"Template version '{manifest.Version}' must be a valid semantic version (e.g. 1.0.0).");

        if (manifest.Modules.Count == 0)
            errors.Add("Template must define at least one module.");

        if (manifest.Modules.Count > 25)
            errors.Add("Template cannot define more than 25 modules.");

        var moduleSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in manifest.Modules)
        {
            var slug = SlugHelper.GenerateSlug(string.IsNullOrWhiteSpace(mod.Slug) ? mod.PluralName : mod.Slug);
            if (string.IsNullOrWhiteSpace(mod.Name) || string.IsNullOrWhiteSpace(slug))
            {
                errors.Add("Every module must have a valid name and slug.");
                continue;
            }
            if (!moduleSlugs.Add(slug))
                errors.Add($"Duplicate module slug '{slug}' in template manifest.");

            if (mod.Fields.Count == 0)
                errors.Add($"Module '{mod.Name}' must define at least one field.");

            var fieldNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in mod.Fields)
            {
                var safeName = SlugHelper.ToSafeFieldName(string.IsNullOrWhiteSpace(f.Name) ? f.Label : f.Name);
                if (!SlugHelper.IsSafeIdentifier(safeName))
                    errors.Add($"Module '{mod.Name}': invalid field name '{f.Name}'.");
                else if (!fieldNames.Add(safeName))
                    errors.Add($"Module '{mod.Name}': duplicate field name '{safeName}'.");

                if (!Enum.TryParse<DynamicFieldType>(f.FieldType, true, out var parsedType))
                    errors.Add($"Module '{mod.Name}', field '{f.Name}': unknown fieldType '{f.FieldType}'.");
                else if (parsedType is DynamicFieldType.Lookup or DynamicFieldType.Relation && string.IsNullOrWhiteSpace(f.TargetModuleSlug))
                    errors.Add($"Module '{mod.Name}', field '{f.Name}': Lookup/Relation fields must specify targetModuleSlug.");
            }
        }

        // Validate intra-manifest relationship & report & workflow references
        foreach (var rel in manifest.Relationships)
        {
            if (string.IsNullOrWhiteSpace(rel.SourceModuleSlug) || string.IsNullOrWhiteSpace(rel.TargetModuleSlug))
                errors.Add($"Relationship '{rel.Name}' must specify source and target module slugs.");
            if (!Enum.TryParse<RelationshipType>(rel.RelationshipType, true, out _))
                errors.Add($"Relationship '{rel.Name}': unknown relationshipType '{rel.RelationshipType}'.");
        }

        foreach (var rep in manifest.Reports)
        {
            if (!Enum.TryParse<ReportAggregateType>(rep.AggregateType, true, out _))
                errors.Add($"Report '{rep.Name}': unknown aggregateType '{rep.AggregateType}'.");
            if (!Enum.TryParse<ReportChartType>(rep.ChartType, true, out _))
                errors.Add($"Report '{rep.Name}': unknown chartType '{rep.ChartType}'.");
        }

        foreach (var wf in manifest.Workflows)
        {
            if (!Enum.TryParse<WorkflowTriggerType>(wf.TriggerType, true, out _))
                errors.Add($"Workflow '{wf.Name}': unknown triggerType '{wf.TriggerType}'.");
            if (!Enum.TryParse<WorkflowActionType>(wf.ActionType, true, out _))
                errors.Add($"Workflow '{wf.Name}': unknown actionType '{wf.ActionType}'.");
        }

        return errors;
    }
}
