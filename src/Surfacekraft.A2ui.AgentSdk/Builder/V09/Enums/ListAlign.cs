namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Cross-axis alignment for items in a <see cref="List"/> component.</summary>
public enum ListAlign
{
    /// <summary>Aligns items to the start of the cross axis.</summary>
    [BuilderEnumValue("start")] Start,
    /// <summary>Centers items along the cross axis.</summary>
    [BuilderEnumValue("center")] Center,
    /// <summary>Aligns items to the end of the cross axis.</summary>
    [BuilderEnumValue("end")] End,
    /// <summary>Stretches items to fill the cross axis.</summary>
    [BuilderEnumValue("stretch")] Stretch,
}
