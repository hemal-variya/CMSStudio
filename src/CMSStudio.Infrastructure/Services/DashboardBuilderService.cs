using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Entities.Platform;
using CMSStudio.Domain.Enums;
using CMSStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Infrastructure.Services;

public sealed class DashboardBuilderService(
    IApplicationDbContext db,
    IPermissionService permissions,
    UserManager<ApplicationUser> userManager,
    IAuditService audit) : IDashboardBuilderService
{
    public async Task<List<UserDashboardDto>> GetAccessibleDashboardsAsync(string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var all = await db.UserDashboards.AsNoTracking()
            .Include(d => d.Widgets.Where(w => !w.IsDeleted).OrderBy(w => w.SortOrder))
            .OrderByDescending(d => d.IsDefault)
            .ThenBy(d => d.Name)
            .ToListAsync(ct);

        var modIds = all.SelectMany(d => d.Widgets).Where(w => w.DynamicModuleId.HasValue).Select(w => w.DynamicModuleId!.Value).Distinct().ToList();
        var modLookup = modIds.Count > 0
            ? await db.DynamicModules.AsNoTracking().Where(m => modIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct)
            : [];

        return all
            .Where(d => CanView(d, userId, roles, isAdmin))
            .Select(d => Map(d, userId, isAdmin, modLookup))
            .ToList();
    }

    public async Task<UserDashboardDto?> GetDashboardAsync(Guid id, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var d = await db.UserDashboards.AsNoTracking()
            .Include(x => x.Widgets.Where(w => !w.IsDeleted).OrderBy(w => w.SortOrder))
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (d is null || !CanView(d, userId, roles, isAdmin)) return null;

        var modIds = d.Widgets.Where(w => w.DynamicModuleId.HasValue).Select(w => w.DynamicModuleId!.Value).Distinct().ToList();
        var modLookup = modIds.Count > 0
            ? await db.DynamicModules.AsNoTracking().Where(m => modIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct)
            : [];

        return Map(d, userId, isAdmin, modLookup);
    }

    public async Task<Result<UserDashboardDto>> SaveDashboardAsync(UserDashboardDto dto, string userId, string? userName, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            return Result<UserDashboardDto>.Failure("Dashboard name is required.");

        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var isNew = dto.Id == Guid.Empty;
        UserDashboard entity;

        if (isNew)
        {
            entity = new UserDashboard { OwnerId = userId, OwnerName = userName ?? "user" };
            db.UserDashboards.Add(entity);
        }
        else
        {
            entity = await db.UserDashboards.FirstOrDefaultAsync(d => d.Id == dto.Id, ct) ?? null!;
            if (entity is null) return Result<UserDashboardDto>.Failure("Dashboard not found.");
            if (entity.OwnerId != userId && !isAdmin)
                return Result<UserDashboardDto>.Failure("You do not have permission to edit this dashboard.");
        }

        entity.Name = dto.Name.Trim();
        entity.Description = dto.Description?.Trim();
        entity.IsShared = dto.IsShared && (isAdmin || entity.OwnerId == userId);
        entity.SharedRolesCsv = dto.IsShared ? dto.SharedRolesCsv?.Trim() : null;
        entity.DateRangeDays = Math.Clamp(dto.DateRangeDays <= 0 ? 30 : dto.DateRangeDays, 7, 365);
        entity.IsDefault = dto.IsDefault && isAdmin;

        if (entity.IsDefault)
        {
            var others = await db.UserDashboards.Where(d => d.Id != entity.Id && d.IsDefault).ToListAsync(ct);
            foreach (var o in others) o.IsDefault = false;
        }

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(isNew ? "DashboardCreated" : "DashboardUpdated", nameof(UserDashboard), entity.Id.ToString(), new { entity.Name, entity.IsShared }, ct);
        return Result<UserDashboardDto>.Success((await GetDashboardAsync(entity.Id, userId, roles, ct))!);
    }

    public async Task<Result<UserDashboardDto>> DuplicateDashboardAsync(Guid id, string userId, string? userName, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var source = await GetDashboardAsync(id, userId, roles, ct);
        if (source is null) return Result<UserDashboardDto>.Failure("Dashboard not found or inaccessible.");

        var clone = new UserDashboard
        {
            Name = $"{source.Name} (Copy)",
            Description = source.Description,
            OwnerId = userId,
            OwnerName = userName ?? "user",
            IsShared = false,
            DateRangeDays = source.DateRangeDays
        };
        db.UserDashboards.Add(clone);
        await db.SaveChangesAsync(ct);

        foreach (var w in source.Widgets.OrderBy(x => x.SortOrder))
        {
            db.UserDashboardWidgets.Add(new UserDashboardWidget
            {
                UserDashboardId = clone.Id,
                Title = w.Title,
                WidgetKind = w.WidgetKind,
                DataSource = w.DataSource,
                DynamicModuleId = w.DynamicModuleId,
                GroupByFieldName = w.GroupByFieldName,
                MetricFieldName = w.MetricFieldName,
                AggregateType = w.AggregateType,
                ColumnSpan = w.ColumnSpan,
                SortOrder = w.SortOrder,
                ColorHex = w.ColorHex,
                MaxItems = w.MaxItems
            });
        }
        await db.SaveChangesAsync(ct);
        return Result<UserDashboardDto>.Success((await GetDashboardAsync(clone.Id, userId, roles, ct))!);
    }

    public async Task<Result> DeleteDashboardAsync(Guid id, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var entity = await db.UserDashboards.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (entity is null) return Result.Failure("Dashboard not found.");
        if (entity.OwnerId != userId && !isAdmin)
            return Result.Failure("You do not have permission to delete this dashboard.");

        db.UserDashboards.Remove(entity);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<DashboardWidgetItemDto>> SaveWidgetAsync(SaveWidgetRequest request, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var dash = await db.UserDashboards.FirstOrDefaultAsync(d => d.Id == request.UserDashboardId, ct);
        if (dash is null) return Result<DashboardWidgetItemDto>.Failure("Dashboard not found.");
        if (dash.OwnerId != userId && !isAdmin)
            return Result<DashboardWidgetItemDto>.Failure("You do not have permission to modify this dashboard.");

        if (string.IsNullOrWhiteSpace(request.Title))
            return Result<DashboardWidgetItemDto>.Failure("Widget title is required.");

        if (request.DataSource == DashboardDataSource.DynamicModule && request.DynamicModuleId.HasValue)
        {
            if (!await permissions.CanAccessModuleAsync(userId, request.DynamicModuleId.Value, "view", ct))
                return Result<DashboardWidgetItemDto>.Failure("You are not authorized to use this module as a widget data source.");
        }

        UserDashboardWidget widget;
        if (!request.Id.HasValue || request.Id == Guid.Empty)
        {
            var maxSort = await db.UserDashboardWidgets.Where(w => w.UserDashboardId == dash.Id).Select(w => (int?)w.SortOrder).MaxAsync(ct) ?? 0;
            widget = new UserDashboardWidget { UserDashboardId = dash.Id, SortOrder = maxSort + 10 };
            db.UserDashboardWidgets.Add(widget);
        }
        else
        {
            widget = await db.UserDashboardWidgets.FirstOrDefaultAsync(w => w.Id == request.Id.Value && w.UserDashboardId == dash.Id, ct) ?? null!;
            if (widget is null) return Result<DashboardWidgetItemDto>.Failure("Widget not found.");
        }

        widget.Title = request.Title.Trim();
        widget.WidgetKind = request.WidgetKind;
        widget.DataSource = request.DataSource;
        widget.DynamicModuleId = request.DataSource == DashboardDataSource.DynamicModule ? request.DynamicModuleId : null;
        widget.GroupByFieldName = request.GroupByFieldName?.Trim();
        widget.MetricFieldName = request.MetricFieldName?.Trim();
        widget.AggregateType = request.AggregateType;
        widget.ColumnSpan = Math.Clamp(request.ColumnSpan, 3, 12);
        widget.ColorHex = string.IsNullOrWhiteSpace(request.ColorHex) ? "#2563eb" : request.ColorHex.Trim();
        widget.MaxItems = Math.Clamp(request.MaxItems, 3, 20);

        await db.SaveChangesAsync(ct);
        return Result<DashboardWidgetItemDto>.Success(new DashboardWidgetItemDto
        {
            Id = widget.Id, UserDashboardId = widget.UserDashboardId, Title = widget.Title,
            WidgetKind = widget.WidgetKind, DataSource = widget.DataSource, DynamicModuleId = widget.DynamicModuleId,
            GroupByFieldName = widget.GroupByFieldName, MetricFieldName = widget.MetricFieldName,
            AggregateType = widget.AggregateType, ColumnSpan = widget.ColumnSpan, SortOrder = widget.SortOrder,
            ColorHex = widget.ColorHex, MaxItems = widget.MaxItems
        });
    }

    public async Task<Result> DeleteWidgetAsync(Guid widgetId, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var w = await db.UserDashboardWidgets.Include(x => x.UserDashboard).FirstOrDefaultAsync(x => x.Id == widgetId, ct);
        if (w is null) return Result.Failure("Widget not found.");
        if (w.UserDashboard.OwnerId != userId && !isAdmin)
            return Result.Failure("You do not have permission to remove this widget.");

        db.UserDashboardWidgets.Remove(w);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ReorderWidgetsAsync(Guid dashboardId, IReadOnlyList<Guid> orderedWidgetIds, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var dash = await db.UserDashboards.FirstOrDefaultAsync(d => d.Id == dashboardId, ct);
        if (dash is null) return Result.Failure("Dashboard not found.");
        if (dash.OwnerId != userId && !isAdmin)
            return Result.Failure("You do not have permission to reorder widgets on this dashboard.");

        var widgets = await db.UserDashboardWidgets.Where(w => w.UserDashboardId == dashboardId).ToListAsync(ct);
        for (var i = 0; i < orderedWidgetIds.Count; i++)
        {
            var match = widgets.FirstOrDefault(x => x.Id == orderedWidgetIds[i]);
            if (match is not null) match.SortOrder = (i + 1) * 10;
        }
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<List<RenderedDashboardWidgetDto>> RenderWidgetsAsync(Guid dashboardId, int dateRangeDays, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var dash = await GetDashboardAsync(dashboardId, userId, roles, ct);
        if (dash is null) return [];

        var since = DateTimeOffset.UtcNow.AddDays(-Math.Clamp(dateRangeDays, 7, 365));
        var results = new List<RenderedDashboardWidgetDto>();

        foreach (var w in dash.Widgets.OrderBy(x => x.SortOrder))
        {
            var rendered = new RenderedDashboardWidgetDto { Definition = w };

            if (w.DataSource == DashboardDataSource.DynamicModule)
            {
                if (!w.DynamicModuleId.HasValue || !await permissions.CanAccessModuleAsync(userId, w.DynamicModuleId.Value, "view", ct))
                {
                    rendered.IsAuthorized = false;
                    results.Add(rendered);
                    continue;
                }

                var recs = await db.DynamicRecords.AsNoTracking()
                    .Include(r => r.Values)
                    .Include(r => r.DynamicModule)
                    .Where(r => r.DynamicModuleId == w.DynamicModuleId.Value && r.CreatedAt >= since)
                    .OrderByDescending(r => r.CreatedAt)
                    .ToListAsync(ct);

                if (w.WidgetKind == DashboardWidgetKind.KpiCard)
                {
                    rendered.KpiValue = ComputeMetric(recs, w.MetricFieldName, w.AggregateType);
                    rendered.KpiSubtitle = $"{recs.Count} record(s) in last {dateRangeDays}d";
                }
                else if (w.WidgetKind == DashboardWidgetKind.RecentRecords)
                {
                    rendered.RecentRecords = recs.Take(w.MaxItems)
                        .Select(r => new RecentRecordSummaryDto(r.Id, r.DynamicModule.Slug, r.DynamicModule.PluralName, r.DynamicModule.Icon, r.RecordNumber, r.DisplayTitle, r.Status, r.CreatedAt))
                        .ToList();
                }
                else
                {
                    var groups = recs.GroupBy(r =>
                    {
                        if (string.IsNullOrWhiteSpace(w.GroupByFieldName)) return r.Status ?? "All";
                        var v = r.Values.FirstOrDefault(x => x.FieldName.Equals(w.GroupByFieldName, StringComparison.OrdinalIgnoreCase))?.TextValue;
                        return string.IsNullOrWhiteSpace(v) ? "(Unspecified)" : v;
                    });
                    rendered.ChartPoints = groups
                        .Select(g => new ChartPointDto(g.Key, ComputeMetric(g.ToList(), w.MetricFieldName, w.AggregateType)))
                        .OrderByDescending(p => p.Value)
                        .Take(12)
                        .ToList();
                }
            }
            else if (w.DataSource == DashboardDataSource.AllRecords)
            {
                if (w.WidgetKind == DashboardWidgetKind.KpiCard)
                {
                    rendered.KpiValue = await db.DynamicRecords.CountAsync(r => r.CreatedAt >= since, ct);
                    rendered.KpiSubtitle = $"Across all modules (last {dateRangeDays}d)";
                }
                else
                {
                    var counts = await db.DynamicModules.AsNoTracking()
                        .Where(m => m.IsPublished)
                        .Select(m => new
                        {
                            m.PluralName,
                            Count = m.Records.Count(r => !r.IsDeleted && r.CreatedAt >= since)
                        })
                        .ToListAsync(ct);

                    rendered.ChartPoints = counts
                        .OrderByDescending(x => x.Count)
                        .Take(10)
                        .Select(x => new ChartPointDto(x.PluralName, x.Count))
                        .ToList();
                }
            }
            else if (w.DataSource == DashboardDataSource.CmsPages)
            {
                rendered.KpiValue = await db.Pages.CountAsync(p => p.Status == ContentStatus.Published, ct);
                rendered.KpiSubtitle = $"{await db.Pages.CountAsync(ct)} total pages";
            }
            else if (w.DataSource == DashboardDataSource.CmsPosts)
            {
                rendered.KpiValue = await db.Posts.CountAsync(p => p.Status == ContentStatus.Published, ct);
                rendered.KpiSubtitle = $"{await db.Posts.CountAsync(ct)} total posts";
            }
            else if (w.DataSource == DashboardDataSource.Users)
            {
                rendered.KpiValue = await userManager.Users.CountAsync(ct);
                rendered.KpiSubtitle = "Registered studio accounts";
            }
            else if (w.DataSource == DashboardDataSource.Activities)
            {
                rendered.RecentActivities = await db.ActivityLogs.AsNoTracking()
                    .OrderByDescending(a => a.CreatedAt)
                    .Take(w.MaxItems)
                    .Select(a => new ActivityLogDto(a.Id, a.UserName, a.Category, a.Summary, a.Icon ?? "bi-activity", a.LinkUrl, a.CreatedAt))
                    .ToListAsync(ct);
            }

            results.Add(rendered);
        }

        return results;
    }

    private static decimal ComputeMetric(List<Domain.Entities.CRM.DynamicRecord> recs, string? metricField, ReportAggregateType agg)
    {
        if (agg == ReportAggregateType.Count || string.IsNullOrWhiteSpace(metricField))
            return recs.Count;

        var vals = recs.Select(r => r.Values.FirstOrDefault(v => v.FieldName.Equals(metricField, StringComparison.OrdinalIgnoreCase))?.DecimalValue)
            .Where(d => d.HasValue)
            .Select(d => d!.Value)
            .ToList();
        if (vals.Count == 0) return 0;

        return agg switch
        {
            ReportAggregateType.Sum => Math.Round(vals.Sum(), 2),
            ReportAggregateType.Average => Math.Round(vals.Average(), 2),
            ReportAggregateType.Min => vals.Min(),
            ReportAggregateType.Max => vals.Max(),
            _ => recs.Count
        };
    }

    private static bool CanView(UserDashboard d, string userId, IReadOnlyList<string> roles, bool isAdmin)
    {
        if (isAdmin || d.OwnerId == userId) return true;
        if (!d.IsShared) return false;
        if (string.IsNullOrWhiteSpace(d.SharedRolesCsv)) return true;
        var allowed = d.SharedRolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return roles.Any(r => allowed.Contains(r, StringComparer.OrdinalIgnoreCase));
    }

    private static UserDashboardDto Map(UserDashboard d, string userId, bool isAdmin, Dictionary<Guid, Domain.Entities.CRM.DynamicModule> mods) => new()
    {
        Id = d.Id,
        Name = d.Name,
        Description = d.Description,
        OwnerId = d.OwnerId,
        OwnerName = d.OwnerName,
        IsShared = d.IsShared,
        IsDefault = d.IsDefault,
        CanEdit = isAdmin || d.OwnerId == userId,
        SharedRolesCsv = d.SharedRolesCsv,
        DateRangeDays = d.DateRangeDays,
        Widgets = d.Widgets.OrderBy(w => w.SortOrder).Select(w =>
        {
            mods.TryGetValue(w.DynamicModuleId ?? Guid.Empty, out var mod);
            return new DashboardWidgetItemDto
            {
                Id = w.Id, UserDashboardId = w.UserDashboardId, Title = w.Title,
                WidgetKind = w.WidgetKind, DataSource = w.DataSource, DynamicModuleId = w.DynamicModuleId,
                ModuleName = mod?.PluralName, ModuleSlug = mod?.Slug,
                GroupByFieldName = w.GroupByFieldName, MetricFieldName = w.MetricFieldName,
                AggregateType = w.AggregateType, ColumnSpan = w.ColumnSpan, SortOrder = w.SortOrder,
                ColorHex = w.ColorHex, MaxItems = w.MaxItems
            };
        }).ToList()
    };
}
