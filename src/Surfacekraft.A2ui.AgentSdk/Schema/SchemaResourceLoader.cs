using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Loads bundled A2UI JSON schemas from embedded resources or the local specification directory.
/// </summary>
public static class SchemaResourceLoader
{
    /// <summary>
    /// Loads a schema document by protocol version and filename from embedded resources or the A2UI submodule fallback.
    /// </summary>
    public static JsonObject LoadFromBundledResource(string version, string filename)
    {
        var normalizedVersion = version.TrimStart('v', 'V');
        var assembly = typeof(SchemaResourceLoader).Assembly;
        var suffix = $"assets.{normalizedVersion}.{filename}".Replace('\\', '.').Replace('/', '.');
        var name = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

        if (name is not null)
        {
            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new IOException($"Could not open bundled schema stream '{name}'.");
            using var reader = new StreamReader(stream);
            return JsonNode.Parse(reader.ReadToEnd())?.AsObject()
                ?? throw new IOException($"Bundled schema '{name}' is not valid JSON.");
        }

        var fallback = FindFallbackPath(version, filename);
        if (fallback is null || !File.Exists(fallback))
        {
            throw new IOException($"Could not load schema '{filename}' for version '{version}'.");
        }

        return JsonNode.Parse(File.ReadAllText(fallback))?.AsObject()
            ?? throw new IOException($"Schema '{fallback}' is not valid JSON.");
    }

    /// <summary>
    /// Wraps an A2UI message JSON schema in a JSON Schema array definition.
    /// </summary>
    public static JsonObject WrapAsJsonArray(JsonObject schema)
    {
        if (schema.Count == 0)
        {
            throw new ArgumentException("A2UI schema is empty.", nameof(schema));
        }

        return new JsonObject
        {
            ["type"] = "array",
            ["items"] = schema.DeepClone(),
        };
    }

    private static string? FindFallbackPath(string version, string filename)
    {
        var normalizedVersion = version.TrimStart('v', 'V');
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var submodule = Path.Combine(current.FullName, "A2UI");
            if (Directory.Exists(submodule))
            {
                var versionSlug = $"v{normalizedVersion.Replace('.', '_')}";
                var versionDir = Path.Combine(submodule, "specification", versionSlug);

                var jsonPath = Path.Combine(versionDir, "json", filename);
                if (File.Exists(jsonPath))
                {
                    return jsonPath;
                }

                var catalogVersionSlug = normalizedVersion is "1.0" ? "v1" : versionSlug;
                var topLevelCatalogPath = Path.Combine(submodule, "catalogs", "basic", catalogVersionSlug, filename);
                if (File.Exists(topLevelCatalogPath))
                {
                    return topLevelCatalogPath;
                }

                var legacyCatalogPath = Path.Combine(versionDir, "catalogs", "basic", filename);
                if (File.Exists(legacyCatalogPath))
                {
                    return legacyCatalogPath;
                }

                return jsonPath;
            }

            current = current.Parent;
        }

        return null;
    }
}
