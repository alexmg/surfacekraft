using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Parser;

/// <summary>
/// A slice of plain conversational text outside any A2UI block.
/// </summary>
public sealed class TextPart : ResponsePart
{
    public TextPart(string text)
        : base(text, (JsonArray?)null)
    {
    }
}
