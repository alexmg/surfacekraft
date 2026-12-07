using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Skill;

/// <summary>
/// Represents a single A2UI Skill package with YAML frontmatter metadata and markdown content.
/// </summary>
public sealed partial class Skill
{
    private static readonly HashSet<string> YamlKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "true", "false", "null", "~", "yes", "no", "on", "off", ".nan", ".inf", "+.inf", "-.inf",
    };

    private string _filename;

    /// <summary>
    /// Initializes a new <see cref="Skill"/> instance.
    /// </summary>
    public Skill(
        string name,
        string description,
        string content,
        IReadOnlyDictionary<string, object?>? metadata = null,
        string? filename = null)
    {
        Name = name;
        Description = description;
        Content = content;
        Metadata = metadata is not null
            ? new Dictionary<string, object?>(metadata, StringComparer.Ordinal)
            : new Dictionary<string, object?>(StringComparer.Ordinal);
        _filename = ValidateSkillFilename(filename ?? $"{name}/SKILL.md");
    }

    /// <summary>Gets or sets the skill identifier name.</summary>
    public string Name { get; set; }

    /// <summary>Gets or sets the short skill description placed in frontmatter.</summary>
    public string Description { get; set; }

    /// <summary>Gets or sets the Markdown body of the skill.</summary>
    public string Content { get; set; }

    /// <summary>Gets or sets optional frontmatter metadata entries.</summary>
    public Dictionary<string, object?> Metadata { get; set; }

    /// <summary>Gets or sets the validated relative output filename for the skill.</summary>
    public string Filename
    {
        get => _filename;
        set => _filename = ValidateSkillFilename(value);
    }

    /// <summary>
    /// Serializes the skill to a complete markdown string with YAML frontmatter.
    /// </summary>
    public string ToMarkdown()
    {
        var sb = new StringBuilder();
        sb.Append("---\n");
        sb.Append("name: ").Append(FormatYamlScalar("name", Name, indent: 0)).Append('\n');
        sb.Append("description: ").Append(FormatYamlScalar("description", Description, indent: 0)).Append('\n');
        if (Metadata.Count > 0)
        {
            sb.Append("metadata:\n");
            foreach (var kv in Metadata)
            {
                sb.Append("  ").Append(kv.Key).Append(": ")
                  .Append(FormatYamlScalar(kv.Key, kv.Value?.ToString() ?? "null", indent: 2)).Append('\n');
            }
        }
        sb.Append("---\n\n");
        sb.Append(Content.Trim());
        sb.Append('\n');
        return sb.ToString();
    }

    /// <inheritdoc />
    public override string ToString() => ToMarkdown();

    internal static string ValidateSkillFilename(string? filename)
    {
        if (string.IsNullOrEmpty(filename))
        {
            throw new A2uiValidationError(
                $"Skill filename '{filename}' must be a relative path without '.' or '..' segments.");
        }

        bool isPosixAbs = filename.StartsWith('/');
        bool isNtAbs = filename.StartsWith('\\') ||
                       (filename.Length >= 2 && char.IsLetter(filename[0]) && filename[1] == ':');
        var segments = Regex.Split(filename, @"[\\/]");
        bool hasBadSegment = segments.Any(s => s is "" or "." or "..");

        if (isPosixAbs || isNtAbs || hasBadSegment)
        {
            throw new A2uiValidationError(
                $"Skill filename '{filename}' must be a relative path without '.' or '..' segments.");
        }

        return filename;
    }

    internal static string CleanCatalogName(A2uiCatalog? catalog)
    {
        var rawId = catalog?.CatalogId;
        if (string.IsNullOrEmpty(rawId))
        {
            return "basic";
        }

        if (rawId.Contains('/') || rawId.Contains('\\'))
        {
            var normalized = rawId.Replace('\\', '/');
            var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Where(p => !p.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (parts.Count > 0)
            {
                var cand = parts[^1];
                if (VersionSegmentRegex().IsMatch(cand) && parts.Count > 1)
                {
                    cand = parts[^2];
                }
                rawId = cand;
            }
        }

        return rawId.ToLowerInvariant();
    }

    internal static IReadOnlyList<A2uiCatalog> ResolveCatalogsList(
        IEnumerable<A2uiCatalog>? catalogs,
        InferenceFormat format)
    {
        if (catalogs is not null)
        {
            return catalogs.ToList();
        }
        return format.Catalogs.ToList();
    }

    [GeneratedRegex(@"^v\d+([._]\d+)*$")]
    private static partial Regex VersionSegmentRegex();

    [GeneratedRegex(@"^\d{4}-\d{1,2}-\d{1,2}")]
    private static partial Regex DateLikePrefixRegex();

    private static bool NeedsYamlQuoting(string value)
    {
        if (value.Length == 0 ||
            char.IsWhiteSpace(value[0]) ||
            char.IsWhiteSpace(value[^1]) ||
            value.Contains(": ", StringComparison.Ordinal) ||
            value.EndsWith(':') ||
            value.Contains(" #", StringComparison.Ordinal))
        {
            return true;
        }

        if (value[0] is '-' or '?' or ':' or ',' or '[' or ']' or '{' or '}' or '#' or '&' or '*' or '!' or '|' or '>' or '\'' or '"' or '%' or '@' or '`')
        {
            return true;
        }

        if (YamlKeywords.Contains(value) ||
            double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out _) ||
            DateLikePrefixRegex().IsMatch(value))
        {
            return true;
        }

        return false;
    }

    private static string FormatYamlScalar(string key, string value, int indent)
    {
        if (value.Length == 0)
        {
            return "''";
        }

        if (value.Contains('\n') || value.Contains('\r') || value.Contains('\t'))
        {
            var escaped = value
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("\"", "\\\"", StringComparison.Ordinal)
                .Replace("\r", "\\r", StringComparison.Ordinal)
                .Replace("\n", "\\n", StringComparison.Ordinal)
                .Replace("\t", "\\t", StringComparison.Ordinal);
            return $"\"{escaped}\"";
        }

        if (NeedsYamlQuoting(value))
        {
            return $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";
        }

        const int bestWidth = 80;
        var wrapIndent = indent + 2;
        var col = indent + key.Length + 2;
        if (col + value.Length <= bestWidth)
        {
            return value;
        }

        var sb = new StringBuilder(value.Length + 8);
        var i = 0;
        while (i < value.Length)
        {
            if (value[i] == ' ' && col > bestWidth)
            {
                while (i < value.Length && value[i] == ' ')
                {
                    i++;
                }

                sb.Append('\n').Append(' ', wrapIndent);
                col = wrapIndent;
                continue;
            }

            sb.Append(value[i]);
            col++;
            i++;
        }

        return sb.ToString();
    }
}
