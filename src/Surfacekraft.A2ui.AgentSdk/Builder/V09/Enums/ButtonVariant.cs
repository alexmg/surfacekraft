namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Visual style variant hint for a <see cref="Button"/> component.</summary>
public enum ButtonVariant
{
    /// <summary>Standard default button style.</summary>
    [BuilderEnumValue("default")] Default,
    /// <summary>Primary call-to-action button style.</summary>
    [BuilderEnumValue("primary")] Primary,
    /// <summary>Button with no visual border or background, appearing like a clickable link.</summary>
    [BuilderEnumValue("borderless")] Borderless,
}
