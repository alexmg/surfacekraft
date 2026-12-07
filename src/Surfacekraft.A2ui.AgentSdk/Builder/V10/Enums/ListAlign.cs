namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Cross-axis alignment of items in a <see cref="List"/> component.</summary>
public enum ListAlign
{
    /// <summary>Aligns items to the start of the cross axis (<c>"start"</c>).</summary>
    [BuilderEnumValue("start")] Start,

    /// <summary>Centers items along the cross axis (<c>"center"</c>).</summary>
    [BuilderEnumValue("center")] Center,

    /// <summary>Aligns items to the end of the cross axis (<c>"end"</c>).</summary>
    [BuilderEnumValue("end")] End,

    /// <summary>Stretches items to fill the cross axis (<c>"stretch"</c>).</summary>
    [BuilderEnumValue("stretch")] Stretch,
}
