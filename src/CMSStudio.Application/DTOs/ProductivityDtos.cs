using System.Net;
using System.Text.RegularExpressions;
using CMSStudio.Application.Common;

namespace CMSStudio.Application.DTOs;

// ── Global Search ──────────────────────────────────────────────
public class GlobalSearchResponseDto
{
    public string Query { get; set; } = string.Empty;
    public int TotalCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public List<GlobalSearchHitDto> Hits { get; set; } = [];
    public Dictionary<string, int> CategoryCounts { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> RecentQueries { get; set; } = [];
}

public class GlobalSearchHitDto
{
    public string Category { get; set; } = string.Empty; // Page, Post, Media, or Module PluralName
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string? Snippet { get; set; }
    public string HighlightedTitle { get; set; } = string.Empty;
    public string HighlightedSnippet { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-search";
    public string Url { get; set; } = "#";
    public string? Badge { get; set; }
    public DateTimeOffset Timestamp { get; set; }
}

public static class SearchHighlightHelper
{
    /// <summary>
    /// Safely HTML-encodes input before wrapping matches in &lt;mark&gt; tags (prevents XSS).
    /// </summary>
    public static string Highlight(string? text, string? query)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var encoded = WebUtility.HtmlEncode(text);
        if (string.IsNullOrWhiteSpace(query)) return encoded;

        var safeTerm = Regex.Escape(WebUtility.HtmlEncode(query.Trim()));
        return Regex.Replace(
            encoded,
            safeTerm,
            m => $"<mark class=\"px-0 bg-warning bg-opacity-50 rounded\">{m.Value}</mark>",
            RegexOptions.IgnoreCase,
            TimeSpan.FromMilliseconds(100));
    }
}

// ── Saved Views & Advanced Filters ─────────────────────────────
public class FilterConditionDto
{
    public string Field { get; set; } = string.Empty;
    public string Operator { get; set; } = "Contains"; // Equals, NotEquals, Contains, StartsWith, GreaterThan, LessThan, IsEmpty, IsNotEmpty
    public string? Value { get; set; }
}

public class SavedModuleViewDto
{
    public Guid Id { get; set; }
    public Guid DynamicModuleId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ViewMode { get; set; } = "Grid";
    public string OwnerId { get; set; } = string.Empty;
    public string? OwnerName { get; set; }
    public bool IsShared { get; set; }
    public bool IsDefault { get; set; }
    public bool CanEdit { get; set; }
    public string? SharedRolesCsv { get; set; }
    public List<string> Columns { get; set; } = [];
    public string? SortBy { get; set; }
    public string SortDirection { get; set; } = "desc";
    public string FilterLogic { get; set; } = "AND";
    public List<FilterConditionDto> Filters { get; set; } = [];
    public string? GroupByFieldName { get; set; }
    public string? DateFieldName { get; set; }
    public string? EndDateFieldName { get; set; }
}

// ── Kanban & Calendar ──────────────────────────────────────────
public class KanbanBoardDto
{
    public DynamicModuleDetailDto Module { get; set; } = null!;
    public string GroupByFieldName { get; set; } = string.Empty;
    public string GroupByFieldLabel { get; set; } = string.Empty;
    public List<string> AvailableGroupFields { get; set; } = [];
    public List<KanbanColumnDto> Columns { get; set; } = [];
}

public class KanbanColumnDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public List<DynamicRecordDto> Cards { get; set; } = [];
}

public class CalendarEventDto
{
    public Guid RecordId { get; set; }
    public string RecordNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Status { get; set; }
    public DateTime Date { get; set; }
    public string Url { get; set; } = "#";
}

// ── Comments & Mentions ────────────────────────────────────────
public class RecordCommentDto
{
    public Guid Id { get; set; }
    public Guid DynamicRecordId { get; set; }
    public string ModuleSlug { get; set; } = string.Empty;
    public string AuthorId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsEdited { get; set; }
    public bool CanModify { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? EditedAt { get; set; }
}

// ── Notification Preferences ───────────────────────────────────
public class NotificationPreferenceDto
{
    public bool InAppEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; }
    public bool WorkflowAlerts { get; set; } = true;
    public bool CommentMentions { get; set; } = true;
    public bool RecordUpdates { get; set; } = true;
}

public static class AdvancedFilterEvaluator
{
    public static bool Matches(DynamicRecordDto record, string logic, IReadOnlyList<FilterConditionDto> conditions)
    {
        if (conditions.Count == 0) return true;
        var isOr = string.Equals(logic, "OR", StringComparison.OrdinalIgnoreCase);

        foreach (var cond in conditions)
        {
            if (string.IsNullOrWhiteSpace(cond.Field)) continue;
            var actual = cond.Field.Equals("status", StringComparison.OrdinalIgnoreCase)
                ? record.Values.GetValueOrDefault(cond.Field) ?? record.Status ?? string.Empty
                : record.Values.GetValueOrDefault(cond.Field) ?? record.DisplayValues.GetValueOrDefault(cond.Field) ?? string.Empty;
            var expected = cond.Value ?? string.Empty;

            var hit = cond.Operator.ToLowerInvariant() switch
            {
                "equals" => actual.Equals(expected, StringComparison.OrdinalIgnoreCase),
                "notequals" => !actual.Equals(expected, StringComparison.OrdinalIgnoreCase),
                "contains" => actual.Contains(expected, StringComparison.OrdinalIgnoreCase),
                "startswith" => actual.StartsWith(expected, StringComparison.OrdinalIgnoreCase),
                "isempty" => string.IsNullOrWhiteSpace(actual),
                "isnotempty" => !string.IsNullOrWhiteSpace(actual),
                "greaterthan" => decimal.TryParse(actual, out var a1) && decimal.TryParse(expected, out var b1) && a1 > b1,
                "lessthan" => decimal.TryParse(actual, out var a2) && decimal.TryParse(expected, out var b2) && a2 < b2,
                _ => actual.Contains(expected, StringComparison.OrdinalIgnoreCase)
            };

            if (isOr && hit) return true;
            if (!isOr && !hit) return false;
        }
        return !isOr;
    }
}
