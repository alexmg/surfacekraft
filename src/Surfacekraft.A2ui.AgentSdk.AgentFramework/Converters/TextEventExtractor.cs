
namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Extracts text content from an agent event, returning <see langword="true"/> when text is present.
/// </summary>
public delegate bool TextEventExtractor<in TEvent>(TEvent @event, out string text);
