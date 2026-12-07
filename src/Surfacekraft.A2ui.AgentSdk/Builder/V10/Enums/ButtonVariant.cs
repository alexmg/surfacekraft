namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Visual style hint for a <see cref="Button"/> component.</summary>
public enum ButtonVariant
{
    /// <summary>Standard default button appearance (<c>"default"</c>).</summary>
    [BuilderEnumValue("default")] Default,

    /// <summary>Main call-to-action button appearance (<c>"primary"</c>).</summary>
    [BuilderEnumValue("primary")] Primary,

    /// <summary>Button with no visual border or background, resembling a clickable link (<c>"borderless"</c>).</summary>
    [BuilderEnumValue("borderless")] Borderless,
}
