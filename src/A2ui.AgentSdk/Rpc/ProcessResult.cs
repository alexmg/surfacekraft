using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Rpc;

public sealed record ProcessResult(
    bool Handled,
    IReadOnlyList<JsonObject> Replies);
