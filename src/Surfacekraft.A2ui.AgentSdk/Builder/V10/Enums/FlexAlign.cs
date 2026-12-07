namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Cross-axis alignment of children in a <see cref="Row"/> or <see cref="Column"/> container.</summary>
public enum FlexAlign
{
    /// <summary>Centers children along the cross axis (<c>"center"</c>).</summary>
    [BuilderEnumValue("center")] Center,

    /// <summary>Aligns children to the end of the cross axis (<c>"end"</c>).</summary>
    [BuilderEnumValue("end")] End,

    /// <summary>Aligns children to the start of the cross axis (<c>"start"</c>).</summary>
    [BuilderEnumValue("start")] Start,

    /// <summary>Stretches children to fill the cross axis (<c>"stretch"</c>).</summary>
    [BuilderEnumValue("stretch")] Stretch,
}
