namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Base typographic style hint for a <see cref="Text"/> component.</summary>
public enum TextVariant
{
    /// <summary>Level 1 heading style.</summary>
    [BuilderEnumValue("h1")] H1,
    /// <summary>Level 2 heading style.</summary>
    [BuilderEnumValue("h2")] H2,
    /// <summary>Level 3 heading style.</summary>
    [BuilderEnumValue("h3")] H3,
    /// <summary>Level 4 heading style.</summary>
    [BuilderEnumValue("h4")] H4,
    /// <summary>Level 5 heading style.</summary>
    [BuilderEnumValue("h5")] H5,
    /// <summary>Small caption text style.</summary>
    [BuilderEnumValue("caption")] Caption,
    /// <summary>Default body text style.</summary>
    [BuilderEnumValue("body")] Body,
}
