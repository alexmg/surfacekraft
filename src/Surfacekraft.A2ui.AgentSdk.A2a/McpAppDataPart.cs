using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.A2a;

/// <summary>
/// Represents an A2A <c>DataPart</c> carrying an MCP Apps (SEP-1865) JSON payload and MIME metadata.
/// </summary>
/// <param name="Data">The cloned MCP App invocation/resource JSON node.</param>
/// <param name="Metadata">Part metadata containing the MCP Apps MIME type and optional app ID.</param>
public sealed record McpAppDataPart(JsonNode Data, IReadOnlyDictionary<string, object> Metadata);
