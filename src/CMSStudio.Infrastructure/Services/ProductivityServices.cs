using System.Text.Json;
using System.Text.RegularExpressions;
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

public sealed class GlobalSearchService(
    IApplicationDbContext db,
    IPermissionService permissions) : IGlobalSearchService
{
    public async Task<GlobalSearchResponseDto> SearchAsync(
        string query,
        string? category,
        string userId,
        IReadOnlyList<string> roles,
        int page = 1,
        int pageSize = 20,
        bool recordHistory = true,
        CancellationToken ct = default)
    {
        var trimmed = (query ?? string.Empty).Trim();
        var recent = await GetRecentQueriesAsync(userId, 8, ct);
        var resp = new GlobalSearchResponseDto
        {
            Query = trimmed,
            Page = Math.Max(1, page),
            PageSize = Math.Clamp(pageSize, 5, 50),
            RecentQueries = recent
        };

        if (string.IsNullOrWhiteSpace(trimmed))
            return resp;

        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var allHits = new List<GlobalSearchHitDto>();

        // 1. Dynamic CRM Modules (permission & record-scope enforced!)
        var modules = await db.DynamicModules.AsNoTracking()
            .Where(m => m.IsPublished && m.IsEnabled)
            .ToListAsync(ct);

        foreach (var mod in modules)
        {
            if (!isAdmin && !await permissions.CanAccessModuleAsync(userId, mod.Id, "view", ct))
                continue;

            var scope = isAdmin ? RecordAccessScope.All : await permissions.GetRecordScopeAsync(userId, mod.Id, ct);
            if (scope == RecordAccessScope.None) continue;

            var rq = db.DynamicRecords.AsNoTracking()
                .Where(r => r.DynamicModuleId == mod.Id);
            if (scope == RecordAccessScope.Own)
                rq = rq.Where(r => r.OwnerId == userId);

            var matches = await rq
                .Where(r => r.DisplayTitle.Contains(trimmed) ||
                            r.RecordNumber.Contains(trimmed) ||
                            (r.Status != null && r.Status.Contains(trimmed)) ||
                            r.Values.Any(v => (v.TextValue != null && v.TextValue.Contains(trimmed)) ||
                                              (v.LongTextValue != null && v.LongTextValue.Contains(trimmed))))
                .OrderByDescending(r => r.CreatedAt)
                .Take(25)
                .Select(r => new
                {
                    r.Id, r.RecordNumber, r.DisplayTitle, r.Status, r.CreatedAt,
                    Snippet = r.Values.Where(v => v.TextValue != null && v.TextValue.Contains(trimmed))
                                      .Select(v => v.FieldName + ": " + v.TextValue)
                                      .FirstOrDefault()
                })
                .ToListAsync(ct);

            foreach (var m in matches)
            {
                allHits.Add(new GlobalSearchHitDto
                {
                    Category = mod.PluralName,
                    Title = m.DisplayTitle,
                    Subtitle = m.RecordNumber,
                    Snippet = m.Snippet ?? $"{mod.DisplayName} record",
                    HighlightedTitle = SearchHighlightHelper.Highlight(m.DisplayTitle, trimmed),
                    HighlightedSnippet = SearchHighlightHelper.Highlight(m.Snippet ?? $"{mod.DisplayName} record", trimmed),
                    Icon = mod.Icon,
                    Url = $"/Admin/Data/{mod.Slug}/Details/{m.Id}",
                    Badge = m.Status,
                    Timestamp = m.CreatedAt
                });
            }
        }

        // 2. CMS Pages
        if (isAdmin || await permissions.HasPermissionAsync(userId, AppPermissions.PagesView, ct))
        {
            var pages = await db.Pages.AsNoTracking()
                .Where(p => p.Title.Contains(trimmed) || p.Slug.Contains(trimmed) || (p.Summary != null && p.Summary.Contains(trimmed)))
                .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
                .Take(15)
                .ToListAsync(ct);

            foreach (var p in pages)
            {
                allHits.Add(new GlobalSearchHitDto
                {
                    Category = "Pages",
                    Title = p.Title,
                    Subtitle = $"/{(p.IsHomePage ? "" : "page/" + p.Slug)}",
                    Snippet = p.Summary ?? "Website page",
                    HighlightedTitle = SearchHighlightHelper.Highlight(p.Title, trimmed),
                    HighlightedSnippet = SearchHighlightHelper.Highlight(p.Summary ?? "Website page", trimmed),
                    Icon = "bi-file-earmark-richtext",
                    Url = $"/Admin/Pages/Edit/{p.Id}",
                    Badge = p.Status.ToString(),
                    Timestamp = p.UpdatedAt ?? p.CreatedAt
                });
            }
        }

        // 3. Blog Posts
        if (isAdmin || await permissions.HasPermissionAsync(userId, AppPermissions.PostsView, ct))
        {
            var posts = await db.Posts.AsNoTracking()
                .Where(p => p.Title.Contains(trimmed) || (p.Excerpt != null && p.Excerpt.Contains(trimmed)))
                .OrderByDescending(p => p.PublishedAt ?? p.CreatedAt)
                .Take(15)
                .ToListAsync(ct);

            foreach (var p in posts)
            {
                allHits.Add(new GlobalSearchHitDto
                {
                    Category = "Blog Posts",
                    Title = p.Title,
                    Subtitle = $"/blog/{p.Slug}",
                    Snippet = p.Excerpt ?? "Blog article",
                    HighlightedTitle = SearchHighlightHelper.Highlight(p.Title, trimmed),
                    HighlightedSnippet = SearchHighlightHelper.Highlight(p.Excerpt ?? "Blog article", trimmed),
                    Icon = "bi-journal-text",
                    Url = $"/Admin/Posts/Edit/{p.Id}",
                    Badge = p.Status.ToString(),
                    Timestamp = p.PublishedAt ?? p.CreatedAt
                });
            }
        }

        // 4. Media Files
        if (isAdmin || await permissions.HasPermissionAsync(userId, AppPermissions.MediaView, ct))
        {
            var media = await db.MediaFiles.AsNoTracking()
                .Where(m => m.OriginalFileName.Contains(trimmed) || (m.AltText != null && m.AltText.Contains(trimmed)))
                .OrderByDescending(m => m.CreatedAt)
                .Take(10)
                .ToListAsync(ct);

            foreach (var f in media)
            {
                allHits.Add(new GlobalSearchHitDto
                {
                    Category = "Media",
                    Title = f.OriginalFileName,
                    Subtitle = $"{Math.Round(f.SizeBytes / 1024.0, 1)} KB",
                    Snippet = f.AltText ?? f.Category.ToString(),
                    HighlightedTitle = SearchHighlightHelper.Highlight(f.OriginalFileName, trimmed),
                    HighlightedSnippet = SearchHighlightHelper.Highlight(f.AltText ?? f.Category.ToString(), trimmed),
                    Icon = "bi-image",
                    Url = f.PublicUrl,
                    Badge = f.Extension,
                    Timestamp = f.CreatedAt
                });
            }
        }

        foreach (var grp in allHits.GroupBy(h => h.Category))
            resp.CategoryCounts[grp.Key] = grp.Count();

        IEnumerable<GlobalSearchHitDto> filtered = allHits;
        if (!string.IsNullOrWhiteSpace(category))
            filtered = filtered.Where(h => h.Category.Equals(category, StringComparison.OrdinalIgnoreCase));

        var ordered = filtered.OrderByDescending(h => h.Timestamp).ToList();
        resp.TotalCount = ordered.Count;
        resp.Hits = ordered
            .Skip((resp.Page - 1) * resp.PageSize)
            .Take(resp.PageSize)
            .ToList();

        if (recordHistory)
        {
            db.SearchHistories.Add(new SearchHistory
            {
                UserId = userId,
                Query = trimmed.Length > 160 ? trimmed[..160] : trimmed,
                ResultCount = allHits.Count,
                SearchedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
            resp.RecentQueries = await GetRecentQueriesAsync(userId, 8, ct);
        }

        return resp;
    }

    public async Task<List<GlobalSearchHitDto>> SuggestAsync(string query, string userId, IReadOnlyList<string> roles, int limit = 8, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2)
            return [];
        var res = await SearchAsync(query, null, userId, roles, 1, Math.Clamp(limit, 1, 15), recordHistory: false, ct);
        return res.Hits;
    }

    public async Task<List<string>> GetRecentQueriesAsync(string userId, int count = 8, CancellationToken ct = default)
    {
        var raw = await db.SearchHistories.AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.SearchedAt)
            .Take(30)
            .Select(s => s.Query)
            .ToListAsync(ct);
        return raw.Distinct(StringComparer.OrdinalIgnoreCase).Take(count).ToList();
    }
}

