using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// A lightweight hierarchical component AST node returned by an A2UI macro expansion
/// and flattened into wire-format A2UI components by <see cref="MacroFlattener"/>.
/// </summary>
public class MacroNode
{
    /// <summary>Initializes a new <see cref="MacroNode"/> representing a component in an expanded macro subtree.</summary>
    public MacroNode(
        string component,
        IDictionary<string, object?>? properties = null,
        string? id = null,
        string? catalogId = null,
        MacroVersionFamily? protocolFamily = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(component);
        Component = component;
        Id = id;
        CatalogId = catalogId;
        ProtocolFamily = protocolFamily;
        Properties = properties is not null
            ? new Dictionary<string, object?>(properties, StringComparer.Ordinal)
            : new Dictionary<string, object?>(StringComparer.Ordinal);
    }

    /// <summary>The A2UI component type name (e.g., <c>Card</c>, <c>Row</c>, <c>Text</c>).</summary>
    public string Component { get; }

    /// <summary>Optional author-supplied preferred component ID (namespaced under the macro root during flattening).</summary>
    public string? Id { get; set; }

    /// <summary>Optional explicit catalog URI stamped onto this component in v1.0 multi-catalog surfaces.</summary>
    public string? CatalogId { get; set; }

    /// <summary>Optional protocol family tag for validating single-version macro trees.</summary>
    public MacroVersionFamily? ProtocolFamily { get; set; }

    /// <summary>Component properties (primitives, <see cref="JsonNode"/>, nested <see cref="MacroNode"/>, <see cref="MacroComponentRef"/>, lists, etc.).</summary>
    public Dictionary<string, object?> Properties { get; }

    /// <summary>Optional accessibility envelope object emitted on this component.</summary>
    public JsonObject? Accessibility { get; set; }

    /// <summary>Optional checks envelope array emitted on this component.</summary>
    public JsonArray? Checks { get; set; }

    /// <summary>Optional metadata envelope object (v1.0 only, e.g. <c>{ "extensions": { ... } }</c>).</summary>
    public JsonObject? Metadata { get; set; }

    /// <summary>Convenience factory for creating a <see cref="MacroNode"/>.</summary>
    public static MacroNode Create(
        string component,
        IDictionary<string, object?>? properties = null,
        string? id = null,
        string? catalogId = null,
        MacroVersionFamily? protocolFamily = null,
        JsonObject? accessibility = null,
        JsonArray? checks = null,
        JsonObject? metadata = null,
        JsonObject? extensions = null)
    {
        var resolvedMetadata = metadata;
        if (extensions is not null)
        {
            resolvedMetadata = resolvedMetadata is not null
                ? (JsonObject)resolvedMetadata.DeepClone()
                : new JsonObject();
            resolvedMetadata["extensions"] = extensions.DeepClone();
        }

        return new MacroNode(component, properties, id, catalogId, protocolFamily)
        {
            Accessibility = accessibility,
            Checks = checks,
            Metadata = resolvedMetadata,
        };
    }

    /// <summary>Creates a slot-boundary reference to an existing surface component ID.</summary>
    public static MacroComponentRef Ref(string id) => new(id);

    /// <summary>Sets a property fluently and returns this node.</summary>
    public MacroNode With(string key, object? value)
    {
        Properties[key] = value;
        return this;
    }

    /// <summary>Sets <see cref="CatalogId"/> fluently and returns this node.</summary>
    public MacroNode WithCatalog(string? catalogId)
    {
        CatalogId = catalogId;
        return this;
    }

    /// <summary>Sets <see cref="Id"/> fluently and returns this node.</summary>
    public MacroNode WithId(string? id)
    {
        Id = id;
        return this;
    }
}
