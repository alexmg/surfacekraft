
namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// A segment of an unwrapped LLM response containing text or raw A2UI.
/// </summary>
public sealed record RawResponsePart(ResponsePart Part, bool IsFinal = true);
