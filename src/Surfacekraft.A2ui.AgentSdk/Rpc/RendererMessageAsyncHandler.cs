using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Rpc;

/// <summary>
/// Asynchronous handler delegate invoked for inbound renderer-to-agent messages such as <c>action</c> or <c>error</c>.
/// </summary>
public delegate Task<bool> RendererMessageAsyncHandler(
    JsonObject payload,
    CancellationToken cancellationToken = default);
