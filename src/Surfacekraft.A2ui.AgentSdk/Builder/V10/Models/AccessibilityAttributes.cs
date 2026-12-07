using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 accessibility attributes attached to components under <c>@accessibility</c>.</summary>
public sealed class AccessibilityAttributes : BuilderBaseModel, IEquatable<AccessibilityAttributes>
{
    /// <summary>Initializes a new <see cref="AccessibilityAttributes"/> instance.</summary>
    /// <param name="label">Short accessible label (typically 1 to 3 words) conveying the element's purpose.</param>
    /// <param name="description">Additional assistive-technology description, instructions, or action outcome.</param>
    /// <param name="live">Controls screen reader live-region announcements (WAI-ARIA <c>aria-live</c>).</param>
    /// <param name="hidden">When <see langword="true"/>, hides the element and its children from assistive technologies.</param>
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

    /// <summary>Short accessible label conveying the purpose or intent of the element.</summary>
    [BuilderProperty("label", Order = 0)]
    public DynamicString? Label { get; set; }

    /// <summary>Additional assistive-technology guidance, format requirements, or action result.</summary>
    [BuilderProperty("description", Order = 1)]
    public DynamicString? Description { get; set; }

    /// <summary>Controls screen reader announcements for dynamic updates (WAI-ARIA <c>aria-live</c>).</summary>
    [BuilderProperty("live", Order = 2)]
    public OpenEnum<AccessibilityLive>? Live { get; set; }

    /// <summary>When <see langword="true"/>, hides the element and its children from assistive technologies.</summary>
    [BuilderProperty("hidden", Order = 3)]
    public DynamicBoolean? Hidden { get; set; }

    /// <summary>Deserializes and validates <see cref="AccessibilityAttributes"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="AccessibilityAttributes"/> instance.</returns>
    public static AccessibilityAttributes FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AccessibilityAttributes>(json, options);

    /// <inheritdoc />
    public bool Equals(AccessibilityAttributes? other) =>
        other is not null
        && Equals(Label, other.Label)
        && Equals(Description, other.Description)
        && Nullable.Equals(Live, other.Live)
        && Equals(Hidden, other.Hidden);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is AccessibilityAttributes other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Label, Description, Live, Hidden);
}
