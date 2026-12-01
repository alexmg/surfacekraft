using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.A2A;

public sealed record A2uiDataPart(JsonNode Data, IReadOnlyDictionary<string, object> Metadata);
