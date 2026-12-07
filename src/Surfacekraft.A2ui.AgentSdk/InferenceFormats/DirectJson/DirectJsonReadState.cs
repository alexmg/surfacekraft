using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;

internal sealed class DirectJsonReadState
{
    public Dictionary<int, (JsonNode Value, int End)> Closed { get; } = new();
    public Dictionary<int, (List<JsonNode?> Items, int Resume)> Open { get; } = new();
    public (List<(JsonNode? Message, bool Closed)> Messages, int Resume)? Messages { get; set; }
}
