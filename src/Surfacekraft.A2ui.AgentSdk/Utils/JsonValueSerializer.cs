using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// AOT-safe serializer for common CLR primitives, JSON nodes, dictionaries, and sequences
/// shared by tree/macro component flatteners.
/// </summary>
internal static class JsonValueSerializer
{
    public static JsonNode? SerializeCommon(object value, Func<object?, JsonNode?> serializeElement)
    {
        if (TrySerializeScalar(value, out var scalar))
        {
            return scalar;
        }

        return value switch
        {
            IDictionary<string, object?> typedDict => SerializeDictionary(typedDict, serializeElement),
            IReadOnlyDictionary<string, object?> roDict => SerializeDictionary(roDict, serializeElement),
            IDictionary dict => SerializeNonGenericDictionary(dict, serializeElement),
            IEnumerable seq => SerializeSequence(seq, serializeElement),
            _ => SerializeArbitraryObjectFallback(value),
        };
    }

    private static bool TrySerializeScalar(object value, out JsonNode? node)
    {
        switch (value)
        {
            case JsonNode jsonNode:
                node = jsonNode.DeepClone();
                return true;
            case JsonElement jsonElement:
                node = JsonNode.Parse(jsonElement.GetRawText());
                return true;
            case string s:
                node = JsonValue.Create(s);
                return true;
            case bool b:
                node = JsonValue.Create(b);
                return true;
            case Guid guid:
                node = JsonValue.Create(guid);
                return true;
            case DateTimeOffset dto:
                node = JsonValue.Create(dto);
                return true;
            case DateTime dt:
                node = JsonValue.Create(dt);
                return true;
            case Uri uri:
                node = JsonValue.Create(uri.OriginalString);
                return true;
            case Enum enumVal:
                node = JsonValue.Create(enumVal.ToString());
                return true;
            default:
                return TrySerializeNumber(value, out node);
        }
    }

    private static bool TrySerializeNumber(object value, out JsonNode? node)
    {
        switch (value)
        {
            case int i:
                node = JsonValue.Create(i);
                return true;
            case long l:
                node = JsonValue.Create(l);
                return true;
            case double d:
                node = JsonValue.Create(d);
                return true;
            case float f:
                node = JsonValue.Create(f);
                return true;
            case decimal dec:
                node = JsonValue.Create(dec);
                return true;
            case short sh:
                node = JsonValue.Create(sh);
                return true;
            case ushort ush:
                node = JsonValue.Create(ush);
                return true;
            case uint ui:
                node = JsonValue.Create(ui);
                return true;
            case ulong ul:
                node = JsonValue.Create(ul);
                return true;
            case byte by:
                node = JsonValue.Create(by);
                return true;
            case sbyte sby:
                node = JsonValue.Create(sby);
                return true;
            default:
                node = null;
                return false;
        }
    }

    private static JsonObject SerializeDictionary(
        IEnumerable<KeyValuePair<string, object?>> entries,
        Func<object?, JsonNode?> serializeElement)
    {
        var obj = new JsonObject();
        foreach (var (k, v) in entries)
        {
            obj[k] = serializeElement(v);
        }

        return obj;
    }

    private static JsonObject SerializeNonGenericDictionary(
        IDictionary dict,
        Func<object?, JsonNode?> serializeElement)
    {
        var obj = new JsonObject();
        foreach (DictionaryEntry entry in dict)
        {
            var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty;
            obj[key] = serializeElement(entry.Value);
        }

        return obj;
    }

    private static JsonArray SerializeSequence(
        IEnumerable seq,
        Func<object?, JsonNode?> serializeElement)
    {
        var arr = new JsonArray();
        foreach (var item in seq)
        {
            arr.Add(serializeElement(item));
        }

        return arr;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "All A2UI AST nodes, models, JsonNodes, primitives, dictionaries, and sequences are serialized without reflection above; this fallback is only reached if a caller supplies an untyped user POCO.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "All A2UI AST nodes, models, JsonNodes, primitives, dictionaries, and sequences are serialized without dynamic code above; this fallback is only reached if a caller supplies an untyped user POCO.")]
    private static JsonNode? SerializeArbitraryObjectFallback(object value) =>
        JsonSerializer.SerializeToNode(value);
}
