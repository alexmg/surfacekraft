using System.Collections;
using System.Text;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Skill;

/// <summary>
/// Collection of <see cref="Skill"/> objects representing a modular or multi-skill package.
/// </summary>
public sealed class SkillSet : IEnumerable<string>
{
    private readonly Dictionary<string, Skill> _skills = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new <see cref="SkillSet"/> optionally seeded with existing skills keyed by relative filename.
    /// </summary>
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

    /// <summary>Gets the number of skills in the set.</summary>
    public int Count => _skills.Count;

    /// <summary>Gets the relative filenames of all skills in the set.</summary>
    public IEnumerable<string> Keys => _skills.Keys;

    /// <summary>Gets the <see cref="Skill"/> instances in the set.</summary>
    public IEnumerable<Skill> Values => _skills.Values;

    /// <summary>Gets a skill by filename, skill name, or unique filename substring.</summary>
    public Skill this[string key] =>
        Get(key) ?? throw new KeyNotFoundException($"Skill '{key}' was not found.");

    /// <summary>
    /// Adds or replaces a <see cref="Skill"/> keyed by its validated <see cref="Skill.Filename"/>.
    /// </summary>
    public void Add(Skill skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        _skills[Skill.ValidateSkillFilename(skill.Filename)] = skill;
    }

    /// <summary>
    /// Finds a skill by exact filename, skill name, or filename substring, or returns <c>null</c>.
    /// </summary>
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

    /// <summary>
    /// Converts the skill set into a dictionary mapping filenames to rendered Markdown contents.
    /// </summary>
    public Dictionary<string, string> ToDictionary()
    {
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kv in _skills)
        {
            dict[kv.Key] = kv.Value.ToMarkdown();
        }
        return dict;
    }

    /// <summary>
    /// Writes all skills in the set as UTF-8 Markdown files under <paramref name="outputDir"/>.
    /// </summary>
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

    /// <inheritdoc />
    public IEnumerator<string> GetEnumerator() => _skills.Keys.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
