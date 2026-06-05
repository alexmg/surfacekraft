using System.Reflection;
using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Schema;

public static class SchemaResourceLoader
{
    public static JsonObject LoadFromBundledResource(string version, string filename)
    {
        var assembly = typeof(SchemaResourceLoader).Assembly;
        var suffix = $"assets.{version}.{filename}".Replace('\\', '.').Replace('/', '.');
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
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var submodule = Path.Combine(current.FullName, "A2UI");
            if (Directory.Exists(submodule))
            {
                var versionDir = Path.Combine(submodule, "specification", $"v{version.Replace('.', '_')}");

                var jsonPath = Path.Combine(versionDir, "json", filename);
                if (File.Exists(jsonPath))
                {
                    return jsonPath;
                }

                var catalogPath = Path.Combine(versionDir, "catalogs", "basic", filename);
                if (File.Exists(catalogPath))
                {
                    return catalogPath;
                }

                return jsonPath;
            }

            current = current.Parent;
        }

        return null;
    }
}
