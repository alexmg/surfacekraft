// Copyright 2026 Google LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//      https://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using A2UI.AgentSdk.Exceptions;
using A2UI.AgentSdk.InferenceFormats;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.Skill;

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

/// <summary>
/// Collection of <see cref="Skill"/> objects representing a modular or multi-skill package.
/// </summary>
public sealed class SkillSet : IEnumerable<string>
{
    private readonly Dictionary<string, Skill> _skills = new(StringComparer.Ordinal);

    public SkillSet(IDictionary<string, Skill>? skills = null)
    {
        if (skills is not null)
        {
            foreach (var kv in skills)
            {
                _skills[Skill.ValidateSkillFilename(kv.Key)] = kv.Value;
            }
        }
    }

    public int Count => _skills.Count;

    public IEnumerable<string> Keys => _skills.Keys;

    public IEnumerable<Skill> Values => _skills.Values;

    public Skill this[string key] =>
        Get(key) ?? throw new KeyNotFoundException($"Skill '{key}' was not found.");

    public void Add(Skill skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        _skills[Skill.ValidateSkillFilename(skill.Filename)] = skill;
    }

    public Skill? Get(string filename)
    {
        if (_skills.TryGetValue(filename, out var exact))
        {
            return exact;
        }
        foreach (var sk in _skills.Values)
        {
            if (string.Equals(sk.Name, filename, StringComparison.Ordinal))
            {
                return sk;
            }
        }
        if (filename.Length >= 3)
        {
            foreach (var sk in _skills.Values)
            {
                if (sk.Filename.Contains(filename, StringComparison.Ordinal))
                {
                    return sk;
                }
            }
        }
        return null;
    }

    public Dictionary<string, string> ToDictionary()
    {
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kv in _skills)
        {
            dict[kv.Key] = kv.Value.ToMarkdown();
        }
        return dict;
    }

    public Dictionary<string, string> ExportToDirectory(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var outputRoot = ResolveRealPath(outputDir);

        var skillDirsToClean = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var filename in _skills.Keys)
        {
            var normalizedRel = filename.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            var dirName = Path.GetDirectoryName(normalizedRel);
            if (string.IsNullOrEmpty(dirName))
            {
                continue;
            }
            var skillFolder = Path.Combine(outputDir, dirName);
            var parentFolder = Path.GetDirectoryName(skillFolder) ?? outputDir;
            AssertResolvesInside(parentFolder, outputRoot, filename);
            skillDirsToClean[skillFolder] = filename;
        }

        foreach (var skillFolder in skillDirsToClean.Keys)
        {
            var fsi = new FileInfo(skillFolder);
            var di = new DirectoryInfo(skillFolder);
            if (fsi.Exists && fsi.LinkTarget is not null)
            {
                fsi.Delete();
            }
            else if (di.Exists && di.LinkTarget is not null)
            {
                di.Delete();
            }
            else if (File.Exists(skillFolder))
            {
                File.Delete(skillFolder);
            }
            else if (Directory.Exists(skillFolder))
            {
                Directory.Delete(skillFolder, recursive: true);
            }
        }

        var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        var results = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (filename, skill) in _skills)
        {
            var normalizedRel = filename.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            var filePath = Path.Combine(outputDir, normalizedRel);
            var parentDir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }
            var markdownText = skill.ToMarkdown();
            File.WriteAllText(filePath, markdownText, utf8NoBom);
            results[filename] = markdownText;
        }

        return results;
    }

    private static void AssertResolvesInside(string target, string outputRoot, string filename)
    {
        var existing = Path.GetFullPath(target);
        while (!File.Exists(existing) && !Directory.Exists(existing))
        {
            var parent = Path.GetDirectoryName(existing);
            if (string.IsNullOrEmpty(parent) || parent == existing)
            {
                break;
            }
            existing = parent;
        }

        var real = ResolveRealPath(existing);
        var normalizedRoot = outputRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedReal = real.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!string.Equals(normalizedReal, normalizedRoot, comparison) &&
            !normalizedReal.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, comparison))
        {
            throw new A2uiValidationError(
                $"Skill filename '{filename}' resolves through a symlink to '{real}', outside the output directory.");
        }
    }

    private static string ResolveRealPath(string path)
    {
        var full = Path.GetFullPath(path);
        var parts = new Stack<string>();
        var current = full;

        while (!string.IsNullOrEmpty(current))
        {
            if (Directory.Exists(current))
            {
                var di = new DirectoryInfo(current);
                if (di.LinkTarget is not null)
                {
                    var target = di.ResolveLinkTarget(returnFinalTarget: true);
                    if (target is not null)
                    {
                        current = target.FullName;
                        break;
                    }
                }
            }
            else if (File.Exists(current))
            {
                var fi = new FileInfo(current);
                if (fi.LinkTarget is not null)
                {
                    var target = fi.ResolveLinkTarget(returnFinalTarget: true);
                    if (target is not null)
                    {
                        current = target.FullName;
                        break;
                    }
                }
            }

            var parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent) || parent == current)
            {
                break;
            }
            parts.Push(Path.GetFileName(current));
            current = parent;
        }

        while (parts.Count > 0)
        {
            current = Path.Combine(current, parts.Pop());
        }
        return Path.GetFullPath(current);
    }

    public IEnumerator<string> GetEnumerator() => _skills.Keys.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
