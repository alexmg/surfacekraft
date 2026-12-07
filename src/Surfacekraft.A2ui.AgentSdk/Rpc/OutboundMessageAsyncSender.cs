using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Rpc;

/// <summary>
/// Asynchronous delegate used to send outbound A2UI RPC messages from agent to renderer.
/// </summary>
public delegate Task OutboundMessageAsyncSender(
    JsonObject message,
    CancellationToken cancellationToken = default);
