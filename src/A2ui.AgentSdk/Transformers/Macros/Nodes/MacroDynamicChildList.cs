
namespace A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// Represents an A2UI dynamic child list template binding:
/// <c>{ "path": "...", "componentId": "..." }</c> in v1.0 or <c>{ "path": "...", "template": "..." }</c> in v0.9.
/// </summary>
public sealed record MacroDynamicChildList(
    string Path,
    MacroNode Template,
    MacroVersionFamily? ProtocolFamily = null);
