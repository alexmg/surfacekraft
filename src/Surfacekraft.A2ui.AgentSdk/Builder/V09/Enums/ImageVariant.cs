namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Size and style hint for an <see cref="Image"/> component.</summary>
public enum ImageVariant
{
    /// <summary>Small icon-sized image.</summary>
    [BuilderEnumValue("icon")] Icon,
    /// <summary>Circular or square user avatar image.</summary>
    [BuilderEnumValue("avatar")] Avatar,
    /// <summary>Small feature image.</summary>
    [BuilderEnumValue("smallFeature")] SmallFeature,
    /// <summary>Medium feature image.</summary>
    [BuilderEnumValue("mediumFeature")] MediumFeature,
    /// <summary>Large feature image.</summary>
    [BuilderEnumValue("largeFeature")] LargeFeature,
    /// <summary>Full-width header banner image.</summary>
    [BuilderEnumValue("header")] Header,
}
