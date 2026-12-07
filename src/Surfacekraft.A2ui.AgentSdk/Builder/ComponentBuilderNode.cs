using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Base class for all A2UI component builder nodes (both built-in catalog components
/// and user-defined custom components).
/// Matches upstream <c>a2ui.builder.core.base_node.ComponentBuilderNode</c>.
/// </summary>
public abstract class ComponentBuilderNode : BuilderBaseModel
{
    /// <summary>The catalog component discriminator name (e.g., <c>"Text"</c>, <c>"Card"</c>).</summary>
    [BuilderProperty("component", Order = -100)]
    public virtual string Component => GetType().Name;

    /// <summary>Optional author-supplied component identifier.</summary>
    [BuilderProperty("id", Order = -99)]
    public string? Id { get; set; }

    /// <summary>Alias for <see cref="Component"/> matching upstream <c>component_name</c>.</summary>
    [BuilderIgnore]
    public string ComponentName => Component;

    /// <summary>
    /// Flattens this component subtree into A2UI wire-format component <see cref="JsonObject"/>s
    /// in depth-first post-order (children emitted before parents).
    /// </summary>
    public List<JsonObject> Flatten(string? prefix = null) =>
        ComponentTreeFlattener.Flatten(this, rootId: prefix);
}
