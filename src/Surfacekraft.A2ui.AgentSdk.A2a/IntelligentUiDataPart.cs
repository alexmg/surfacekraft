using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.A2a;

/// <summary>
/// Represents an A2A <c>DataPart</c> carrying an Open Intelligent UI (<c>open-generative-ui</c>) JSON payload and MIME metadata.
/// </summary>
/// <param name="Data">The cloned Intelligent UI widget payload JSON node.</param>
/// <param name="Metadata">Part metadata containing the Intelligent UI MIME type and optional widget ID.</param>
public sealed record IntelligentUiDataPart(JsonNode Data, IReadOnlyDictionary<string, object> Metadata);
