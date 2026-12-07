namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Size and style hint for an <see cref="Image"/> component.</summary>
public enum ImageVariant
{
    /// <summary>Small icon-sized image (<c>"icon"</c>).</summary>
    [BuilderEnumValue("icon")] Icon,

    /// <summary>User avatar image (<c>"avatar"</c>).</summary>
    [BuilderEnumValue("avatar")] Avatar,

    /// <summary>Small featured image (<c>"smallFeature"</c>).</summary>
    [BuilderEnumValue("smallFeature")] SmallFeature,

    /// <summary>Medium featured image (<c>"mediumFeature"</c>).</summary>
    [BuilderEnumValue("mediumFeature")] MediumFeature,

    /// <summary>Large featured image (<c>"largeFeature"</c>).</summary>
    [BuilderEnumValue("largeFeature")] LargeFeature,

    /// <summary>Wide header or banner image (<c>"header"</c>).</summary>
    [BuilderEnumValue("header")] Header,
}
