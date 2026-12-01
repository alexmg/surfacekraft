using System.Text;
using System.Text.RegularExpressions;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.InferenceFormats;
using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.Skill;

/// <summary>
/// Represents a single A2UI Skill package with YAML frontmatter metadata and markdown content.
/// </summary>
public sealed class Skill
{
    private string _filename;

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

    public string Name { get; set; }
    public string Description { get; set; }
    public string Content { get; set; }
    public Dictionary<string, object?> Metadata { get; set; }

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
                if (cand.StartsWith('v') && parts.Count > 1)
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

    private static string FormatYamlScalar(string key, string value, int indent)
    {
        if (value.Length == 0)
        {
            return "''";
        }
        // PyYAML default dump for simple strings leaves plain scalars unquoted unless special chars exist
        if (value.Contains('\n') || value.Contains(": ") || value.StartsWith('-') || value.StartsWith('#'))
        {
            return $"'{value.Replace("'", "''")}'";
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
