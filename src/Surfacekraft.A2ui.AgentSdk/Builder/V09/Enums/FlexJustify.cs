namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Main-axis distribution for <see cref="Row"/> and <see cref="Column"/> layout components.</summary>
public enum FlexJustify
{
    /// <summary>Packs children toward the start of the main axis.</summary>
    [BuilderEnumValue("start")] Start,
    /// <summary>Centers children along the main axis.</summary>
    [BuilderEnumValue("center")] Center,
    /// <summary>Packs children toward the end of the main axis.</summary>
    [BuilderEnumValue("end")] End,
    /// <summary>Distributes children evenly with the first at the start and the last at the end.</summary>
    [BuilderEnumValue("spaceBetween")] SpaceBetween,
    /// <summary>Distributes children evenly with equal half-size space around the ends.</summary>
    [BuilderEnumValue("spaceAround")] SpaceAround,
    /// <summary>Distributes children with equal space between adjacent items and edges.</summary>
    [BuilderEnumValue("spaceEvenly")] SpaceEvenly,
    /// <summary>Stretches children to fill the main axis.</summary>
    [BuilderEnumValue("stretch")] Stretch,
}
