using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// Represents an A2UI function call expression (<c>{ "@call": "...", "args": {...} }</c> in v1.0 or <c>{ "call": "...", ... }</c> in v0.9).
/// </summary>
public sealed record MacroFunctionCall(
    string Call,
    JsonObject? Args = null,
    string? ReturnType = null,
    string? CatalogId = null,
    MacroVersionFamily? ProtocolFamily = null)
{
    public JsonObject ToJson(bool useV10)
    {
        var obj = new JsonObject
        {
            [useV10 ? "@call" : "call"] = Call,
        };
        if (Args is not null)
        {
            obj["args"] = Args.DeepClone();
        }
        if (!string.IsNullOrEmpty(ReturnType))
        {
            obj["returnType"] = ReturnType;
        }
        if (!string.IsNullOrEmpty(CatalogId))
        {
            obj["catalogId"] = CatalogId;
        }
        return obj;
    }
}
