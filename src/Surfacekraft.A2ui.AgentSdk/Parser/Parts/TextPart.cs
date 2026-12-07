using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// A slice of plain conversational text outside any A2UI block.
/// </summary>
public sealed class TextPart : ResponsePart
{
    /// <summary>
    /// Initializes a new <see cref="TextPart"/> containing plain conversational <paramref name="text"/>.
    /// </summary>
    public TextPart(string text)
        : base(text, (JsonArray?)null)
    {
    }
}
