using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// Represents a single active UI component instance on a surface.
/// </summary>
public sealed class ComponentModel
{
    private static readonly HashSet<string> V08SingleRefFields = new(StringComparer.Ordinal)
    {
        "child",
        "contentChild",
        "entryPointChild",
        ComponentRefSpec.ComponentIdKey,
    };

    private static readonly HashSet<string> V08ListRefFields = new(StringComparer.Ordinal)
    {
        "children",
        "explicitList",
        "template",
        "tabs",
    };

    private static readonly HashSet<string> V08NonChildProps = new(StringComparer.OrdinalIgnoreCase)
    {
        "text",
        "title",
        "label",
        "description",
        "icon",
        "url",
        "path",
        "value",
        "key",
        "id",
        "component",
        "type",
        "variant",
        "size",
        "color",
        "action",
        "style",
        "styles",
        "theme",
        "weight",
        "align",
        "distribution",
        "disabled",
        "selected",
        "usageHint",
    };

    private JsonObject _properties;
    private JsonObject? _metadata;

    /// <summary>Initializes a new <see cref="ComponentModel"/> instance.</summary>
    public ComponentModel(
        string id,
        string type,
        A2uiCatalog catalog,
        JsonObject? properties = null,
        JsonObject? metadata = null)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        Type = type ?? throw new ArgumentNullException(nameof(type));
        Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _properties = properties is not null ? (JsonObject)properties.DeepClone() : new JsonObject();
        Uax31.ValidateMetadata(metadata, $"component '{id}' metadata");
        _metadata = Uax31.NormalizeMetadata(metadata);
    }

    /// <summary>Gets the component identifier.</summary>
    public string Id { get; }
    /// <summary>Gets the component type name.</summary>
    public string Type { get; }
    /// <summary>Gets the component type name (alias for <see cref="Type"/>).</summary>
    public string Component => Type;
    /// <summary>Gets the catalog that defines this component type.</summary>
    public A2uiCatalog Catalog { get; }

    /// <summary>Gets or sets a cloned JSON object of component properties (excluding <c>id</c>, <c>component</c>, and <c>@metadata</c>).</summary>
    public JsonObject Properties
    {
        get => (JsonObject)_properties.DeepClone();
        set => _properties = value is not null ? (JsonObject)value.DeepClone() : new JsonObject();
    }

    internal JsonObject InternalProperties
    {
        get => _properties;
        set => _properties = value;
    }

    /// <summary>Gets or sets the cloned v1.0 component metadata object, or <c>null</c> if absent.</summary>
    public JsonObject? Metadata
    {
        get => Uax31.CloneMetadata(_metadata);
        set
        {
            Uax31.ValidateMetadata(value, $"component '{Id}' metadata");
            _metadata = Uax31.NormalizeMetadata(value);
        }
    }

    internal JsonObject? InternalMetadata
    {
        get => _metadata;
        set => _metadata = value;
    }

    /// <summary>Reconstructs the wire-format component <see cref="JsonObject"/> including <c>id</c>, <c>component</c>, properties, and metadata.</summary>
    public JsonObject ComponentTree
    {
        get
        {
            var tree = (JsonObject)_properties.DeepClone();
            tree["id"] = Id;
            tree["component"] = Type;
            if (_metadata is not null)
            {
                tree["@metadata"] = Uax31.CloneMetadata(_metadata);
            }

            return tree;
        }
    }

    /// <summary>Replaces component properties and metadata with validated clones of the supplied payloads.</summary>
    public void ApplyUpdate(JsonObject newProperties, JsonObject? newMetadata)
    {
        Uax31.ValidateMetadata(newMetadata, $"component '{Id}' metadata");
        var nextMeta = Uax31.NormalizeMetadata(newMetadata);
        _properties = (JsonObject)newProperties.DeepClone();
        _metadata = nextMeta;
    }

    /// <summary>Validates this component against its catalog schema.</summary>
    public void Validate(ValidationConfig? config = null) =>
        new PayloadValidator(Catalog, config).ValidateComponent(ComponentTree);

    /// <summary>Enumerates referenced child component IDs and their property paths for this component.</summary>
    public IEnumerable<(string RefId, string PropertyPath)> GetChildReferences(
        IReadOnlySet<string>? knownComponentIds = null,
        A2uiCatalog? catalog = null)
    {
        var targetCatalog = catalog ?? Catalog;
        var refSpec = targetCatalog.GetComponentRefSpec(Type);
        if (refSpec is not null && (refSpec.SingleRefs.Count > 0 || refSpec.ListRefs.Count > 0))
        {
            foreach (var r in refSpec.ExtractChildReferences(_properties))
            {
                yield return r;
            }

            yield break;
        }

        var inferRefs = refSpec is null || targetCatalog.Version == A2uiVersion.V08;
        if (!inferRefs)
        {
            yield break;
        }

        foreach (var kv in _properties)
        {
            if (kv.Key is "id" or "component")
            {
                continue;
            }

            if (IsV08HeuristicChildPropKey(kv.Key, kv.Value, knownComponentIds))
            {
                foreach (var (refId, subPath) in ComponentRefSpec.ExtractChildRefsFromVal(kv.Value))
                {
                    var fullPath = string.IsNullOrEmpty(subPath) ? kv.Key : $"{kv.Key}.{subPath}";
                    yield return (refId, fullPath);
                }
            }
        }
    }

    /// <summary>Applies v0.8 naming and structural heuristics to decide if a property holds child component references.</summary>
    public static bool IsV08HeuristicChildPropKey(
        string key,
        JsonNode? val = null,
        IReadOnlySet<string>? knownIds = null)
    {
        if (V08NonChildProps.Contains(key))
        {
            return false;
        }

        if (V08SingleRefFields.Contains(key) ||
            V08ListRefFields.Contains(key) ||
            key.EndsWith("Child", StringComparison.Ordinal) ||
            key.EndsWith("children", StringComparison.Ordinal) ||
            key.StartsWith("child", StringComparison.Ordinal) ||
            key.StartsWith("children", StringComparison.Ordinal))
        {
            return true;
        }

        if (val is JsonArray arr)
        {
            return arr.Any(item =>
                (item is JsonValue sv && sv.TryGetValue<string>(out var s) && knownIds is not null && knownIds.Contains(s)) ||
                (item is JsonObject obj && (obj.ContainsKey(ComponentRefSpec.ChildKey) || obj.ContainsKey(ComponentRefSpec.ComponentIdKey))));
        }

        if (val is JsonObject valObj)
        {
            return valObj.ContainsKey(ComponentRefSpec.ChildKey) || valObj.ContainsKey(ComponentRefSpec.ComponentIdKey);
        }

        return false;
    }
}
