using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder;

/// <summary>
/// Internal interface implemented by strongly-typed builder union wrappers
/// (e.g., <c>DynamicString</c>, <c>ChildList</c>, <c>IconNameValue</c>).
/// </summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods)]
internal interface IBuilderValue
{
    JsonNode? ToJsonNode(FlattenContext? context);
    void ScanChildSlots(FlattenContext context);
}

/// <summary>
/// Base class for all A2UI fluent builder models, item models, and components
/// (matches upstream <c>a2ui.builder.core.base_model.BuilderBaseModel</c>).
/// </summary>
[DynamicallyAccessedMembers(
    DynamicallyAccessedMemberTypes.PublicConstructors |
    DynamicallyAccessedMemberTypes.NonPublicConstructors |
    DynamicallyAccessedMemberTypes.PublicProperties)]
public abstract class BuilderBaseModel
{
    /// <summary>
    /// Serializes this model to an inline <see cref="JsonObject"/> using wire property names
    /// and omitting null values. Nested child components remain inline rather than flattened.
    /// </summary>
    public virtual JsonObject ToJsonObject() => SerializeToJson(context: null);

    /// <summary>Serializes this model to a JSON string.</summary>
    public string ToJsonString(bool indented = false) =>
        ToJsonObject().ToJsonString(new JsonSerializerOptions { WriteIndented = indented });

    /// <summary>Validates invariants on this model, throwing <see cref="Exceptions.A2uiValidationError"/> on failure.</summary>
    public virtual void Validate()
    {
    }

    internal virtual JsonObject SerializeToJson(FlattenContext? context) =>
        BuilderSerializer.SerializeModel(this, context);

    internal virtual void ScanChildSlots(FlattenContext context) =>
        BuilderSerializer.ScanModel(this, context);

    /// <summary>
    /// Parses and validates a builder model of type <typeparamref name="T"/> from a wire <see cref="JsonObject"/>.
    /// Rejects unknown extra properties and missing required properties; open-enum handling is controlled by
    /// <paramref name="options"/>.
    /// </summary>
    public static T FromJson<T>(
        JsonObject json,
        BuilderValidationOptions? options = null)
        where T : BuilderBaseModel =>
        (T)BuilderSerializer.DeserializeModel(typeof(T), json, options ?? BuilderValidationOptions.Strict);
}

/// <summary>
/// Public base class for custom or source-generated strongly-typed builder union wrappers
/// (for example, dynamic enums, dynamic objects, dynamic lists, or JSON Schema <c>oneOf</c>/<c>anyOf</c> unions).
/// Subclasses return their active value from <see cref="GetInnerValue"/> and automatically participate
/// in builder serialization, flattening, and child-slot scanning.
/// </summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods)]
public abstract class BuilderUnionValue : IBuilderValue
{
    /// <summary>Returns the active underlying value wrapped by this union.</summary>
    protected abstract object? GetInnerValue();

    /// <summary>Serializes this union value to an inline <see cref="JsonNode"/> without flattening child components.</summary>
    public JsonNode? ToJsonNode() => ComponentTreeFlattener.SerializeValue(GetInnerValue(), context: null);

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context) =>
        ComponentTreeFlattener.SerializeValue(GetInnerValue(), context);

    void IBuilderValue.ScanChildSlots(FlattenContext context) =>
        ComponentTreeFlattener.ScanValue(GetInnerValue(), context);
}

/// <summary>
/// Public parsing and component-registration helpers for custom and source-generated A2UI catalogs.
/// </summary>
public static class BuilderValueHelpers
{
    /// <summary>Registers a component type resolver for a catalog namespace prefix.</summary>
    public static void RegisterComponentResolver(string namespacePrefix, Func<string, Type?> resolver)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(namespacePrefix);
        ArgumentNullException.ThrowIfNull(resolver);
        BuilderSerializer.RegisterComponentResolver(namespacePrefix, resolver);
    }

    /// <summary>Deserializes a polymorphic <see cref="ComponentBuilderNode"/> using catalog-aware type resolution.</summary>
    public static ComponentBuilderNode DeserializeComponentNode(
        JsonNode node,
        Type targetType,
        BuilderValidationOptions? options = null,
        Type? enclosingModelType = null,
        string propertyName = "component")
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(targetType);
        return BuilderSerializer.DeserializeComponentNode(
            node,
            targetType,
            options ?? BuilderValidationOptions.Strict,
            enclosingModelType,
            propertyName);
    }

    /// <summary>Converts a <see cref="JsonNode"/> to <typeparamref name="T"/> using strict builder validation rules.</summary>
    public static T ConvertValue<T>(
        JsonNode? node,
        BuilderValidationOptions? options = null,
        Type? enclosingModelType = null,
        string propertyName = "value") =>
        (T)BuilderSerializer.ConvertJsonNode(
            node,
            typeof(T),
            options ?? BuilderValidationOptions.Strict,
            enclosingModelType,
            propertyName)!;

    /// <summary>Attempts to extract a strict JSON string (no coercion from numbers or booleans).</summary>
    public static bool TryGetStrictString(JsonNode? node, out string value) =>
        BuilderSerializer.TryGetStrictString(node, out value);

    /// <summary>Attempts to extract a strict JSON boolean (no coercion from strings or numbers).</summary>
    public static bool TryGetStrictBool(JsonNode? node, out bool value) =>
        BuilderSerializer.TryGetStrictBool(node, out value);

    /// <summary>Attempts to extract a strict JSON 64-bit integer (no coercion from strings or booleans).</summary>
    public static bool TryGetStrictInt64(JsonNode? node, out long value) =>
        BuilderSerializer.TryGetStrictInt64(node, out value);

    /// <summary>Attempts to extract a strict JSON floating-point number (no coercion from strings or booleans).</summary>
    public static bool TryGetStrictDouble(JsonNode? node, out double value) =>
        BuilderSerializer.TryGetStrictDouble(node, out value);
}
