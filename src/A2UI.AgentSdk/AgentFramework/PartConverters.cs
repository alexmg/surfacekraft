using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.AgentSdk.A2A;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Parser;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.AgentFramework;

public static class ToolToPartConverter
{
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

public sealed class TextToPartConverter
{
    private readonly A2uiVersion? _version;
    private readonly A2uiStreamParser _streamParser;

    public TextToPartConverter(A2uiCatalog? catalog = null, A2uiVersion? version = null)
    {
        _version = version ?? catalog?.Version;
        _streamParser = A2uiStreamParser.Create(catalog);
    }

    public IReadOnlyList<A2uiDataPart> ConvertText(string content, A2uiValidator? validator = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        var responseParts = A2UI.AgentSdk.Parser.Parser.ParseResponseToParts(content, validator);
        return ConvertResponseParts(responseParts);
    }

    public IReadOnlyList<A2uiDataPart> ProcessChunk(string chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        var responseParts = _streamParser.ProcessChunk(chunk);
        return ConvertResponseParts(responseParts);
    }

    private IReadOnlyList<A2uiDataPart> ConvertResponseParts(IReadOnlyList<ResponsePart> responseParts)
    {
        var output = new List<A2uiDataPart>();
        foreach (var part in responseParts)
        {
            if (part.A2uiJson is not { Count: > 0 } payload)
            {
                continue;
            }

            foreach (var message in payload.OfType<JsonObject>())
            {
                output.Add(A2uiA2a.CreateA2uiPart(message, _version));
            }
        }

        return output;
    }
}