public sealed class SavedViewService(IApplicationDbContext db, IAuditService audit) : ISavedViewService
{
    public async Task<List<SavedModuleViewDto>> GetViewsForModuleAsync(Guid moduleId, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var views = await db.SavedModuleViews.AsNoTracking()
            .Where(v => v.DynamicModuleId == moduleId)
            .OrderByDescending(v => v.IsDefault)
            .ThenBy(v => v.Name)
            .ToListAsync(ct);

        return views.Where(v => CanView(v, userId, roles, isAdmin)).Select(v => Map(v, userId, isAdmin)).ToList();
    }

    public async Task<SavedModuleViewDto?> GetViewByIdAsync(Guid id, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var v = await db.SavedModuleViews.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (v is null || !CanView(v, userId, roles, isAdmin)) return null;
        return Map(v, userId, isAdmin);
    }

    public async Task<Result<SavedModuleViewDto>> SaveViewAsync(SavedModuleViewDto dto, string userId, string? userName, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return Result<SavedModuleViewDto>.Failure("View name is required.");
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);

        SavedModuleView entity;
        if (dto.Id == Guid.Empty)
        {
            entity = new SavedModuleView { DynamicModuleId = dto.DynamicModuleId, OwnerId = userId, OwnerName = userName };
            db.SavedModuleViews.Add(entity);
        }
        else
        {
            entity = await db.SavedModuleViews.FirstOrDefaultAsync(x => x.Id == dto.Id, ct) ?? null!;
            if (entity is null) return Result<SavedModuleViewDto>.Failure("View not found.");
            if (entity.OwnerId != userId && !isAdmin) return Result<SavedModuleViewDto>.Failure("Unauthorized to edit this view.");
        }

