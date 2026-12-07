using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Converts <see cref="SendA2uiToClientToolset"/> tool result dictionaries into <see cref="A2uiDataPart"/> objects.
/// </summary>
public static class ToolToPartConverter
{
    /// <summary>Converts all A2UI messages found in <paramref name="toolResult"/> into <see cref="A2uiDataPart"/> items.</summary>
    public static IReadOnlyList<A2uiDataPart> ConvertFromToolResultParts(
        IReadOnlyDictionary<string, object> toolResult,
        A2uiVersion? version = null)
    {
        ArgumentNullException.ThrowIfNull(toolResult);

        if (!toolResult.TryGetValue(SendA2uiToClientToolset.ValidatedA2uiJsonKey, out var payload))
        {
            return [];
        }

        var nodes = ToJsonNodes(payload);
        if (nodes.Count == 0)
        {
            return [];
        }

        var parts = new List<A2uiDataPart>(nodes.Count);
        foreach (var node in nodes)
        {
            parts.Add(A2uiA2a.CreateA2uiPart(node, version));
        }

        return parts;
    }

    /// <summary>Converts the first A2UI message found in <paramref name="toolResult"/>, or returns <see langword="null"/>.</summary>
    public static A2uiDataPart? ConvertFromToolResult(
        IReadOnlyDictionary<string, object> toolResult,
        A2uiVersion? version = null)
    {
        var parts = ConvertFromToolResultParts(toolResult, version);
        return parts.Count > 0 ? parts[0] : null;
    }

    private static IReadOnlyList<JsonNode> ToJsonNodes(object payload)
    {
        var node = ToJsonNode(payload);
        if (node is JsonArray arr)
        {
            return arr.OfType<JsonObject>().Select(item => (JsonNode)item.DeepClone()).ToList();
        }

        return [node];
    }

    private static JsonNode ToJsonNode(object payload) =>
        payload switch
        {
            JsonNode node => node.DeepClone(),
            JsonElement element => JsonNode.Parse(element.GetRawText())
                ?? throw new InvalidOperationException("Tool payload JSON was empty."),
            string json when !string.IsNullOrWhiteSpace(json) => JsonNode.Parse(json)
                ?? throw new InvalidOperationException("Tool payload JSON was empty."),
            _ => throw new InvalidOperationException(
                $"Tool payload must be a JSON value. Received '{payload.GetType().Name}'."),
        };
}
