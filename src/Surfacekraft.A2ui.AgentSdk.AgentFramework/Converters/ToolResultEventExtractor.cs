
namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Extracts a tool name and result dictionary from an agent event, returning <see langword="true"/> when present.
/// </summary>
public delegate bool ToolResultEventExtractor<in TEvent>(
    TEvent @event,
    out string toolName,
    out IReadOnlyDictionary<string, object> toolResult);
