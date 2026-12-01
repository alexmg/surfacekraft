using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 accessibility attributes attached to components under <c>@accessibility</c>.</summary>
public sealed class AccessibilityAttributes : BuilderBaseModel, IEquatable<AccessibilityAttributes>
{
    public AccessibilityAttributes(
        DynamicString? label = null,
        DynamicString? description = null,
        OpenEnum<AccessibilityLive>? live = null,
        DynamicBoolean? hidden = null)
    {
        Label = label;
        Description = description;
        Live = live;
        Hidden = hidden;
    }

    [BuilderProperty("label", Order = 0)]
    public DynamicString? Label { get; set; }

    [BuilderProperty("description", Order = 1)]
    public DynamicString? Description { get; set; }

    [BuilderProperty("live", Order = 2)]
    public OpenEnum<AccessibilityLive>? Live { get; set; }

    [BuilderProperty("hidden", Order = 3)]
    public DynamicBoolean? Hidden { get; set; }

    public static AccessibilityAttributes FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AccessibilityAttributes>(json, options);

    public bool Equals(AccessibilityAttributes? other) =>
        other is not null
        && Equals(Label, other.Label)
        && Equals(Description, other.Description)
        && Nullable.Equals(Live, other.Live)
        && Equals(Hidden, other.Hidden);

    public override bool Equals(object? obj) => obj is AccessibilityAttributes other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Label, Description, Live, Hidden);
}
