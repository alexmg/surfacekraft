using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// Represents an A2UI function call expression (<c>{ "@call": "...", "args": {...} }</c> in v1.0 or <c>{ "call": "...", ... }</c> in v0.9).
/// </summary>
/// <param name="Call">Function name invoked on the client renderer.</param>
/// <param name="Args">Optional arguments object passed to the function.</param>
/// <param name="ReturnType">Optional declared return type constraint.</param>
/// <param name="CatalogId">Optional catalog URI scoping the function definition.</param>
/// <param name="ProtocolFamily">Optional protocol family tag enforced during macro validation.</param>
public sealed record MacroFunctionCall(
    string Call,
    JsonObject? Args = null,
    string? ReturnType = null,
    string? CatalogId = null,
    MacroVersionFamily? ProtocolFamily = null)
{
    /// <summary>Serializes this function call expression using v1.0 <c>@call</c> or v0.9 <c>call</c> syntax.</summary>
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
