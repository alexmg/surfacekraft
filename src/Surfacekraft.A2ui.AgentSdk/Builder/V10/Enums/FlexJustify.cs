namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Main-axis distribution of children in a <see cref="Row"/> or <see cref="Column"/> container.</summary>
public enum FlexJustify
{
    /// <summary>Packs children toward the start of the main axis (<c>"start"</c>).</summary>
    [BuilderEnumValue("start")] Start,

    /// <summary>Centers children along the main axis (<c>"center"</c>).</summary>
    [BuilderEnumValue("center")] Center,

    /// <summary>Packs children toward the end of the main axis (<c>"end"</c>).</summary>
    [BuilderEnumValue("end")] End,

    /// <summary>Distributes children evenly with the first at the start and the last at the end (<c>"spaceBetween"</c>).</summary>
    [BuilderEnumValue("spaceBetween")] SpaceBetween,

    /// <summary>Distributes children evenly with equal space around each item (<c>"spaceAround"</c>).</summary>
    [BuilderEnumValue("spaceAround")] SpaceAround,

    /// <summary>Distributes children with equal spacing between all items and edges (<c>"spaceEvenly"</c>).</summary>
    [BuilderEnumValue("spaceEvenly")] SpaceEvenly,

    /// <summary>Stretches children to fill the available main-axis space (<c>"stretch"</c>).</summary>
    [BuilderEnumValue("stretch")] Stretch,
}
