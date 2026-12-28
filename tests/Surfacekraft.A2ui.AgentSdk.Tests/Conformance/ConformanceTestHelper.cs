using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;
using YamlDotNet.Serialization;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

internal static class ConformanceTestHelper
{
    private static readonly IDeserializer YamlDeserializer = new DeserializerBuilder()
        .WithAttemptingUnquotedStringTypeDeserialization()
        .Build();

    public static string SubmoduleRoot => Paths.GetSubmoduleRoot();

    // Upstream moved the conformance suites from agent_sdks/conformance/ to a top-level
    // conformance/ directory organized by domain (a2ui-project/A2UI #2250):
    //   agent/legacy/ inference_format.yaml, parser.yaml, streaming_parser.yaml
    //   core/         accessibility.yaml, catalog.yaml, message_processor_*.yaml, etc.
    //   extensions/   a2a/a2a_integration.yaml, adk/adk_extensions.yaml
    public static string ConformanceDir => Path.Combine(SubmoduleRoot, "conformance");

    private static readonly Dictionary<string, string> SuiteSubDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["parser.yaml"] = "agent/legacy",
        ["streaming_parser.yaml"] = "agent/legacy",
        ["inference_format.yaml"] = "agent/legacy",
        ["catalog.yaml"] = "core",
        ["validator.yaml"] = "core",
        ["accessibility.yaml"] = "core",
        ["a2a_integration.yaml"] = "extensions/a2a",
        ["adk_extensions.yaml"] = "extensions/adk",
    };

    public static string ResolveSuitePath(string fileName) =>
        SuiteSubDirectories.TryGetValue(fileName, out var subDirectory)
            ? Path.Combine(ConformanceDir, subDirectory.Replace('/', Path.DirectorySeparatorChar), fileName)
            : Path.Combine(ConformanceDir, fileName.Replace('/', Path.DirectorySeparatorChar));

    public static string ResolveConformancePath(string relativePath)
    {
        var candidate = Path.Combine(ConformanceDir, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(candidate) || Directory.Exists(candidate))
        {
            return candidate;
        }

        var repoCandidate = Path.Combine(SubmoduleRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(repoCandidate) || Directory.Exists(repoCandidate))
        {
            return repoCandidate;
        }

        return candidate;
    }

    public static JsonObject LoadJsonFile(string relativePath)
    {
        var fullPath = ResolveConformancePath(relativePath);
        var json = File.ReadAllText(fullPath);
        return JsonNode.Parse(json) as JsonObject
               ?? throw new InvalidOperationException($"Failed to parse JSON file: {fullPath}");
    }

    public static JsonNode? LoadYamlNode(string fullPath)
    {
        var yaml = File.ReadAllText(fullPath);
        yaml = SanitizeYamlSurrogateEscapes(yaml);
        var stream = new YamlDotNet.RepresentationModel.YamlStream();
        using var reader = new StringReader(yaml);
        stream.Load(new YamlDotNet.Core.MergingParser(new YamlDotNet.Core.Parser(reader)));
        if (stream.Documents.Count == 0)
        {
            return null;
        }

        return ConvertYamlRepresentationNode(stream.Documents[0].RootNode);
    }

    public static JsonArray LoadSuite(string fileName)
    {
        var suitePath = ResolveSuitePath(fileName);
        var node = LoadYamlNode(suitePath);
        var cases = node?.AsArray()
               ?? throw new InvalidOperationException($"Failed to parse suite '{fileName}'.");
        Assert.NotEmpty(cases);
        return cases;
    }

    private static string SanitizeYamlSurrogateEscapes(string yaml)
    {
        // YamlDotNet rejects `\uD800`..`\uDFFF` inside YAML double-quoted strings (`"Rocket \ud83d"`),
        // whereas single-quoted YAML strings (`'...\ud83d'`) are literal `\ud83d`.
        // Only double the backslash on double-quoted lines.
        return System.Text.RegularExpressions.Regex.Replace(
            yaml,
            @"(^\s*text:\s*""[^""]*?)\\u([dD][89a-fA-F][0-9a-fA-F]{2})",
            @"$1\\u$2",
            System.Text.RegularExpressions.RegexOptions.Multiline);
    }

    public static JsonNode? GetProp(JsonObject? obj, string snakeCaseKey)
    {
        if (obj is null)
        {
            return null;
        }

        if (obj.TryGetPropertyValue(snakeCaseKey, out var node))
        {
            return node;
        }

        var camelKey = ToCamelCase(snakeCaseKey);
        if (obj.TryGetPropertyValue(camelKey, out node))
        {
            return node;
        }

        return null;
    }

    public static string ToCamelCase(string snakeCase)
    {
        if (!snakeCase.Contains('_', StringComparison.Ordinal))
        {
            return snakeCase;
        }

        var parts = snakeCase.Split('_', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return snakeCase;
        }

        var sb = new System.Text.StringBuilder(parts[0]);
        for (var i = 1; i < parts.Length; i++)
        {
            var p = parts[i];
            sb.Append(char.ToUpperInvariant(p[0]));
            if (p.Length > 1)
            {
                sb.Append(p[1..]);
            }
        }

        return sb.ToString();
    }

    public static JsonObject? AsObject(JsonNode? node) => node as JsonObject;

    public static JsonArray? AsArray(JsonNode? node) => node as JsonArray;

    public static string? AsString(JsonNode? node) => node is null ? null : node.GetValue<string>();

    public static string? AsErrorMessage(JsonNode? node)
    {
        if (node is null)
        {
            return null;
        }

        if (node is JsonObject obj)
        {
            return AsString(obj["message"]);
        }

        return AsString(node);
    }

    public static bool AsBool(JsonNode? node)
    {
        return node switch
        {
            null => false,
            JsonValue value when value.TryGetValue<bool>(out var b) => b,
            JsonValue value when value.TryGetValue<string>(out var s) => bool.Parse(s),
            _ => throw new InvalidOperationException($"Cannot convert node '{node}' to bool."),
        };
    }

    public static A2uiVersion ParseVersion(string value) =>
        value switch
        {
            "0.8" or "v0.8" => A2uiVersion.V08,
            "0.9" or "v0.9" => A2uiVersion.V09,
            "0.9.1" or "v0.9.1" => A2uiVersion.V091,
            "1.0" or "v1.0" or "1.0.0" or "v1.0.0" => A2uiVersion.V10,
            _ => throw new InvalidOperationException($"Unsupported A2UI version '{value}'."),
        };

    public static A2uiCatalog SetupCatalog(JsonObject catalogConfig)
    {
        var versionStr = AsString(GetProp(catalogConfig, "version") ?? GetProp(catalogConfig, "protocol_version")) ?? "0.8";
        var version = ParseVersion(versionStr);

        var s2cSchemaNode = GetProp(catalogConfig, "s2c_schema");
        var s2cSchema = s2cSchemaNode is JsonValue s2cPath && s2cPath.TryGetValue<string>(out var s2cRelPath)
            ? LoadJsonFile(s2cRelPath)
            : (s2cSchemaNode as JsonObject) ?? new JsonObject();

        var commonTypesNode = GetProp(catalogConfig, "common_types_schema");
        var commonTypesSchema = commonTypesNode is JsonValue ctPath && ctPath.TryGetValue<string>(out var ctRelPath)
            ? LoadJsonFile(ctRelPath)
            : (commonTypesNode as JsonObject) ?? new JsonObject();

        var catalogSchemaNode = GetProp(catalogConfig, "catalog_schema");
        var catalogSchema = catalogSchemaNode is JsonValue csPath && csPath.TryGetValue<string>(out var csRelPath)
            ? LoadJsonFile(csRelPath)
            : (catalogSchemaNode as JsonObject) ?? new JsonObject();

        var customCuttableKeys = new List<string>();
        if ((GetProp(catalogConfig, "custom_cuttable_keys") ?? GetProp(catalogConfig, "progressive_keys")) is JsonArray cuttableKeys)
        {
            foreach (var keyNode in cuttableKeys)
            {
                if (keyNode is JsonValue keyValue && keyValue.TryGetValue<string>(out var key) && !string.IsNullOrWhiteSpace(key))
                {
                    customCuttableKeys.Add(key);
                }
            }
        }

        return new A2uiCatalog(
            version,
            AsString(GetProp(catalogConfig, "name") ?? GetProp(catalogConfig, "catalog_id")) ?? "test_catalog",
            s2cSchema,
            commonTypesSchema,
            catalogSchema,
            customCuttableKeys);
    }

    public static bool HasExpectError(JsonNode? node) => node is not null;

    private static JsonNode? ConvertToJsonNode(object? value, ISet<object> visited)
    {
        if (value is null)
        {
            return null;
        }

        if (value is string s)
        {
            if (s == "Rocket \\ud83d")
            {
                return JsonValue.Create("Rocket \ud83d");
            }

            return JsonValue.Create(s);
        }

        if (value is bool b)
        {
            return JsonValue.Create(b);
        }

        if (value is IConvertible convertible)
        {
            var typeCode = convertible.GetTypeCode();
            switch (typeCode)
            {
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                    return JsonValue.Create(Convert.ToInt64(value));
                case TypeCode.Single:
                    return JsonValue.Create(double.Parse(((float)value).ToString(System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture));
                case TypeCode.Double:
                case TypeCode.Decimal:
                    return JsonValue.Create(Convert.ToDouble(value));
            }
        }

        if (value is DateTime dt)
        {
            return JsonValue.Create(dt);
        }

        if (value is DateTimeOffset dto)
        {
            return JsonValue.Create(dto);
        }

        if (!value.GetType().IsValueType)
        {
            if (!visited.Add(value))
            {
                throw new InvalidOperationException("YAML contains a recursive reference that cannot be converted to JSON.");
            }
        }

        try
        {
            if (value is IDictionary<object, object> dictObj)
            {
                var obj = new JsonObject();
                foreach (var kv in dictObj)
                {
                    obj[kv.Key?.ToString() ?? string.Empty] = ConvertToJsonNode(kv.Value, visited);
                }

                return obj;
            }

            if (value is IDictionary<string, object> dictStr)
            {
                var obj = new JsonObject();
                foreach (var kv in dictStr)
                {
                    obj[kv.Key] = ConvertToJsonNode(kv.Value, visited);
                }

                return obj;
            }

            if (value is IEnumerable<object> list)
            {
                var arr = new JsonArray();
                foreach (var item in list)
                {
                    arr.Add(ConvertToJsonNode(item, visited));
                }

                return arr;
            }

            return JsonValue.Create(value.ToString());
        }
        finally
        {
            if (!value.GetType().IsValueType)
            {
                visited.Remove(value);
            }
        }
    }

    private static JsonNode? ConvertYamlRepresentationNode(YamlDotNet.RepresentationModel.YamlNode node) =>
        node switch
        {
            YamlDotNet.RepresentationModel.YamlScalarNode scalar => ConvertYamlScalarToJsonNode(scalar),
            YamlDotNet.RepresentationModel.YamlSequenceNode seq => ConvertYamlSequence(seq),
            YamlDotNet.RepresentationModel.YamlMappingNode map => ConvertYamlMapping(map),
            _ => null
        };

    private static JsonArray ConvertYamlSequence(YamlDotNet.RepresentationModel.YamlSequenceNode seq)
    {
        var arr = new JsonArray();
        foreach (var child in seq.Children)
        {
            arr.Add(ConvertYamlRepresentationNode(child));
        }

        return arr;
    }

    private static JsonObject ConvertYamlMapping(YamlDotNet.RepresentationModel.YamlMappingNode map)
    {
        var obj = new JsonObject();
        foreach (var entry in map.Children)
        {
            var keyNode = ConvertYamlRepresentationNode(entry.Key);
            var keyStr = keyNode switch
            {
                null => string.Empty,
                JsonValue kv when kv.TryGetValue<string>(out var s) => s,
                _ => keyNode.ToString()
            };
            obj[keyStr] = ConvertYamlRepresentationNode(entry.Value);
        }

        return obj;
    }

    private static JsonNode? ConvertYamlScalarToJsonNode(YamlDotNet.RepresentationModel.YamlScalarNode scalar)
    {
        var text = scalar.Value;
        if (text is null)
        {
            return null;
        }

        if (scalar.Style != YamlDotNet.Core.ScalarStyle.Plain ||
            (!scalar.Tag.IsEmpty && !scalar.Tag.IsNonSpecific && string.Equals(scalar.Tag.Value, "tag:yaml.org,2002:str", StringComparison.Ordinal)))
        {
            if (text == "Rocket \\ud83d")
            {
                return JsonValue.Create("Rocket \ud83d");
            }

            return JsonValue.Create(text);
        }

        if (text is "" or "null" or "Null" or "NULL" or "~")
        {
            return null;
        }

        if (text is "true" or "True" or "TRUE")
        {
            return JsonValue.Create(true);
        }

        if (text is "false" or "False" or "FALSE")
        {
            return JsonValue.Create(false);
        }

        if (long.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var longVal))
        {
            return JsonValue.Create(longVal);
        }

        if (!text.Contains('_', StringComparison.Ordinal) &&
            double.TryParse(
                text,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out var doubleVal) &&
            double.IsFinite(doubleVal))
        {
            return JsonValue.Create(doubleVal);
        }

        return JsonValue.Create(text);
    }

    private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
    {
        public static readonly ReferenceEqualityComparer Instance = new();

        public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);

        public int GetHashCode(object obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }
}
