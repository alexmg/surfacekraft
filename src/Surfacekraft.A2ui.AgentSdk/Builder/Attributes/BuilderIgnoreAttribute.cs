namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Excludes a property from builder JSON serialization and deserialization.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class BuilderIgnoreAttribute : Attribute
{
}
