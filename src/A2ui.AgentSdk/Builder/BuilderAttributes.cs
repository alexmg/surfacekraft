namespace A2ui.AgentSdk.Builder;

/// <summary>
/// Configures the wire JSON property name, optional validation aliases, and requirement
/// metadata for a property on a <see cref="BuilderBaseModel"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class BuilderPropertyAttribute : Attribute
{
    public BuilderPropertyAttribute(string wireName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wireName);
        WireName = wireName;
    }

    /// <summary>Primary wire JSON property name emitted during serialization.</summary>
    public string WireName { get; }

    /// <summary>Additional accepted input property names during deserialization (in precedence order).</summary>
    public string[]? ValidationAliases { get; init; }

    /// <summary>Whether the property is required when deserializing from JSON.</summary>
    public bool Required { get; init; }

    /// <summary>Optional serialization ordering hint (lower values emit earlier).</summary>
    public int Order { get; init; } = 0;
}

/// <summary>
/// Explicitly marks a property as a component child slot whose nested
/// <see cref="ComponentBuilderNode"/> values flatten into component ID references.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ChildSlotAttribute : Attribute
{
}

/// <summary>
/// Excludes a property from builder JSON serialization and deserialization.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class BuilderIgnoreAttribute : Attribute
{
}

/// <summary>
/// Specifies the exact A2UI wire string representation for an enum member.
/// </summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class BuilderEnumValueAttribute : Attribute
{
    public BuilderEnumValueAttribute(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    public string Value { get; }
}

/// <summary>
/// Binds a default A2UI v1.0 <c>@catalogId</c> on a custom <see cref="V10.ComponentBuilderNode"/> subclass.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class DefaultCatalogIdAttribute : Attribute
{
    public DefaultCatalogIdAttribute(string catalogId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);
        CatalogId = catalogId;
    }

    public string CatalogId { get; }
}

/// <summary>
/// Controls validation behavior when parsing A2UI builder payloads from JSON.
/// </summary>
public sealed class BuilderValidationOptions
{
    /// <summary>Strict validation matching authoring semantics (rejects unknown enum values).</summary>
    public static readonly BuilderValidationOptions Strict = new(allowOpenEnums: false);

    /// <summary>
    /// Forward-compatible validation accepting unknown string values for catalog enums
    /// (matches upstream <c>OPEN_ENUM_CONTEXT</c>).
    /// </summary>
    public static readonly BuilderValidationOptions OpenEnums = new(allowOpenEnums: true);

    public BuilderValidationOptions(bool allowOpenEnums = false, Func<string, Type?>? componentResolver = null)
    {
        AllowOpenEnums = allowOpenEnums;
        ComponentResolver = componentResolver;
    }

    /// <summary>When true, unrecognized string enum values are preserved instead of throwing.</summary>
    public bool AllowOpenEnums { get; }

    /// <summary>
    /// Optional catalog-scoped component resolver consulted first when deserializing nested
    /// <see cref="ComponentBuilderNode"/> instances.
    /// </summary>
    public Func<string, Type?>? ComponentResolver { get; init; }

    /// <summary>Returns a copy of these options with the specified <paramref name="componentResolver"/>.</summary>
    public BuilderValidationOptions WithComponentResolver(Func<string, Type?> componentResolver)
    {
        ArgumentNullException.ThrowIfNull(componentResolver);
        return new BuilderValidationOptions(AllowOpenEnums, componentResolver);
    }
}
