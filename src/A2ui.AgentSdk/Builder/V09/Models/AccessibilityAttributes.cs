using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 accessibility attributes attached to components.</summary>
public sealed class AccessibilityAttributes : BuilderBaseModel, IEquatable<AccessibilityAttributes>
{
    public AccessibilityAttributes(
        DynamicString? label = null,
        DynamicString? description = null)
    {
        Label = label;
        Description = description;
    }

    [BuilderProperty("label", Order = 0)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("description", Order = 1)]
    public DynamicString? Description { get; set; }

    public static AccessibilityAttributes FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AccessibilityAttributes>(json, options);

    public bool Equals(AccessibilityAttributes? other) =>
        other is not null && Equals(Label, other.Label) && Equals(Description, other.Description);

    public override bool Equals(object? obj) => obj is AccessibilityAttributes other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Label, Description);
}
