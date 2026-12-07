using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 accessibility attributes attached to components.</summary>
public sealed class AccessibilityAttributes : BuilderBaseModel, IEquatable<AccessibilityAttributes>
{
    /// <summary>Initializes a new <see cref="AccessibilityAttributes"/> instance.</summary>
    /// <param name="label">A short string used by assistive technologies to convey the element's purpose.</param>
    /// <param name="description">Additional instructions, format requirements, or outcome details for assistive technologies.</param>
    public AccessibilityAttributes(
        DynamicString? label = null,
        DynamicString? description = null)
    {
        Label = label;
        Description = description;
    }

    /// <summary>A short label used by assistive technologies to convey the purpose or intent of an element.</summary>
    [BuilderProperty("label", Order = 0)]
    public DynamicString? Label { get; set; }

    /// <summary>Additional information provided by assistive technologies about an element.</summary>
    [BuilderProperty("description", Order = 1)]
    public DynamicString? Description { get; set; }

    /// <summary>Deserializes and validates <see cref="AccessibilityAttributes"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="AccessibilityAttributes"/> instance.</returns>
    public static AccessibilityAttributes FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<AccessibilityAttributes>(json, options);

    /// <inheritdoc />
    public bool Equals(AccessibilityAttributes? other) =>
        other is not null && Equals(Label, other.Label) && Equals(Description, other.Description);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is AccessibilityAttributes other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Label, Description);
}
