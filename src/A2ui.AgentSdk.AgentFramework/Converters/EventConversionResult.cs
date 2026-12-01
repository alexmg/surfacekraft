using A2ui.AgentSdk.A2A;

namespace A2ui.AgentSdk.AgentFramework;

public sealed record EventConversionResult<TEvent>(TEvent Event, IReadOnlyList<A2uiDataPart> Parts);
