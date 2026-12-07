namespace Surfacekraft.A2ui.AgentSdk.Builder;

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

    /// <summary>Initializes a new <see cref="BuilderValidationOptions"/> instance.</summary>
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
