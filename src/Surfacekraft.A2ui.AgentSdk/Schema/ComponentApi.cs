using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Describes a single component definition in an <see cref="A2uiCatalog"/>.
/// </summary>
public class ComponentApi
{
    /// <summary>
    /// Initializes a new <see cref="ComponentApi"/> definition.
    /// </summary>
    public ComponentApi(
        string name,
        JsonObject schema,
        IReadOnlyList<string>? allowedParents = null,
        IReadOnlyList<string>? allowedChildren = null,
        bool fromDocument = false,
        JsonObject? metadata = null)
    {
        Name = name;
        Schema = (JsonObject)schema.DeepClone();
        AllowedParents = allowedParents?.ToArray();
        AllowedChildren = allowedChildren?.ToArray();
        FromDocument = fromDocument;
        Metadata = metadata is not null ? (JsonObject)metadata.DeepClone() : null;
    }

    /// <summary>
    /// Gets the component type name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the JSON schema defining this component.
    /// </summary>
    public JsonObject Schema { get; }

    /// <summary>
    /// Gets the optional list of allowed parent component names.
    /// </summary>
    public IReadOnlyList<string>? AllowedParents { get; }

    /// <summary>
    /// Gets the optional list of allowed child component names.
    /// </summary>
    public IReadOnlyList<string>? AllowedChildren { get; }

    /// <summary>
    /// Gets a value indicating whether this component was parsed from a catalog document.
    /// </summary>
    public bool FromDocument { get; }

    /// <summary>
    /// Gets optional component-level metadata from the catalog schema.
    /// </summary>
    public JsonObject? Metadata { get; }

    /// <summary>
    /// Gets the component type identifier (alias for <see cref="Name"/>).
    /// </summary>
    public string CompType => Name;

    /// <summary>
    /// Gets the optional human-readable description from <see cref="Schema"/>.
    /// </summary>
    public string? Description =>
        Schema.TryGetPropertyValue("description", out var descNode) &&
        descNode is JsonValue val &&
        val.TryGetValue<string>(out var desc)
            ? desc
            : null;
}
