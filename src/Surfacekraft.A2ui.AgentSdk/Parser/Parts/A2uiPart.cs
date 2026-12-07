using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// A2UI messages compiled from one A2UI block (or progressive step).
/// </summary>
public sealed class A2uiPart : ResponsePart
{
    /// <inheritdoc />
    public override IReadOnlyList<JsonObject> A2ui { get; }

    /// <summary>
    /// Initializes a new <see cref="A2uiPart"/> from compiled A2UI message objects.
    /// </summary>
    public A2uiPart(IReadOnlyList<JsonObject> a2ui)
        : base("", a2ui)
    {
        A2ui = a2ui;
    }

    /// <summary>
    /// Initializes a new <see cref="A2uiPart"/> by cloning message objects from a <see cref="JsonArray"/>.
    /// </summary>
    public A2uiPart(JsonArray a2uiJson)
        : base("", a2uiJson)
    {
        A2ui = a2uiJson.OfType<JsonObject>().Select(m => (JsonObject)m.DeepClone()).ToList();
    }
}
