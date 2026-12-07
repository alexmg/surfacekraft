using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.A2a;

/// <summary>
/// Represents an A2A <c>DataPart</c> carrying an A2UI JSON payload and its MIME metadata.
/// </summary>
/// <param name="Data">The cloned A2UI JSON message or payload node.</param>
/// <param name="Metadata">Part metadata containing the A2UI MIME type entry.</param>
public sealed record A2uiDataPart(JsonNode Data, IReadOnlyDictionary<string, object> Metadata);
