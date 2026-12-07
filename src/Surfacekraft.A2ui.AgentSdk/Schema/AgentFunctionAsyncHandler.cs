using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Asynchronous delegate invoked when executing an <see cref="AgentFunction"/>.
/// </summary>
public delegate Task<JsonNode?> AgentFunctionAsyncHandler(
    JsonObject args,
    AgentFunctionContext context,
    CancellationToken cancellationToken = default);
