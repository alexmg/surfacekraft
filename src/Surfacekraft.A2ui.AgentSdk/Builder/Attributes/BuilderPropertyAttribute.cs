namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Configures the wire JSON property name, optional validation aliases, and requirement
/// metadata for a property on a <see cref="BuilderBaseModel"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class BuilderPropertyAttribute : Attribute
{
    /// <summary>Initializes a new <see cref="BuilderPropertyAttribute"/> with <paramref name="wireName"/>.</summary>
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
