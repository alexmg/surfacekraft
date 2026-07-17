using System.Text.Json.Nodes;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace A2UI.AgentSdk.Tests.Conformance;

internal static class ConformanceTestHelper
{
    private static readonly IDeserializer YamlDeserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .Build();

    private static readonly ISerializer JsonSerializer = new SerializerBuilder()
        .JsonCompatible()
        .Build();

    public static string SubmoduleRoot => Paths.GetSubmoduleRoot();

    public static string ConformanceDir => Path.Combine(SubmoduleRoot, "agent_sdks", "conformance");

    public static JsonArray LoadSuite(string fileName)
    {
        var suitePath = Path.Combine(ConformanceDir, "suites", fileName);
        var yaml = File.ReadAllText(suitePath);
        var deserialized = YamlDeserializer.Deserialize<object>(yaml);
        var json = JsonSerializer.Serialize(deserialized);
        return JsonNode.Parse(json)?.AsArray()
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
}
