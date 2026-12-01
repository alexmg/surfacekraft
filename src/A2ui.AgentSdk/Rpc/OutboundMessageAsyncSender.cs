using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Rpc;

public delegate Task OutboundMessageAsyncSender(
    JsonObject message,
    CancellationToken cancellationToken = default);
