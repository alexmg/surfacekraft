using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2UI.AgentSdk.Core;

namespace A2UI.AgentSdk.Schema;

public sealed class A2uiCatalog(
    A2uiVersion version,
    string name,
    JsonObject serverToClientSchema,
    JsonObject commonTypesSchema,
    JsonObject catalogSchema,
    IReadOnlyList<string>? customCuttableKeys = null)
{
    public A2uiVersion Version { get; } = version;
    public string Name { get; } = name;
    public JsonObject ServerToClientSchema { get; } = (JsonObject)serverToClientSchema.DeepClone();
    public JsonObject CommonTypesSchema { get; } = (JsonObject)commonTypesSchema.DeepClone();
    public JsonObject CatalogSchema { get; } = (JsonObject)catalogSchema.DeepClone();
    public IReadOnlyList<string> CustomCuttableKeys { get; } = customCuttableKeys is null ? [] : customCuttableKeys.ToArray();

    public string CatalogId =>
        CatalogSchema[A2uiConstants.CatalogIdKey]?.GetValue<string>()
            ?? throw new InvalidOperationException($"Catalog '{Name}' missing catalogId.");

    public A2uiValidator Validator => new(this);

    public A2uiCatalog WithPruning(
        IReadOnlyList<string>? allowedComponents = null,
        IReadOnlyList<string>? allowedMessages = null)
    {
        var result = this;
        if (allowedComponents is { Count: > 0 })
        {
            result = result.WithPrunedComponents(allowedComponents);
        }

        if (allowedMessages is { Count: > 0 })
        {
            result = result.WithPrunedMessages(allowedMessages);
        }

        return result.WithPrunedCommonTypes();
    }

    public string RenderAsLlmInstructions()
    {
        var compact = new JsonSerializerOptions { WriteIndented = false };
        var sb = new StringBuilder();
        sb.AppendLine(A2uiConstants.A2uiSchemaBlockStart);
        sb.AppendLine();
        sb.AppendLine("### Server To Client Schema:");
        sb.AppendLine(JsonSerializer.Serialize(ServerToClientSchema, compact));
        if (CommonTypesSchema["$defs"] is JsonObject defs && defs.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("### Common Types Schema:");
            sb.AppendLine(JsonSerializer.Serialize(CommonTypesSchema, compact));
        }

        sb.AppendLine();
        sb.AppendLine("### Catalog Schema:");
        sb.AppendLine(JsonSerializer.Serialize(CatalogSchema, compact));
        sb.AppendLine();
        sb.Append(A2uiConstants.A2uiSchemaBlockEnd);
        return sb.ToString();
    }

    public string LoadExamples(string? path, bool validate = false)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        var files = ResolveExampleFiles(path).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        if (files.Count == 0)
        {
            return string.Empty;
        }

        var merged = new List<string>();
        foreach (var file in files)
        {
            if (!File.Exists(file))
            {
                continue;
            }

            var content = File.ReadAllText(file);
            if (validate)
            {
                try
                {
                    Validator.Validate(JsonNode.Parse(content) ?? throw new InvalidOperationException("Invalid JSON example."));
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"Failed to validate example {file}: {ex.Message}", ex);
                }
            }

            var basename = Path.GetFileNameWithoutExtension(file);
            merged.Add($"---BEGIN {basename}---\n{content}\n---END {basename}---");
        }

        return string.Join("\n\n", merged);
    }

    private A2uiCatalog WithPrunedComponents(IReadOnlyList<string> allowedComponents)
    {
        var schema = (JsonObject)CatalogSchema.DeepClone();
        if (schema[A2uiConstants.CatalogComponentsKey] is JsonObject components)
        {
            var pruned = new JsonObject();
            foreach (var component in allowedComponents)
            {
                if (components[component] is not null)
                {
                    pruned[component] = components[component]!.DeepClone();
                }
            }

            schema[A2uiConstants.CatalogComponentsKey] = pruned;
        }

        if (schema["$defs"] is JsonObject defs &&
            defs["anyComponent"] is JsonObject anyComponent &&
            anyComponent["oneOf"] is JsonArray oneOf)
        {
            var filtered = new JsonArray();
            foreach (var item in oneOf)
            {
                var reference = item?["$ref"]?.GetValue<string>();
                if (reference is null || !reference.StartsWith($"#/{A2uiConstants.CatalogComponentsKey}/", StringComparison.Ordinal))
                {
                    if (item is not null)
                    {
                        filtered.Add(item.DeepClone());
                    }

                    continue;
                }

                var name = reference.Split('/').Last();
                if (allowedComponents.Contains(name))
                {
                    filtered.Add(item!.DeepClone());
                }
            }

            anyComponent["oneOf"] = filtered;
        }

        return new A2uiCatalog(Version, Name, ServerToClientSchema, CommonTypesSchema, schema, CustomCuttableKeys);
    }

    private A2uiCatalog WithPrunedMessages(IReadOnlyList<string> allowedMessages)
    {
        var s2c = (JsonObject)ServerToClientSchema.DeepClone();
        if (Version == A2uiVersion.V08)
        {
            if (s2c["properties"] is JsonObject properties)
            {
                var pruned = new JsonObject();
                foreach (var message in allowedMessages)
                {
                    if (properties[message] is not null)
                    {
                        pruned[message] = properties[message]!.DeepClone();
                    }
                }

                s2c["properties"] = pruned;
            }
        }
        else
        {
            if (s2c["oneOf"] is JsonArray oneOf)
            {
                var filtered = new JsonArray();
                foreach (var item in oneOf)
                {
                    var reference = item?["$ref"]?.GetValue<string>();
                    if (reference is null || !reference.StartsWith("#/$defs/", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var name = reference.Split('/').Last();
                    if (allowedMessages.Contains(name))
                    {
                        filtered.Add(item!.DeepClone());
                    }
                }

                s2c["oneOf"] = filtered;
            }

            if (s2c["$defs"] is JsonObject defs)
            {
                var prunedDefs = new JsonObject();
                foreach (var message in allowedMessages)
                {
                    if (defs[message] is not null)
                    {
                        prunedDefs[message] = defs[message]!.DeepClone();
                    }
                }

                s2c["$defs"] = prunedDefs;
            }
        }

        return new A2uiCatalog(Version, Name, s2c, CommonTypesSchema, CatalogSchema, CustomCuttableKeys);
    }

    private A2uiCatalog WithPrunedCommonTypes()
    {
        if (CommonTypesSchema["$defs"] is not JsonObject commonDefs)
        {
            return this;
        }

        var refs = new HashSet<string>(StringComparer.Ordinal);
        CollectRefs(CatalogSchema, refs);
        CollectRefs(ServerToClientSchema, refs);

        var roots = refs
            .Where(r => r.StartsWith("common_types.json#/$defs/", StringComparison.Ordinal))
            .Select(r => r.Split("#/$defs/").Last())
            .ToHashSet(StringComparer.Ordinal);

        var prunedDefs = new JsonObject();
        foreach (var root in roots)
        {
            if (commonDefs[root] is not null)
            {
                prunedDefs[root] = commonDefs[root]!.DeepClone();
            }
        }

        var common = (JsonObject)CommonTypesSchema.DeepClone();
        common["$defs"] = prunedDefs;
        return new A2uiCatalog(Version, Name, ServerToClientSchema, common, CatalogSchema, CustomCuttableKeys);
    }

    private static void CollectRefs(JsonNode? node, ISet<string> refs)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var kv in obj)
                {
                    if (kv.Key == "$ref" && kv.Value is JsonValue value && value.TryGetValue<string>(out var reference))
                    {
                        refs.Add(reference);
                    }
                    else
                    {
                        CollectRefs(kv.Value, refs);
                    }
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    CollectRefs(item, refs);
                }

                break;
        }
    }

    private static IEnumerable<string> ResolveExampleFiles(string path)
    {
        if (Directory.Exists(path))
        {
            return Directory.GetFiles(path, "*.json", SearchOption.TopDirectoryOnly);
        }

        if (!ContainsGlob(path))
        {
            return File.Exists(path) ? [path] : [];
        }

        var fullPattern = Path.GetFullPath(path);
        var root = GetGlobRoot(fullPattern);
        if (!Directory.Exists(root))
        {
            return [];
        }

        var regex = GlobToRegex(fullPattern.Replace('\\', '/'));
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(file => regex.IsMatch(file.Replace('\\', '/')));
    }

    private static bool ContainsGlob(string value) => value.IndexOfAny(['*', '?', '[', ']']) >= 0;

    private static string GetGlobRoot(string pattern)
    {
        var firstWildcard = pattern.IndexOfAny(['*', '?', '[']);
        if (firstWildcard < 0)
        {
            return Path.GetDirectoryName(pattern) ?? Directory.GetCurrentDirectory();
        }

        var prefix = pattern[..firstWildcard];
        var index = Math.Max(prefix.LastIndexOf('\\'), prefix.LastIndexOf('/'));
        if (index <= 0)
        {
            return Path.GetPathRoot(pattern) ?? Directory.GetCurrentDirectory();
        }

        return prefix[..index];
    }

    private static Regex GlobToRegex(string pattern)
    {
        var escaped = Regex.Escape(pattern);
        escaped = escaped.Replace(@"\*\*", "###DOUBLESTAR###");
        escaped = escaped.Replace(@"\*", @"[^/\\]*");
        escaped = escaped.Replace(@"\?", @"[^/\\]");
        escaped = escaped.Replace("###DOUBLESTAR###", ".*");
        return new Regex($"^{escaped}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    }
}
