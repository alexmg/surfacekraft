namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Input field presentation variant for a <see cref="TextField"/> component.</summary>
public enum TextFieldVariant
{
    /// <summary>Multi-line text area input.</summary>
    [BuilderEnumValue("longText")] LongText,
    /// <summary>Numeric input field.</summary>
    [BuilderEnumValue("number")] Number,
    /// <summary>Single-line text input.</summary>
    [BuilderEnumValue("shortText")] ShortText,
    /// <summary>Masked or password text input.</summary>
    [BuilderEnumValue("obscured")] Obscured,
}
