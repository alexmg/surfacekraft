using Surfacekraft.A2ui.AgentSdk.A2a;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Pairs an original framework event with any <see cref="A2uiDataPart"/> items extracted from it.
/// </summary>
/// <typeparam name="TEvent">Type of the source agent event.</typeparam>
/// <param name="Event">The source event that was inspected.</param>
/// <param name="Parts">The A2UI data parts extracted from the event.</param>
public sealed record EventConversionResult<TEvent>(TEvent Event, IReadOnlyList<A2uiDataPart> Parts);
