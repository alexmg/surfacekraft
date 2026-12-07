namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Explicitly marks a property as a component child slot whose nested
/// <see cref="ComponentBuilderNode"/> values flatten into component ID references.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ChildSlotAttribute : Attribute
{
}
