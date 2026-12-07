
namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// A part yielded by a <see cref="ResponseStream"/>.
/// Either a <see cref="TextPart"/>, <see cref="A2uiPart"/>, or <see cref="ErrorPart"/>.
/// Also preserves backward-compatible properties (<see cref="ResponsePart.Text"/> and <see cref="ResponsePart.A2uiJson"/>)
/// on <see cref="ResponsePart"/>.
/// </summary>
public abstract class StreamPart
{
}
