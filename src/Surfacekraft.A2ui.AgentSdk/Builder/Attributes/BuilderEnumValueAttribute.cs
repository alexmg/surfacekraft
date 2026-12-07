namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Specifies the exact A2UI wire string representation for an enum member.
/// </summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class BuilderEnumValueAttribute : Attribute
{
    /// <summary>Initializes a new <see cref="BuilderEnumValueAttribute"/> with the wire string <paramref name="value"/>.</summary>
    public BuilderEnumValueAttribute(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>Gets the exact wire string value for the enum member.</summary>
    public string Value { get; }
}
