using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Entities.CRM;
using CMSStudio.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Infrastructure.Services;

public sealed class DynamicRecordService(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IPermissionService permissions,
    IAuditService audit,
    IWorkflowService workflows,
    IExcelExportService excel) : IDynamicRecordService
{
    public async Task<PagedResult<DynamicRecordDto>> GetRecordsAsync(
        string moduleSlug,
        QueryOptions options,
        string? currentUserId = null,
        CancellationToken ct = default)
    {
        var module = await GetModuleEntityAsync(moduleSlug, ct);
        if (module is null)
            return new PagedResult<DynamicRecordDto>();

        var query = db.DynamicRecords
            .AsNoTracking()
            .Where(r => r.DynamicModuleId == module.Id);

        if (!string.IsNullOrEmpty(currentUserId))
        {
            var scope = await permissions.GetRecordScopeAsync(currentUserId, module.Id, ct);
            if (scope == RecordAccessScope.None)
                return new PagedResult<DynamicRecordDto> { Page = options.NormalizedPage, PageSize = options.NormalizedPageSize };
            if (scope == RecordAccessScope.Own)
                query = query.Where(r => r.OwnerId == currentUserId);
        }

        // Search across record number, display title, and searchable field values
        if (!string.IsNullOrWhiteSpace(options.Search))
        {
            var term = options.Search.Trim();
            var searchableFieldIds = module.Fields.Where(f => f.IsSearchable).Select(f => f.Id).ToList();
            query = query.Where(r =>
                r.RecordNumber.Contains(term) ||
                r.DisplayTitle.Contains(term) ||
                (r.Status != null && r.Status.Contains(term)) ||
                r.Values.Any(v => searchableFieldIds.Contains(v.DynamicFieldId) &&
                    ((v.TextValue != null && v.TextValue.Contains(term)) ||
                     (v.LongTextValue != null && v.LongTextValue.Contains(term)))));
        }

        // Advanced field filters (parameterized via LINQ)
        foreach (var filter in options.Filters)
        {
            if (string.IsNullOrWhiteSpace(filter.Value))
                continue;

            var val = filter.Value.Trim();
            if (filter.Key.Equals("status", StringComparison.OrdinalIgnoreCase) && module.Fields.All(f => !f.Name.Equals("status", StringComparison.OrdinalIgnoreCase)))
            {
                query = query.Where(r => r.Status == val);
                continue;
            }

            var field = module.Fields.FirstOrDefault(f => f.Name.Equals(filter.Key, StringComparison.OrdinalIgnoreCase));
            if (field is null)
                continue;

            if (field.FieldType is DynamicFieldType.Boolean or DynamicFieldType.Checkbox)
            {
                if (bool.TryParse(val, out var boolVal))
                    query = query.Where(r => r.Values.Any(v => v.DynamicFieldId == field.Id && v.BoolValue == boolVal));
            }
            else if (field.FieldType is DynamicFieldType.Lookup or DynamicFieldType.Relation && Guid.TryParse(val, out var relId))
            {
                query = query.Where(r => r.Values.Any(v => v.DynamicFieldId == field.Id && v.RelatedRecordId == relId));
            }
            else if (field.FieldType is DynamicFieldType.Dropdown or DynamicFieldType.Radio)
            {
                query = query.Where(r => r.Values.Any(v => v.DynamicFieldId == field.Id && v.TextValue == val));
            }
            else
            {
                query = query.Where(r => r.Values.Any(v => v.DynamicFieldId == field.Id &&
                    ((v.TextValue != null && v.TextValue.Contains(val)) || (v.LongTextValue != null && v.LongTextValue.Contains(val)))));
            }
        }

        var total = await query.CountAsync(ct);

        // Safe allow-listed sorting
        var asc = string.Equals(options.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        query = (options.SortBy?.ToLowerInvariant()) switch
        {
            "recordnumber" => asc ? query.OrderBy(r => r.RecordNumber) : query.OrderByDescending(r => r.RecordNumber),
            "displaytitle" or "title" => asc ? query.OrderBy(r => r.DisplayTitle) : query.OrderByDescending(r => r.DisplayTitle),
            "status" => asc ? query.OrderBy(r => r.Status) : query.OrderByDescending(r => r.Status),
            "updatedat" => asc ? query.OrderBy(r => r.UpdatedAt) : query.OrderByDescending(r => r.UpdatedAt),
            _ => asc ? query.OrderBy(r => r.CreatedAt) : query.OrderByDescending(r => r.CreatedAt)
        };

        var page = options.NormalizedPage;
        var pageSize = options.NormalizedPageSize;

        var records = await query
            .Include(r => r.Values)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var lookupTitles = await ResolveLookupTitlesAsync(records, module.Fields, ct);
        var items = records.Select(r => MapRecord(r, module, lookupTitles)).ToList();

        return new PagedResult<DynamicRecordDto>
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<DynamicRecordDto?> GetRecordByIdAsync(string moduleSlug, Guid recordId, CancellationToken ct = default)
    {
        var module = await GetModuleEntityAsync(moduleSlug, ct);
        if (module is null)
            return null;

        var record = await db.DynamicRecords
            .AsNoTracking()
            .Include(r => r.Values)
            .Include(r => r.Attachments.Where(a => !a.IsDeleted).OrderByDescending(a => a.CreatedAt))
            .Include(r => r.History.OrderByDescending(h => h.PerformedAt).Take(30))
            .FirstOrDefaultAsync(r => r.Id == recordId && r.DynamicModuleId == module.Id, ct);

        if (record is null)
            return null;

        var lookupTitles = await ResolveLookupTitlesAsync([record], module.Fields, ct);
        var dto = MapRecord(record, module, lookupTitles);

        dto.Attachments = record.Attachments.Select(a => new DynamicRecordAttachmentDto(
            a.Id, a.MediaFileId, a.FileName, a.PublicUrl, a.ContentType, a.SizeBytes, a.Description, a.CreatedAt)).ToList();

        dto.History = record.History.Select(h => new DynamicRecordHistoryDto(
            h.Id, h.Action, h.ChangesJson, h.PerformedBy, h.PerformedAt)).ToList();

        // Load inverse related records (e.g., Projects referencing this Customer)
        var incomingRels = await db.DynamicModuleRelationships
            .AsNoTracking()
            .Include(r => r.SourceModule)
            .Where(r => r.TargetModuleId == module.Id && r.SourceFieldId.HasValue)
            .ToListAsync(ct);

        foreach (var rel in incomingRels)
        {
            var relFieldId = rel.SourceFieldId!.Value;
            var related = await db.DynamicRecords
                .AsNoTracking()
                .Where(r => r.DynamicModuleId == rel.SourceModuleId &&
                            r.Values.Any(v => v.DynamicFieldId == relFieldId && v.RelatedRecordId == record.Id))
                .OrderByDescending(r => r.CreatedAt)
                .Take(20)
                .ToListAsync(ct);

            if (related.Count > 0)
            {
                dto.RelatedGroups.Add(new RelatedRecordsGroupDto
                {
                    ModuleName = rel.SourceModule.PluralName,
                    ModuleSlug = rel.SourceModule.Slug,
                    ModuleIcon = rel.SourceModule.Icon,
                    RelationshipName = rel.InverseLabel ?? rel.Name,
                    Records = related.Select(r => new DynamicRecordDto
                    {
                        Id = r.Id,
                        DynamicModuleId = r.DynamicModuleId,
                        ModuleSlug = rel.SourceModule.Slug,
                        RecordNumber = r.RecordNumber,
                        DisplayTitle = r.DisplayTitle,
                        Status = r.Status,
                        CreatedAt = r.CreatedAt
                    }).ToList()
                });
            }
        }

        return dto;
    }

    public async Task<Result<DynamicRecordDto>> CreateRecordAsync(
        string moduleSlug,
        IDictionary<string, string?> values,
        string? ownerId = null,
        CancellationToken ct = default)
    {
        var module = await GetModuleEntityAsync(moduleSlug, ct, trackModule: true);
        if (module is null)
            return Result<DynamicRecordDto>.Failure($"Module '{moduleSlug}' not found.");

        var validationErrors = await ValidateValuesAsync(module, values, existingRecordId: null, ct);
        if (validationErrors.Count > 0)
            return Result<DynamicRecordDto>.Failure(validationErrors);

        module.AutoNumberSequence++;
        var prefix = string.IsNullOrWhiteSpace(module.AutoNumberPrefix) ? "REC-" : module.AutoNumberPrefix;
        var recordNumber = $"{prefix}{module.AutoNumberSequence:D4}";

        var record = new DynamicRecord
        {
            DynamicModuleId = module.Id,
            RecordNumber = recordNumber,
            OwnerId = ownerId ?? currentUser.UserId,
            OwnerName = currentUser.UserName ?? currentUser.Email ?? "system"
        };

        var numericVars = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var preparedValues = new List<DynamicRecordValue>();

        foreach (var field in module.Fields.OrderBy(f => f.SortOrder))
        {
            values.TryGetValue(field.Name, out var raw);
            if (field.FieldType == DynamicFieldType.AutoNumber)
            {
                var fPrefix = string.IsNullOrWhiteSpace(field.AutoNumberPrefix) ? prefix : field.AutoNumberPrefix;
                raw = $"{fPrefix}{module.AutoNumberSequence:D4}";
            }
            else if (string.IsNullOrWhiteSpace(raw) && !string.IsNullOrWhiteSpace(field.DefaultValue))
            {
                raw = field.DefaultValue;
            }
            else if (field.FieldType == DynamicFieldType.Formula)
            {
                var calc = FormulaEvaluator.Evaluate(field.FormulaExpression, numericVars);
                raw = calc?.ToString(CultureInfo.InvariantCulture);
            }

            var valEntity = BuildValueEntity(record.Id, field, raw);
            if (valEntity.DecimalValue.HasValue)
                numericVars[field.Name] = valEntity.DecimalValue.Value;
            else if (valEntity.IntValue.HasValue)
                numericVars[field.Name] = valEntity.IntValue.Value;

            preparedValues.Add(valEntity);
        }

        record.DisplayTitle = ComputeDisplayTitle(module, preparedValues, record.RecordNumber);
        record.Status = preparedValues.FirstOrDefault(v => v.FieldName.Equals("status", StringComparison.OrdinalIgnoreCase))?.TextValue;

        db.DynamicRecords.Add(record);
        db.DynamicRecordValues.AddRange(preparedValues);
        db.DynamicRecordHistories.Add(new DynamicRecordHistory
        {
            DynamicRecordId = record.Id,
            Action = "Created",
            ChangesJson = JsonSerializer.Serialize(preparedValues.ToDictionary(v => v.FieldName, FormatStoredValue)),
            PerformedBy = currentUser.UserName ?? currentUser.Email ?? "system"
        });

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("RecordCreated", module.Name, record.Id.ToString(), new { record.RecordNumber, record.DisplayTitle }, ct);
        await audit.LogActivityAsync(module.PluralName, $"Created {module.DisplayName} '{record.DisplayTitle}'", module.Icon, $"/Admin/Data/{module.Slug}/Details/{record.Id}", ct);

        record.Values = preparedValues;
        await workflows.ExecuteForRecordAsync(WorkflowTriggerType.RecordCreated, module.Id, record, ct);

        var created = await GetRecordByIdAsync(module.Slug, record.Id, ct);
        return Result<DynamicRecordDto>.Success(created!);
    }

    public async Task<Result<DynamicRecordDto>> UpdateRecordAsync(
        string moduleSlug,
        Guid recordId,
        IDictionary<string, string?> values,
        CancellationToken ct = default)
    {
        var module = await GetModuleEntityAsync(moduleSlug, ct);
        if (module is null)
            return Result<DynamicRecordDto>.Failure($"Module '{moduleSlug}' not found.");

        var record = await db.DynamicRecords
            .Include(r => r.Values)
            .FirstOrDefaultAsync(r => r.Id == recordId && r.DynamicModuleId == module.Id, ct);
        if (record is null)
            return Result<DynamicRecordDto>.Failure("Record not found.");

        var validationErrors = await ValidateValuesAsync(module, values, record.Id, ct);
        if (validationErrors.Count > 0)
            return Result<DynamicRecordDto>.Failure(validationErrors);

        var oldStatus = record.Status;
        var changes = new Dictionary<string, object>();
        var numericVars = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        foreach (var field in module.Fields.OrderBy(f => f.SortOrder))
        {
            if (field.FieldType == DynamicFieldType.AutoNumber || field.IsReadOnly)
            {
                var existingRo = record.Values.FirstOrDefault(v => v.DynamicFieldId == field.Id);
                if (existingRo?.DecimalValue is decimal d) numericVars[field.Name] = d;
                else if (existingRo?.IntValue is long l) numericVars[field.Name] = l;
                continue;
            }

            string? raw;
            if (field.FieldType == DynamicFieldType.Formula)
            {
                var calc = FormulaEvaluator.Evaluate(field.FormulaExpression, numericVars);
                raw = calc?.ToString(CultureInfo.InvariantCulture);
            }
            else if (!values.TryGetValue(field.Name, out raw))
            {
                // Preserve existing value if omitted from partial update
                var exVal = record.Values.FirstOrDefault(v => v.DynamicFieldId == field.Id);
                if (exVal?.DecimalValue is decimal ed) numericVars[field.Name] = ed;
                else if (exVal?.IntValue is long el) numericVars[field.Name] = el;
                continue;
            }

            var existing = record.Values.FirstOrDefault(v => v.DynamicFieldId == field.Id);
            var oldStr = existing is null ? null : FormatStoredValue(existing);
            var updated = BuildValueEntity(record.Id, field, raw);
            var newStr = FormatStoredValue(updated);

            if (updated.DecimalValue.HasValue) numericVars[field.Name] = updated.DecimalValue.Value;
            else if (updated.IntValue.HasValue) numericVars[field.Name] = updated.IntValue.Value;

            if (!string.Equals(oldStr, newStr, StringComparison.Ordinal))
                changes[field.Label] = new { From = oldStr, To = newStr };

            if (existing is null)
            {
                db.DynamicRecordValues.Add(updated);
                record.Values.Add(updated);
            }
            else
            {
                existing.TextValue = updated.TextValue;
                existing.LongTextValue = updated.LongTextValue;
                existing.IntValue = updated.IntValue;
                existing.DecimalValue = updated.DecimalValue;
                existing.BoolValue = updated.BoolValue;
                existing.DateTimeValue = updated.DateTimeValue;
                existing.RelatedRecordId = updated.RelatedRecordId;
                existing.FileId = updated.FileId;
                existing.JsonValue = updated.JsonValue;
            }
        }

        record.DisplayTitle = ComputeDisplayTitle(module, record.Values, record.RecordNumber);
        record.Status = record.Values.FirstOrDefault(v => v.FieldName.Equals("status", StringComparison.OrdinalIgnoreCase))?.TextValue;

        if (changes.Count > 0)
        {
            db.DynamicRecordHistories.Add(new DynamicRecordHistory
            {
                DynamicRecordId = record.Id,
                Action = "Updated",
                ChangesJson = JsonSerializer.Serialize(changes),
                PerformedBy = currentUser.UserName ?? currentUser.Email ?? "system"
            });
        }

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("RecordUpdated", module.Name, record.Id.ToString(), changes, ct);

        await workflows.ExecuteForRecordAsync(WorkflowTriggerType.RecordUpdated, module.Id, record, ct);
        if (!string.Equals(oldStatus, record.Status, StringComparison.OrdinalIgnoreCase))
            await workflows.ExecuteForRecordAsync(WorkflowTriggerType.StatusChanged, module.Id, record, ct);

        var result = await GetRecordByIdAsync(module.Slug, record.Id, ct);
        return Result<DynamicRecordDto>.Success(result!);
    }

    public async Task<Result> DeleteRecordAsync(string moduleSlug, Guid recordId, CancellationToken ct = default)
    {
        var module = await GetModuleEntityAsync(moduleSlug, ct);
        if (module is null) return Result.Failure("Module not found.");

        var record = await db.DynamicRecords.FirstOrDefaultAsync(r => r.Id == recordId && r.DynamicModuleId == module.Id, ct);
        if (record is null) return Result.Failure("Record not found.");

        db.DynamicRecords.Remove(record);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("RecordDeleted", module.Name, recordId.ToString(), new { record.RecordNumber, record.DisplayTitle }, ct);
        return Result.Success();
    }

    public async Task<Result<int>> BulkDeleteAsync(string moduleSlug, IReadOnlyList<Guid> recordIds, CancellationToken ct = default)
    {
        var module = await GetModuleEntityAsync(moduleSlug, ct);
        if (module is null) return Result<int>.Failure("Module not found.");

        var records = await db.DynamicRecords
            .Where(r => r.DynamicModuleId == module.Id && recordIds.Contains(r.Id))
            .ToListAsync(ct);

        if (records.Count == 0)
            return Result<int>.Success(0);

        db.DynamicRecords.RemoveRange(records);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("RecordsBulkDeleted", module.Name, null, new { Count = records.Count }, ct);
        return Result<int>.Success(records.Count);
    }

    public Task<List<LookupOptionDto>> GetLookupOptionsAsync(Guid targetModuleId, string? search = null, CancellationToken ct = default)
    {
        var query = db.DynamicRecords.AsNoTracking().Where(r => r.DynamicModuleId == targetModuleId);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(r => r.DisplayTitle.Contains(search) || r.RecordNumber.Contains(search));

        return query
            .OrderBy(r => r.DisplayTitle)
            .Take(100)
            .Select(r => new LookupOptionDto(r.Id, r.DisplayTitle, r.RecordNumber))
            .ToListAsync(ct);
    }

    public async Task<byte[]> ExportCsvAsync(string moduleSlug, QueryOptions options, CancellationToken ct = default)
    {
        var module = await GetModuleEntityAsync(moduleSlug, ct);
        if (module is null) return [];

        options.Page = 1;
        options.PageSize = 5000;
        var paged = await GetRecordsAsync(moduleSlug, options, ct: ct);
        var exportFields = module.Fields.Where(f => f.ShowInExport).OrderBy(f => f.GridOrder).ThenBy(f => f.SortOrder).ToList();

        var headers = new List<string> { "Record Number" };
        headers.AddRange(exportFields.Select(f => f.Label));
        headers.Add("Created At");

        var rows = paged.Items.Select(r =>
        {
            var row = new List<string?> { r.RecordNumber };
            foreach (var f in exportFields)
                row.Add(r.DisplayValues.TryGetValue(f.Name, out var dv) ? dv : r.Values.GetValueOrDefault(f.Name));
            row.Add(r.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
            return (IReadOnlyList<string?>)row;
        });

        await audit.LogAsync("RecordsExported", module.Name, null, new { Count = paged.Items.Count }, ct);
        return CsvSafeHelper.BuildCsvBytes(headers, rows);
    }

    public async Task<byte[]> ExportExcelAsync(string moduleSlug, QueryOptions options, CancellationToken ct = default)
    {
        var module = await GetModuleEntityAsync(moduleSlug, ct);
        if (module is null) return [];

        options.Page = 1;
        options.PageSize = 5000;
        var paged = await GetRecordsAsync(moduleSlug, options, ct: ct);
        var exportFields = module.Fields.Where(f => f.ShowInExport).OrderBy(f => f.GridOrder).ThenBy(f => f.SortOrder).ToList();

        var headers = new List<string> { "Record Number" };
        headers.AddRange(exportFields.Select(f => f.Label));
        headers.Add("Created At");

        var rows = paged.Items.Select(r =>
        {
            var row = new List<string?> { r.RecordNumber };
            foreach (var f in exportFields)
                row.Add(r.DisplayValues.TryGetValue(f.Name, out var dv) ? dv : r.Values.GetValueOrDefault(f.Name));
            row.Add(r.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
            return (IReadOnlyList<string?>)row;
        });

        await audit.LogAsync("RecordsExportedExcel", module.Name, null, new { Count = paged.Items.Count }, ct);
        return excel.BuildWorkbook(module.PluralName, headers, rows);
    }

    public async Task<Result<CsvImportResultDto>> ImportCsvAsync(string moduleSlug, Stream csvStream, CancellationToken ct = default)
    {
        var module = await GetModuleEntityAsync(moduleSlug, ct);
        if (module is null)
            return Result<CsvImportResultDto>.Failure("Module not found.");

        using var reader = new StreamReader(csvStream);
        var content = await reader.ReadToEndAsync(ct);
        var rows = CsvSafeHelper.ParseCsv(content);
        if (rows.Count < 2)
            return Result<CsvImportResultDto>.Failure("CSV file must include a header row and at least one data row.");

        var headers = rows[0];
        var result = new CsvImportResultDto { TotalRows = rows.Count - 1 };

        for (var i = 1; i < rows.Count; i++)
        {
            var cols = rows[i];
            var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

            for (var c = 0; c < headers.Length && c < cols.Length; c++)
            {
                var header = headers[c].Trim();
                var field = module.Fields.FirstOrDefault(f =>
                    f.Name.Equals(header, StringComparison.OrdinalIgnoreCase) ||
                    f.Label.Equals(header, StringComparison.OrdinalIgnoreCase));
                if (field is not null)
                    values[field.Name] = cols[c];
            }

            var created = await CreateRecordAsync(moduleSlug, values, ct: ct);
            if (created.Succeeded)
            {
                result.ImportedCount++;
            }
            else
            {
                result.FailedCount++;
                result.Errors.Add($"Row {i + 1}: {string.Join("; ", created.Errors)}");
            }
        }

        await audit.LogAsync("RecordsImported", module.Name, null, new { result.ImportedCount, result.FailedCount }, ct);
        return Result<CsvImportResultDto>.Success(result);
    }

    public async Task<Result<DynamicRecordAttachmentDto>> AddAttachmentAsync(
        string moduleSlug, Guid recordId, Guid mediaFileId, string? description, CancellationToken ct = default)
    {
        var media = await db.MediaFiles.AsNoTracking().FirstOrDefaultAsync(m => m.Id == mediaFileId, ct);
        if (media is null) return Result<DynamicRecordAttachmentDto>.Failure("Media file not found.");

        var att = new DynamicRecordAttachment
        {
            DynamicRecordId = recordId,
            MediaFileId = media.Id,
            FileName = media.OriginalFileName,
            PublicUrl = media.PublicUrl,
            ContentType = media.ContentType,
            SizeBytes = media.SizeBytes,
            Description = description?.Trim()
        };
        db.DynamicRecordAttachments.Add(att);
        await db.SaveChangesAsync(ct);

        return Result<DynamicRecordAttachmentDto>.Success(new DynamicRecordAttachmentDto(
            att.Id, att.MediaFileId, att.FileName, att.PublicUrl, att.ContentType, att.SizeBytes, att.Description, att.CreatedAt));
    }

    public async Task<Result> DeleteAttachmentAsync(Guid attachmentId, CancellationToken ct = default)
    {
        var att = await db.DynamicRecordAttachments.FirstOrDefaultAsync(a => a.Id == attachmentId, ct);
        if (att is null) return Result.Failure("Attachment not found.");
        db.DynamicRecordAttachments.Remove(att);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<List<string>> ValidateValuesAsync(
        DynamicModule module,
        IDictionary<string, string?> values,
        Guid? existingRecordId,
        CancellationToken ct)
    {
        var errors = new List<string>();
        foreach (var field in module.Fields)
        {
            if (field.FieldType is DynamicFieldType.AutoNumber or DynamicFieldType.Formula)
                continue;

            values.TryGetValue(field.Name, out var raw);
            var trimmed = raw?.Trim();

            if (field.IsRequired && string.IsNullOrEmpty(trimmed) && string.IsNullOrEmpty(field.DefaultValue))
            {
                if (!existingRecordId.HasValue || values.ContainsKey(field.Name))
                    errors.Add($"{field.Label} is required.");
                continue;
            }

            if (string.IsNullOrEmpty(trimmed))
                continue;

            if (field.MaxLength.HasValue && trimmed.Length > field.MaxLength.Value)
                errors.Add($"{field.Label} must be at most {field.MaxLength.Value} characters.");

            switch (field.FieldType)
            {
                case DynamicFieldType.Email:
                    if (!Regex.IsMatch(trimmed, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
                        errors.Add($"{field.Label} must be a valid email address.");
                    break;
                case DynamicFieldType.Url:
                    if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
                        errors.Add($"{field.Label} must be a valid http/https URL.");
                    break;
                case DynamicFieldType.Integer:
                    if (!long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intVal))
                        errors.Add($"{field.Label} must be a valid whole number.");
                    else
                    {
                        if (field.MinValue.HasValue && intVal < field.MinValue.Value)
                            errors.Add($"{field.Label} must be at least {field.MinValue.Value}.");
                        if (field.MaxValue.HasValue && intVal > field.MaxValue.Value)
                            errors.Add($"{field.Label} must be at most {field.MaxValue.Value}.");
                    }
                    break;
                case DynamicFieldType.Decimal:
                case DynamicFieldType.Currency:
                    if (!decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out var decVal))
                        errors.Add($"{field.Label} must be a valid number.");
                    else
                    {
                        if (field.MinValue.HasValue && decVal < field.MinValue.Value)
                            errors.Add($"{field.Label} must be at least {field.MinValue.Value}.");
                        if (field.MaxValue.HasValue && decVal > field.MaxValue.Value)
                            errors.Add($"{field.Label} must be at most {field.MaxValue.Value}.");
                    }
                    break;
                case DynamicFieldType.Date:
                case DynamicFieldType.DateTime:
                    if (!DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _))
                        errors.Add($"{field.Label} must be a valid date.");
                    break;
                case DynamicFieldType.Lookup:
                case DynamicFieldType.Relation:
                    if (!Guid.TryParse(trimmed, out var relatedId))
                        errors.Add($"{field.Label} must reference a valid record.");
                    else if (field.TargetModuleId.HasValue)
                    {
                        var exists = await db.DynamicRecords.AnyAsync(r => r.Id == relatedId && r.DynamicModuleId == field.TargetModuleId.Value, ct);
                        if (!exists)
                            errors.Add($"{field.Label} references a record that does not exist.");
                    }
                    break;
            }

            if (!string.IsNullOrWhiteSpace(field.RegexPattern))
            {
                try
                {
                    if (!Regex.IsMatch(trimmed, field.RegexPattern, RegexOptions.None, TimeSpan.FromMilliseconds(200)))
                        errors.Add(field.ValidationMessage ?? $"{field.Label} format is invalid.");
                }
                catch { /* ignore malformed metadata regex */ }
            }

            if (field.IsUnique)
            {
                var dupQuery = db.DynamicRecordValues.Where(v =>
                    v.DynamicFieldId == field.Id && v.TextValue == trimmed &&
                    !v.DynamicRecord.IsDeleted);
                if (existingRecordId.HasValue)
                    dupQuery = dupQuery.Where(v => v.DynamicRecordId != existingRecordId.Value);

                if (await dupQuery.AnyAsync(ct))
                    errors.Add($"{field.Label} must be unique ('{trimmed}' already exists).");
            }
        }
        return errors;
    }

    private static DynamicRecordValue BuildValueEntity(Guid recordId, DynamicField field, string? raw)
    {
        var v = new DynamicRecordValue
        {
            DynamicRecordId = recordId,
            DynamicFieldId = field.Id,
            FieldName = field.Name
        };

        var trimmed = raw?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return v;

        switch (field.FieldType)
        {
            case DynamicFieldType.Integer:
                if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lv))
                {
                    v.IntValue = lv;
                    v.DecimalValue = lv;
                    v.TextValue = lv.ToString(CultureInfo.InvariantCulture);
                }
                break;
            case DynamicFieldType.Decimal:
            case DynamicFieldType.Currency:
            case DynamicFieldType.Formula:
                if (decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out var dv))
                {
                    v.DecimalValue = dv;
                    v.TextValue = dv.ToString("0.##", CultureInfo.InvariantCulture);
                }
                break;
            case DynamicFieldType.Boolean:
            case DynamicFieldType.Checkbox:
                var b = trimmed.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                        trimmed.Equals("on", StringComparison.OrdinalIgnoreCase) ||
                        trimmed.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
                        trimmed == "1";
                v.BoolValue = b;
                v.TextValue = b ? "true" : "false";
                break;
            case DynamicFieldType.Date:
            case DynamicFieldType.DateTime:
                if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt))
                {
                    v.DateTimeValue = dt;
                    v.TextValue = field.FieldType == DynamicFieldType.Date ? dt.ToString("yyyy-MM-dd") : dt.ToString("yyyy-MM-ddTHH:mm");
                }
                break;
            case DynamicFieldType.Lookup:
            case DynamicFieldType.Relation:
                if (Guid.TryParse(trimmed, out var rid))
                {
                    v.RelatedRecordId = rid;
                    v.TextValue = rid.ToString();
                }
                break;
            case DynamicFieldType.Textarea:
            case DynamicFieldType.RichText:
                v.LongTextValue = trimmed;
                v.TextValue = trimmed.Length > 450 ? trimmed[..450] : trimmed;
                break;
            case DynamicFieldType.MultiSelect:
                v.JsonValue = trimmed;
                v.TextValue = trimmed.Length > 450 ? trimmed[..450] : trimmed;
                break;
            default:
                v.TextValue = trimmed.Length > 450 ? trimmed[..450] : trimmed;
                break;
        }

        return v;
    }

    private static string? FormatStoredValue(DynamicRecordValue v)
    {
        if (v.LongTextValue is not null) return v.LongTextValue;
        if (v.TextValue is not null) return v.TextValue;
        if (v.DecimalValue.HasValue) return v.DecimalValue.Value.ToString("0.##", CultureInfo.InvariantCulture);
        if (v.IntValue.HasValue) return v.IntValue.Value.ToString(CultureInfo.InvariantCulture);
        if (v.BoolValue.HasValue) return v.BoolValue.Value ? "true" : "false";
        if (v.DateTimeValue.HasValue) return v.DateTimeValue.Value.ToString("yyyy-MM-dd");
        return v.RelatedRecordId?.ToString();
    }

    private static string ComputeDisplayTitle(DynamicModule module, IEnumerable<DynamicRecordValue> values, string fallback)
    {
        var primary = module.Fields.FirstOrDefault(f => f.IsPrimaryTitle)
            ?? module.Fields.OrderBy(f => f.SortOrder).FirstOrDefault(f => f.FieldType == DynamicFieldType.Text);

        if (primary is not null)
        {
            var val = values.FirstOrDefault(v => v.DynamicFieldId == primary.Id)?.TextValue;
            if (!string.IsNullOrWhiteSpace(val))
                return val.Length > 250 ? val[..250] : val;
        }
        return fallback;
    }

    private async Task<Dictionary<Guid, string>> ResolveLookupTitlesAsync(
        IReadOnlyCollection<DynamicRecord> records,
        ICollection<DynamicField> fields,
        CancellationToken ct)
    {
        var lookupFieldIds = fields
            .Where(f => f.FieldType is DynamicFieldType.Lookup or DynamicFieldType.Relation)
            .Select(f => f.Id)
            .ToHashSet();

        var relatedIds = records
            .SelectMany(r => r.Values)
            .Where(v => lookupFieldIds.Contains(v.DynamicFieldId) && v.RelatedRecordId.HasValue)
            .Select(v => v.RelatedRecordId!.Value)
            .Distinct()
            .ToList();

        if (relatedIds.Count == 0)
            return [];

        return await db.DynamicRecords
            .AsNoTracking()
            .Where(r => relatedIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.DisplayTitle, ct);
    }

    private static DynamicRecordDto MapRecord(DynamicRecord r, DynamicModule module, Dictionary<Guid, string> lookupTitles)
    {
        var dto = new DynamicRecordDto
        {
            Id = r.Id,
            DynamicModuleId = r.DynamicModuleId,
            ModuleSlug = module.Slug,
            RecordNumber = r.RecordNumber,
            DisplayTitle = r.DisplayTitle,
            OwnerId = r.OwnerId,
            OwnerName = r.OwnerName,
            Status = r.Status,
            CreatedAt = r.CreatedAt,
            CreatedBy = r.CreatedBy,
            UpdatedAt = r.UpdatedAt,
            UpdatedBy = r.UpdatedBy
        };

        foreach (var field in module.Fields)
        {
            var val = r.Values.FirstOrDefault(v => v.DynamicFieldId == field.Id);
            var raw = val is null ? null : FormatStoredValue(val);
            dto.Values[field.Name] = raw;

            if (val?.RelatedRecordId is Guid rid && lookupTitles.TryGetValue(rid, out var title))
                dto.DisplayValues[field.Name] = title;
            else if (field.FieldType == DynamicFieldType.Currency && val?.DecimalValue is decimal amt)
                dto.DisplayValues[field.Name] = amt.ToString("C2", CultureInfo.GetCultureInfo("en-US"));
            else if (field.FieldType is DynamicFieldType.Boolean or DynamicFieldType.Checkbox && val?.BoolValue is bool b)
                dto.DisplayValues[field.Name] = b ? "Yes" : "No";
            else
                dto.DisplayValues[field.Name] = raw;
        }

        return dto;
    }

    private Task<DynamicModule?> GetModuleEntityAsync(string slug, CancellationToken ct, bool trackModule = false)
    {
        var clean = SlugHelper.GenerateSlug(slug);
        var query = trackModule ? db.DynamicModules : db.DynamicModules.AsNoTracking();
        return query
            .Include(m => m.Fields.Where(f => !f.IsDeleted).OrderBy(f => f.SortOrder))
                .ThenInclude(f => f.Options.OrderBy(o => o.SortOrder))
            .FirstOrDefaultAsync(m => m.Slug == clean, ct);
    }
}
