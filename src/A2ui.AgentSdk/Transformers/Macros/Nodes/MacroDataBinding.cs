using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// Represents an A2UI data binding (<c>{ "@path": "..." }</c> in v1.0 or <c>{ "path": "..." }</c> in v0.9).
/// </summary>
public sealed record MacroDataBinding(
    string Path,
    MacroVersionFamily? ProtocolFamily = null)
{
    public JsonObject ToJson(bool useV10) =>
        new()
        {
            [useV10 ? "@path" : "path"] = Path,
        };
}
