using System.Text.Json;
using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Transport-agnostic container holding a root <see cref="ComponentBuilderNode"/> and an optional
/// <see cref="SurfaceId"/> (matches upstream <c>a2ui.builder.core.tree.ComponentTree</c>).
/// </summary>
public sealed class ComponentTree
{
    /// <summary>Initializes a new <see cref="ComponentTree"/> rooted at <paramref name="root"/>.</summary>
    public ComponentTree(ComponentBuilderNode root, string? surfaceId = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        Root = root;
        SurfaceId = surfaceId;
    }

    /// <summary>Gets the root component node of the tree.</summary>
    public ComponentBuilderNode Root { get; }

    /// <summary>Gets the optional target surface identifier.</summary>
    public string? SurfaceId { get; }

    /// <summary>Flattens the tree into wire-format A2UI component objects.</summary>
    public List<JsonObject> Flatten() =>
        ComponentTreeFlattener.Flatten(Root, rootId: !string.IsNullOrEmpty(Root.Id) ? Root.Id : "root");

    /// <summary>Flattens and serializes the component list to a JSON string.</summary>
    public string ToJson(bool indented = false)
    {
        var arr = new JsonArray(Flatten().Select(c => (JsonNode)c).ToArray());
        return arr.ToJsonString(new JsonSerializerOptions { WriteIndented = indented });
    }
}
