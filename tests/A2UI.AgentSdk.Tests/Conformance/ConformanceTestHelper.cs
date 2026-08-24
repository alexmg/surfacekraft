using System.Text.Json.Nodes;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Schema;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace A2UI.AgentSdk.Tests.Conformance;

internal static class ConformanceTestHelper
{
    private static readonly IDeserializer YamlDeserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .WithAttemptingUnquotedStringTypeDeserialization()
        .Build();

    public static string SubmoduleRoot => Paths.GetSubmoduleRoot();

    // Upstream moved the conformance suites from agent_sdks/conformance/ to a top-level
    // conformance/ directory organized by domain (a2ui-project/A2UI #2250):
    //   agent/       inference_format.yaml, parser.yaml, streaming_parser.yaml
    //   core/        accessibility.yaml, catalog.yaml, validator.yaml
    //   extensions/  a2a/a2a_integration.yaml, adk/adk_extensions.yaml
    public static string ConformanceDir => Path.Combine(SubmoduleRoot, "conformance");

    private static readonly Dictionary<string, string> SuiteSubDirectories = new()
    {
        ["parser.yaml"] = "agent",
        ["streaming_parser.yaml"] = "agent",
        ["inference_format.yaml"] = "agent",
        ["catalog.yaml"] = "core",
        ["validator.yaml"] = "core",
        ["accessibility.yaml"] = "core",
        ["a2a_integration.yaml"] = "extensions/a2a",
        ["adk_extensions.yaml"] = "extensions/adk",
    };

    public static string ResolveSuitePath(string fileName) =>
        SuiteSubDirectories.TryGetValue(fileName, out var subDirectory)
            ? Path.Combine(ConformanceDir, subDirectory.Replace('/', Path.DirectorySeparatorChar), fileName)
            : Path.Combine(ConformanceDir, fileName);

    public static string ResolveConformancePath(string relativePath) =>
        Path.Combine(ConformanceDir, relativePath.Replace('/', Path.DirectorySeparatorChar));

    public static JsonObject LoadJsonFile(string relativePath)
    {
        var fullPath = ResolveConformancePath(relativePath);
        var json = File.ReadAllText(fullPath);
        return JsonNode.Parse(json) as JsonObject
               ?? throw new InvalidOperationException($"Failed to parse JSON file: {fullPath}");
    }

    public static JsonArray LoadSuite(string fileName)
    {
        var suitePath = ResolveSuitePath(fileName);
        var yaml = File.ReadAllText(suitePath);
        var deserialized = YamlDeserializer.Deserialize<object>(yaml);
        var node = ConvertToJsonNode(deserialized, new HashSet<object>(ReferenceEqualityComparer.Instance));
        return node?.AsArray()
               ?? throw new InvalidOperationException($"Failed to parse suite '{fileName}'.");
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
            "0.8" => A2uiVersion.V08,
            "0.9" => A2uiVersion.V09,
            "0.9.1" => A2uiVersion.V091,
            _ => throw new InvalidOperationException($"Unsupported A2UI version '{value}'."),
        };

    public static A2uiCatalog SetupCatalog(JsonObject catalogConfig)
    {
        var version = ParseVersion(AsString(catalogConfig["version"]) ?? "0.8");

        var s2cSchemaNode = catalogConfig["s2c_schema"];
        var s2cSchema = s2cSchemaNode is JsonValue s2cPath && s2cPath.TryGetValue<string>(out var s2cRelPath)
            ? LoadJsonFile(s2cRelPath)
            : (s2cSchemaNode as JsonObject) ?? new JsonObject();

        var commonTypesNode = catalogConfig["common_types_schema"];
        var commonTypesSchema = commonTypesNode is JsonValue ctPath && ctPath.TryGetValue<string>(out var ctRelPath)
            ? LoadJsonFile(ctRelPath)
            : (commonTypesNode as JsonObject) ?? new JsonObject();

        var catalogSchemaNode = catalogConfig["catalog_schema"];
        var catalogSchema = catalogSchemaNode is JsonValue csPath && csPath.TryGetValue<string>(out var csRelPath)
            ? LoadJsonFile(csRelPath)
            : (catalogSchemaNode as JsonObject) ?? new JsonObject();

        var customCuttableKeys = new List<string>();
        if (catalogConfig["custom_cuttable_keys"] is JsonArray cuttableKeys)
        {
            foreach (var keyNode in cuttableKeys)
            {
                if (keyNode is JsonValue keyValue && keyValue.TryGetValue<string>(out var key) && !string.IsNullOrWhiteSpace(key))
                {
                    customCuttableKeys.Add(key);
                }
            }
        }

        return new A2uiCatalog(version, AsString(catalogConfig["name"]) ?? "test_catalog", s2cSchema, commonTypesSchema, catalogSchema, customCuttableKeys);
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

    private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
    {
        public static readonly ReferenceEqualityComparer Instance = new();

        public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);

        public int GetHashCode(object obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }
}
