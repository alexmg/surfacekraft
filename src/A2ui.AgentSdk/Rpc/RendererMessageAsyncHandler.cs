using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Rpc;

public delegate Task<bool> RendererMessageAsyncHandler(
    JsonObject payload,
    CancellationToken cancellationToken = default);
