using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CMSStudio.Application.Common;

public static partial class SlugHelper
{
    [GeneratedRegex(@"[^a-z0-9\s-]")]
    private static partial Regex InvalidSlugChars();

    [GeneratedRegex(@"[\s-]+")]
    private static partial Regex WhitespaceOrHyphens();

    [GeneratedRegex(@"[^a-zA-Z0-9_]")]
    private static partial Regex InvalidIdentifierChars();

    [GeneratedRegex(@"_+")]
    private static partial Regex RepeatedUnderscores();

    public static string GenerateSlug(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var normalized = input.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }

        var lower = sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        var cleaned = InvalidSlugChars().Replace(lower, string.Empty);
        var slug = WhitespaceOrHyphens().Replace(cleaned, "-").Trim('-');
        return slug;
    }

    public static string ToSafeFieldName(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var raw = input.Trim().Replace(' ', '_').Replace('-', '_');
        var cleaned = InvalidIdentifierChars().Replace(raw, string.Empty).ToLowerInvariant();
        cleaned = RepeatedUnderscores().Replace(cleaned, "_").Trim('_');
        if (cleaned.Length == 0)
            return string.Empty;
        if (char.IsDigit(cleaned[0]))
            cleaned = "f_" + cleaned;
        return cleaned.Length > 64 ? cleaned[..64] : cleaned;
    }

    public static bool IsSafeIdentifier(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Length > 64)
            return false;
        if (!(char.IsLetter(input[0]) || input[0] == '_'))
            return false;
        return input.All(c => char.IsLetterOrDigit(c) || c == '_');
    }
}
