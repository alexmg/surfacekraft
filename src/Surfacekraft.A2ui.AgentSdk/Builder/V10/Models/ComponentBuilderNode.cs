using System.Reflection;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>
/// Base class for A2UI Protocol v1.0 component builders with <c>@</c>-prefixed envelope attributes
/// (<c>@catalogId</c>, <c>@accessibility</c>, <c>@metadata</c>).
/// Matches upstream <c>a2ui.builder.v1_0.models.ComponentBuilderNode</c>.
/// </summary>
public abstract class ComponentBuilderNode
    : Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode,
      ICustomPropertySerializer,
      ICustomPropertyDeserializer
{
    private Dictionary<string, JsonNode?>? _extensions;

    /// <summary>Initializes a new <see cref="ComponentBuilderNode"/> and applies any default catalog ID configured on the subclass.</summary>
    protected ComponentBuilderNode()
    {
        var defaultCid = DefaultCatalogId
            ?? GetType().GetCustomAttribute<DefaultCatalogIdAttribute>(inherit: true)?.CatalogId;
        if (!string.IsNullOrEmpty(defaultCid))
        {
            CatalogId = defaultCid;
        }
    }

    /// <summary>
    /// Optional class-level default catalog ID override for custom v1.0 catalog subclasses
    /// (alternative to <see cref="DefaultCatalogIdAttribute"/>).
    /// </summary>
    [BuilderIgnore]
    protected virtual string? DefaultCatalogId => null;

    /// <summary>Optional per-component catalog override, serialized as <c>@catalogId</c>.</summary>
    [BuilderProperty("@catalogId", ValidationAliases = ["catalogId", "catalog_id"], Order = -50)]
    public string? CatalogId { get; set; }

    /// <summary>Optional accessibility attributes, serialized as <c>@accessibility</c>.</summary>
    [BuilderProperty("@accessibility", ValidationAliases = ["accessibility"], Order = -49)]
    public AccessibilityAttributes? Accessibility { get; set; }

    /// <summary>
    /// Optional vendor extension map (keys must be valid UAX #31 Unicode identifiers),
    /// serialized under <c>@metadata.extensions</c>.
    /// </summary>
    [BuilderProperty("@metadata", ValidationAliases = ["metadata", "extensions"], Order = -48)]
    public Dictionary<string, JsonNode?>? Extensions
    {
        get => _extensions;
        set => _extensions = ValidateAndCloneExtensions(value);
    }

    /// <summary>
    /// Gets or sets the component's metadata envelope (<c>{"extensions": {...}}</c>),
    /// validating UAX #31 extension keys on assignment.
    /// </summary>
    [BuilderIgnore]
    public JsonObject? Metadata
    {
        get => _extensions is null ? null : new JsonObject { ["extensions"] = ExtensionsToJsonObject(_extensions) };
        set
        {
            if (value is null)
            {
                _extensions = null;
                return;
            }

            Uax31.ValidateMetadata(value, "@metadata");
            if (value.TryGetPropertyValue("extensions", out var extNode) && extNode is JsonObject extObj && extObj.Count > 0)
            {
                _extensions = JsonObjectToExtensions(extObj);
            }
            else
            {
                _extensions = null;
            }
        }
    }

    /// <summary>Attaches or updates a single UAX #31 extension key on this component.</summary>
    internal void SetExtension(string key, JsonNode? value)
    {
        ValidateExtensionKey(key);
        var updated = _extensions is not null
            ? new Dictionary<string, JsonNode?>(_extensions, StringComparer.Ordinal)
            : new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        updated[key] = value?.DeepClone();
        _extensions = updated;
    }

    /// <summary>Attaches or updates a single UAX #31 extension key from a CLR value.</summary>
    internal void SetExtension(string key, object? value) =>
        SetExtension(key, ComponentTreeFlattener.SerializeValue(value, null));

    bool ICustomPropertySerializer.TrySerializeProperty(
        string wireName,
        object value,
        FlattenContext? context,
        out JsonNode? node)
    {
        if (string.Equals(wireName, "@metadata", StringComparison.Ordinal) &&
            value is Dictionary<string, JsonNode?> ext)
        {
            node = new JsonObject
            {
                ["extensions"] = ExtensionsToJsonObject(ext),
            };
            return true;
        }

        node = null;
        return false;
    }

    bool ICustomPropertyDeserializer.TryDeserializeProperty(
        string inputKey,
        string wireName,
        JsonNode? node,
        BuilderValidationOptions options)
    {
        if (!string.Equals(wireName, "@metadata", StringComparison.Ordinal))
        {
            return false;
        }

        if (node is null)
        {
            _extensions = null;
            return true;
        }

        if (string.Equals(inputKey, "extensions", StringComparison.Ordinal))
        {
            if (node is not JsonObject rawExt)
            {
                throw new A2uiValidationError("Expected JSON object for 'extensions'.");
            }

            _extensions = JsonObjectToExtensions(rawExt);
            return true;
        }

        // "@metadata" or legacy "metadata"
        if (node is not JsonObject metaObj)
        {
            throw new A2uiValidationError($"Expected JSON object for '{inputKey}'.");
        }

        Uax31.ValidateMetadata(metaObj, inputKey);
        if (metaObj.TryGetPropertyValue("extensions", out var extNode) && extNode is JsonObject extObj)
        {
            _extensions = JsonObjectToExtensions(extObj);
        }
        else
        {
            _extensions = null;
        }

        return true;
    }

    internal static void ValidateExtensionKey(string key)
    {
        if (!Uax31.IsValidIdentifier(key))
        {
            throw new A2uiValidationError(
                $"Extension keys must be valid Unicode identifiers (UAX #31); invalid key '{key}'.");
        }
    }

    internal static Dictionary<string, JsonNode?>? ValidateAndCloneExtensions(IDictionary<string, JsonNode?>? source)
    {
        if (source is null)
        {
            return null;
        }

        var copy = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var (k, v) in source)
        {
            ValidateExtensionKey(k);
            copy[k] = v?.DeepClone();
        }
        return copy;
    }

    internal static Dictionary<string, JsonNode?> JsonObjectToExtensions(JsonObject obj)
    {
        var copy = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var (k, v) in obj)
        {
            ValidateExtensionKey(k);
            copy[k] = v?.DeepClone();
        }
        return copy;
    }

    internal static JsonObject ExtensionsToJsonObject(IDictionary<string, JsonNode?> ext)
    {
        var obj = new JsonObject();
        foreach (var (k, v) in ext)
        {
            obj[k] = v?.DeepClone();
        }
        return obj;
    }
}
