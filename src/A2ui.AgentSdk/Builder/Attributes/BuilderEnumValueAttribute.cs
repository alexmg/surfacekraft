namespace A2ui.AgentSdk.Builder;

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
