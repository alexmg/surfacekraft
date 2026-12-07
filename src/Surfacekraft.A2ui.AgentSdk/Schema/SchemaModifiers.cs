using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Built-in schema transformation helpers for modifying A2UI JSON schemas.
/// </summary>
public static class SchemaModifiers
{
    /// <summary>
    /// Returns a clone of <paramref name="schema"/> with <c>"additionalProperties": false</c> constraints removed recursively.
    /// </summary>
    public static JsonObject RemoveStrictValidation(JsonObject schema) =>
        (JsonObject)RemoveStrictValidationNode(schema.DeepClone()!);

    private static JsonNode RemoveStrictValidationNode(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
            {
                var result = new JsonObject();
                foreach (var kv in obj)
                {
                    if (kv.Key == "additionalProperties" && kv.Value is JsonValue v && v.TryGetValue<bool>(out var boolVal) && !boolVal)
                    {
                        continue;
                    }

                    result[kv.Key] = kv.Value is null ? null : RemoveStrictValidationNode(kv.Value);
                }

                return result;
            }
            case JsonArray array:
            {
                var result = new JsonArray();
                foreach (var item in array)
                {
                    result.Add(item is null ? null : RemoveStrictValidationNode(item));
                }

                return result;
            }
            default:
                return node.DeepClone();
        }
    }
}
