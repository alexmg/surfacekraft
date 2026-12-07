using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// Loads and optionally validates few-shot A2UI JSON examples from disk, and formats them via a format decompiler.
/// </summary>
public static class ExamplesLoader
{
    /// <summary>Resolves a relative or rooted examples directory path to an existing directory when possible.</summary>
    public static string? ResolveExamplesPath(string? examplesPath)
    {
        if (string.IsNullOrEmpty(examplesPath))
            return null;
        if (Path.IsPathRooted(examplesPath) && Directory.Exists(examplesPath))
            return examplesPath;

        var candidate = Path.GetFullPath(examplesPath);
        if (Directory.Exists(candidate))
            return candidate;

        return examplesPath;
    }

    /// <summary>Loads, optionally validates, and formats all example files or directories into prompt blocks.</summary>
    public static string LoadExamples(
        IEnumerable<string>? paths,
        IReadOnlyList<A2uiCatalog> catalogs,
        Func<IReadOnlyList<JsonObject>, string> decompile,
        bool validate = true)
    {
        if (paths is null)
            return "";

        var exampleBlocks = new List<string>();
        foreach (var rawPath in paths)
        {
            if (string.IsNullOrEmpty(rawPath))
                continue;

            var p = ResolveExamplesPath(rawPath) ?? rawPath;
            if (Directory.Exists(p))
            {
                var files = Directory.GetFiles(p, "*.json").OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal);
                foreach (var file in files)
                {
                    var basename = Path.GetFileNameWithoutExtension(file);
                    var content = LoadSingleExample(file, catalogs, decompile, validate);
                    exampleBlocks.Add($"---BEGIN {basename}---\n{content}\n---END {basename}---");
                }
            }
            else if (File.Exists(p))
            {
                if (Path.GetExtension(p).Equals(".json", StringComparison.OrdinalIgnoreCase))
                {
                    var basename = Path.GetFileNameWithoutExtension(p);
                    var content = LoadSingleExample(p, catalogs, decompile, validate);
                    exampleBlocks.Add($"---BEGIN {basename}---\n{content}\n---END {basename}---");
                }
                else
                {
                    exampleBlocks.Add(File.ReadAllText(p).Trim());
                }
            }
        }

        return string.Join("\n\n", exampleBlocks);
    }

    private static string LoadSingleExample(
        string fullPath,
        IReadOnlyList<A2uiCatalog> catalogs,
        Func<IReadOnlyList<JsonObject>, string> decompile,
        bool validate)
    {
        var content = File.ReadAllText(fullPath);
        var jsonData = JsonNode.Parse(content);
        List<JsonObject> messages;
        try
        {
            messages = MessageHelpers.NormalizePromptExampleMessages(jsonData);
        }
        catch (Exception ex) when (ex is not A2uiError)
        {
            throw new A2uiValidationError($"Example {fullPath} failed schema validation: {ex.Message}", innerException: ex);
        }
        catch (A2uiValidationError ex)
        {
            throw new A2uiValidationError($"Example {fullPath} failed schema validation: {ex.Message}", innerException: ex);
        }

        if (validate && catalogs.Count > 0)
        {
            try
            {
                RendererState.ValidatePayload(messages, catalogs);
            }
            catch (Exception ex) when (ex is not A2uiValidationError)
            {
                throw new A2uiValidationError($"Example {fullPath} failed catalog validation: {ex.Message}", innerException: ex);
            }
        }

        return decompile(messages);
    }
}
