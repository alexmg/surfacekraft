namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Input field variant hint for a <see cref="TextField"/> component.</summary>
public enum TextFieldVariant
{
    /// <summary>Multi-line text input field (<c>"longText"</c>).</summary>
    [BuilderEnumValue("longText")] LongText,

    /// <summary>Numeric input field (<c>"number"</c>).</summary>
    [BuilderEnumValue("number")] Number,

    /// <summary>Single-line text input field (<c>"shortText"</c>).</summary>
    [BuilderEnumValue("shortText")] ShortText,

    /// <summary>Masked input field for sensitive values such as passwords (<c>"obscured"</c>).</summary>
    [BuilderEnumValue("obscured")] Obscured,
}
