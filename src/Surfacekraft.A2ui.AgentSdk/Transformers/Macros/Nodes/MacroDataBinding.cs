using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// Represents an A2UI data binding (<c>{ "@path": "..." }</c> in v1.0 or <c>{ "path": "..." }</c> in v0.9).
/// </summary>
/// <param name="Path">JSON Pointer path within the surface data model.</param>
/// <param name="ProtocolFamily">Optional protocol family tag enforced during macro validation.</param>
public sealed record MacroDataBinding(
    string Path,
    MacroVersionFamily? ProtocolFamily = null)
{
    /// <summary>Serializes this data binding using v1.0 <c>@path</c> or v0.9 <c>path</c> syntax.</summary>
    public JsonObject ToJson(bool useV10) =>
        new()
        {
            [useV10 ? "@path" : "path"] = Path,
        };
}
