using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Schema;

public delegate Task<JsonNode?> AgentFunctionAsyncHandler(
    JsonObject args,
    AgentFunctionContext context,
    CancellationToken cancellationToken = default);
