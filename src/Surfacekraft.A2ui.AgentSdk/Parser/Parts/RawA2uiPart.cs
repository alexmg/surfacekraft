using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// An uncompiled A2UI string block extracted from an LLM response,
/// or extracted message dictionaries for backward compatibility.
/// </summary>
public sealed class RawA2uiPart : ResponsePart
{
    /// <inheritdoc />
    public override IReadOnlyList<JsonObject> A2ui { get; }

    /// <summary>
    /// Raw uncompiled payload text inside sentinel tags (or empty when constructed from parsed messages).
    /// </summary>
    public string A2uiRaw { get; }

    /// <summary>
    /// Initializes a new <see cref="RawA2uiPart"/> holding uncompiled raw A2UI payload text.
    /// </summary>
    public RawA2uiPart(string a2uiRaw)
        : base("", (JsonArray?)null)
    {
        A2uiRaw = a2uiRaw;
        A2ui = [];
    }

    /// <summary>
    /// Initializes a new <see cref="RawA2uiPart"/> from extracted A2UI message objects.
    /// </summary>
    public RawA2uiPart(IReadOnlyList<JsonObject> a2ui)
        : base("", a2ui)
    {
        A2uiRaw = "";
        A2ui = a2ui;
    }
}
