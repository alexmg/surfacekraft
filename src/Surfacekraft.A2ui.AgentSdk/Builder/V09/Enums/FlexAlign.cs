namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Cross-axis alignment for <see cref="Row"/> and <see cref="Column"/> layout components.</summary>
public enum FlexAlign
{
    /// <summary>Centers children along the cross axis.</summary>
    [BuilderEnumValue("center")] Center,
    /// <summary>Aligns children to the end of the cross axis.</summary>
    [BuilderEnumValue("end")] End,
    /// <summary>Aligns children to the start of the cross axis.</summary>
    [BuilderEnumValue("start")] Start,
    /// <summary>Stretches children to fill the cross axis.</summary>
    [BuilderEnumValue("stretch")] Stretch,
}
