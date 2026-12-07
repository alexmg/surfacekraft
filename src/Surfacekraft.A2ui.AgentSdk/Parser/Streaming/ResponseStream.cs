using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Incrementally parses a chunked LLM response for one inference format.
/// </summary>
public abstract class ResponseStream
{
    /// <summary>
    /// Gets the renderer state associated with this stream, if any.
    /// </summary>
    public virtual RendererState? State => null;

    /// <summary>
    /// Gets a value indicating whether the stream is currently inside an unclosed A2UI block.
    /// </summary>
    public virtual bool IsInBlock => false;

    /// <summary>
    /// Appends the next chunk of streamed model output and returns any emitted stream parts.
    /// </summary>
    public abstract IReadOnlyList<StreamPart> Append(string chunk);

    /// <summary>
    /// Finalizes the stream, flushing remaining text and validating any unclosed blocks.
    /// </summary>
    public abstract IReadOnlyList<StreamPart> FinalizeStream();

    /// <summary>
    /// Alias for <see cref="Append"/> that feeds a chunk of streamed model output.
    /// </summary>
    public virtual IReadOnlyList<StreamPart> Feed(string chunk) => Append(chunk);

    /// <summary>
    /// Alias for <see cref="FinalizeStream"/> that closes and flushes the stream.
    /// </summary>
    public virtual IReadOnlyList<StreamPart> Close() => FinalizeStream();
}
