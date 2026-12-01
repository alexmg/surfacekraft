
namespace A2ui.AgentSdk.AgentFramework;

public delegate bool ToolResultEventExtractor<in TEvent>(
    TEvent @event,
    out string toolName,
    out IReadOnlyDictionary<string, object> toolResult);
