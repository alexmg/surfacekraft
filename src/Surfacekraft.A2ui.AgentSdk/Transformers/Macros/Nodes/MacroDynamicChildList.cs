
namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// Represents an A2UI dynamic child list template binding:
/// <c>{ "path": "...", "componentId": "..." }</c> in v1.0 or <c>{ "path": "...", "template": "..." }</c> in v0.9.
/// </summary>
/// <param name="Path">JSON Pointer path to the array in the surface data model.</param>
/// <param name="Template">Template <see cref="MacroNode"/> instantiated for each array item.</param>
/// <param name="ProtocolFamily">Optional protocol family tag enforced during macro validation.</param>
public sealed record MacroDynamicChildList(
    string Path,
    MacroNode Template,
    MacroVersionFamily? ProtocolFamily = null);
