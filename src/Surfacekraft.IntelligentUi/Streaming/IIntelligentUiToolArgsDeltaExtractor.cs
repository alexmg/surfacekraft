using Microsoft.Extensions.AI;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Stateful per-run extractor that inspects provider-specific <see cref="ChatResponseUpdate.RawRepresentation"/>
/// payloads to surface incremental <see cref="IntelligentUiToolArgsDeltaContent"/> fragments during streaming.
/// </summary>
public interface IIntelligentUiToolArgsDeltaExtractor
{
    /// <summary>
    /// Extracts zero or more incremental tool-call argument deltas from <paramref name="update"/>.
    /// </summary>
    IEnumerable<IntelligentUiToolArgsDeltaContent> Extract(ChatResponseUpdate update);
}
