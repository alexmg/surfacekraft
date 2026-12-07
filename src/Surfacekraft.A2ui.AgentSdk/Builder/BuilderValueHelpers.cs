using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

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