        entity.Name = dto.Name.Trim();
        entity.ViewMode = dto.ViewMode is "Kanban" or "Calendar" ? dto.ViewMode : "Grid";
        entity.IsShared = dto.IsShared;
        entity.IsDefault = dto.IsDefault && isAdmin;
        entity.SharedRolesCsv = dto.IsShared ? dto.SharedRolesCsv?.Trim() : null;
        entity.ColumnsJson = JsonSerializer.Serialize(dto.Columns ?? []);
        entity.SortBy = dto.SortBy;
        entity.SortDirection = dto.SortDirection == "asc" ? "asc" : "desc";
        entity.FilterLogic = dto.FilterLogic == "OR" ? "OR" : "AND";
        entity.FiltersJson = JsonSerializer.Serialize(dto.Filters ?? []);
        entity.GroupByFieldName = dto.GroupByFieldName;
        entity.DateFieldName = dto.DateFieldName;
        entity.EndDateFieldName = dto.EndDateFieldName;

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("SavedViewUpdated", nameof(SavedModuleView), entity.Id.ToString(), new { entity.Name, entity.ViewMode }, ct);
        return Result<SavedModuleViewDto>.Success(Map(entity, userId, isAdmin));
    }

    public async Task<Result<SavedModuleViewDto>> DuplicateViewAsync(Guid id, string userId, string? userName, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var orig = await GetViewByIdAsync(id, userId, roles, ct);
        if (orig is null) return Result<SavedModuleViewDto>.Failure("View not found.");
        orig.Id = Guid.Empty;
        orig.Name = $"{orig.Name} (Copy)";
        orig.IsShared = false;
        orig.IsDefault = false;
        return await SaveViewAsync(orig, userId, userName, roles, ct);
    }

    public async Task<Result> DeleteViewAsync(Guid id, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var entity = await db.SavedModuleViews.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return Result.Failure("View not found.");
        if (entity.OwnerId != userId && !isAdmin) return Result.Failure("Unauthorized to delete this view.");
        db.SavedModuleViews.Remove(entity);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static bool CanView(SavedModuleView v, string userId, IReadOnlyList<string> roles, bool isAdmin)
    {
        if (isAdmin || v.OwnerId == userId) return true;
        if (!v.IsShared) return false;
        if (string.IsNullOrWhiteSpace(v.SharedRolesCsv)) return true;
        var allowed = v.SharedRolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return roles.Any(r => allowed.Contains(r, StringComparer.OrdinalIgnoreCase));
    }

    private static SavedModuleViewDto Map(SavedModuleView v, string userId, bool isAdmin)
    {
        List<string> cols = [];
        List<FilterConditionDto> filters = [];
        try { cols = JsonSerializer.Deserialize<List<string>>(v.ColumnsJson ?? "[]") ?? []; } catch { }
        try { filters = JsonSerializer.Deserialize<List<FilterConditionDto>>(v.FiltersJson ?? "[]") ?? []; } catch { }

        return new SavedModuleViewDto
        {
            Id = v.Id, DynamicModuleId = v.DynamicModuleId, Name = v.Name, ViewMode = v.ViewMode,
            OwnerId = v.OwnerId, OwnerName = v.OwnerName, IsShared = v.IsShared, IsDefault = v.IsDefault,
            CanEdit = isAdmin || v.OwnerId == userId, SharedRolesCsv = v.SharedRolesCsv,
            Columns = cols, SortBy = v.SortBy, SortDirection = v.SortDirection,
            FilterLogic = v.FilterLogic ?? "AND", Filters = filters,
            GroupByFieldName = v.GroupByFieldName, DateFieldName = v.DateFieldName, EndDateFieldName = v.EndDateFieldName
        };
    }
}

