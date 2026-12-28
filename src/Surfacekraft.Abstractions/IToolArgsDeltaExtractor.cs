using Microsoft.Extensions.AI;

namespace Surfacekraft.Abstractions;

/// <summary>
/// Stateful per-stream plugin contract that extracts incremental <see cref="ToolArgsDeltaContent"/> fragments
/// from provider-specific <see cref="ChatResponseUpdate.RawRepresentation"/> payloads without reflection.
/// </summary>
public interface IToolArgsDeltaExtractor
{
    /// <summary>
    /// Returns <see langword="true"/> when this extractor recognizes <paramref name="update"/>
    /// (typically by checking the runtime type of <see cref="ChatResponseUpdate.RawRepresentation"/>).
    /// </summary>
    bool CanExtract(ChatResponseUpdate update);

    /// <summary>
    /// Inspects <paramref name="update"/> and returns any incremental tool-call argument deltas.
    /// </summary>
    IEnumerable<ToolArgsDeltaContent> Extract(ChatResponseUpdate update);
}
