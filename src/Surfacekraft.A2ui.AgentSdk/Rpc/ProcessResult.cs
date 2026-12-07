using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Rpc;

/// <summary>
/// Result returned when processing an inbound renderer-to-agent message.
/// </summary>
/// <param name="Handled">Whether a registered handler processed the message.</param>
/// <param name="Replies">Any outbound reply messages produced while processing the message.</param>
public sealed record ProcessResult(
    bool Handled,
    IReadOnlyList<JsonObject> Replies);
