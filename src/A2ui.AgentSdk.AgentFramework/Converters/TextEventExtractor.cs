
namespace A2ui.AgentSdk.AgentFramework;

public delegate bool TextEventExtractor<in TEvent>(TEvent @event, out string text);