public sealed partial class CommentService(
    IApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    INotificationService notifications,
    INotificationPreferenceService prefs,
    IAuditService audit) : ICommentService
{
    [GeneratedRegex(@"@([a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}|[a-zA-Z0-9._\-]+)")]
    private static partial Regex MentionRegex();

    public async Task<List<RecordCommentDto>> GetCommentsAsync(Guid recordId, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        return await db.RecordComments.AsNoTracking()
            .Where(c => c.DynamicRecordId == recordId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new RecordCommentDto
            {
                Id = c.Id,
                DynamicRecordId = c.DynamicRecordId,
                ModuleSlug = c.ModuleSlug,
                AuthorId = c.AuthorId,
                AuthorName = c.AuthorName,
                Body = c.Body,
                IsEdited = c.IsEdited,
                CanModify = isAdmin || c.AuthorId == userId,
                CreatedAt = c.CreatedAt,
                EditedAt = c.EditedAt
            })
            .ToListAsync(ct);
    }

    public async Task<Result<RecordCommentDto>> AddCommentAsync(string moduleSlug, Guid recordId, string body, string userId, string userName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(body))
            return Result<RecordCommentDto>.Failure("Comment cannot be empty.");

        var trimmed = body.Trim();
        var mentionedIds = new List<string>();
        var tokens = MentionRegex().Matches(trimmed).Select(m => m.Groups[1].Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (tokens.Count > 0)
        {
            var users = await userManager.Users.Where(u => u.IsActive).ToListAsync(ct);
            foreach (var u in users)
            {
                if (u.Id == userId) continue;
                var firstName = u.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
                if (tokens.Any(t => t.Equals(u.Email, StringComparison.OrdinalIgnoreCase) ||
                                    t.Equals(firstName, StringComparison.OrdinalIgnoreCase) ||
                                    t.Equals(u.UserName?.Split('@')[0], StringComparison.OrdinalIgnoreCase)))
                {
                    mentionedIds.Add(u.Id);
                    var p = await prefs.GetAsync(u.Id, ct);
                    if (p.InAppEnabled && p.CommentMentions)
                    {
                        await notifications.NotifyUserAsync(
                            u.Id,
                            $"{userName} mentioned you",
                            trimmed.Length > 120 ? trimmed[..120] + "..." : trimmed,
                            "Info",
                            $"/Admin/Data/{moduleSlug}/Details/{recordId}",
                            ct);
                    }
                }
            }
        }

        var comment = new RecordComment
        {
            DynamicRecordId = recordId,
            ModuleSlug = moduleSlug,
            AuthorId = userId,
            AuthorName = userName,
            Body = trimmed,
            MentionedUserIdsJson = mentionedIds.Count > 0 ? JsonSerializer.Serialize(mentionedIds) : null
        };
        db.RecordComments.Add(comment);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("CommentAdded", nameof(RecordComment), comment.Id.ToString(), new { moduleSlug, recordId, Mentions = mentionedIds.Count }, ct);

        return Result<RecordCommentDto>.Success(new RecordCommentDto
        {
            Id = comment.Id, DynamicRecordId = recordId, ModuleSlug = moduleSlug,
            AuthorId = userId, AuthorName = userName, Body = comment.Body,
            CanModify = true, CreatedAt = comment.CreatedAt
        });
    }

    public async Task<Result<RecordCommentDto>> UpdateCommentAsync(Guid commentId, string body, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(body)) return Result<RecordCommentDto>.Failure("Comment cannot be empty.");
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var c = await db.RecordComments.FirstOrDefaultAsync(x => x.Id == commentId, ct);
        if (c is null) return Result<RecordCommentDto>.Failure("Comment not found.");
        if (c.AuthorId != userId && !isAdmin) return Result<RecordCommentDto>.Failure("You cannot edit someone else's comment.");

        c.Body = body.Trim();
        c.IsEdited = true;
        c.EditedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return Result<RecordCommentDto>.Success(new RecordCommentDto
        {
            Id = c.Id, DynamicRecordId = c.DynamicRecordId, ModuleSlug = c.ModuleSlug,
            AuthorId = c.AuthorId, AuthorName = c.AuthorName, Body = c.Body,
            IsEdited = true, EditedAt = c.EditedAt, CanModify = true, CreatedAt = c.CreatedAt
        });
    }

    public async Task<Result> DeleteCommentAsync(Guid commentId, string userId, IReadOnlyList<string> roles, CancellationToken ct = default)
    {
        var isAdmin = roles.Contains(AppRoles.SuperAdmin) || roles.Contains(AppRoles.Administrator);
        var c = await db.RecordComments.FirstOrDefaultAsync(x => x.Id == commentId, ct);
        if (c is null) return Result.Failure("Comment not found.");
        if (c.AuthorId != userId && !isAdmin) return Result.Failure("You cannot delete someone else's comment.");

        c.IsDeleted = true;
        c.DeletedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class NotificationPreferenceService(IApplicationDbContext db) : INotificationPreferenceService
{
    public async Task<NotificationPreferenceDto> GetAsync(string userId, CancellationToken ct = default)
    {
        var p = await db.NotificationPreferences.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (p is null) return new NotificationPreferenceDto();
        return new NotificationPreferenceDto
        {
            InAppEnabled = p.InAppEnabled,
            EmailEnabled = p.EmailEnabled,
            WorkflowAlerts = p.WorkflowAlerts,
            CommentMentions = p.CommentMentions,
            RecordUpdates = p.RecordUpdates
        };
    }

    public async Task SaveAsync(string userId, NotificationPreferenceDto dto, CancellationToken ct = default)
    {
        var p = await db.NotificationPreferences.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (p is null)
        {
            p = new NotificationPreference { UserId = userId };
            db.NotificationPreferences.Add(p);
        }
        p.InAppEnabled = dto.InAppEnabled;
        p.EmailEnabled = dto.EmailEnabled;
        p.WorkflowAlerts = dto.WorkflowAlerts;
        p.CommentMentions = dto.CommentMentions;
        p.RecordUpdates = dto.RecordUpdates;
        await db.SaveChangesAsync(ct);
    }
}
