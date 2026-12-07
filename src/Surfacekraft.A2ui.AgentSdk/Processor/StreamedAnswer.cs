using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Processor;

/// <summary>
/// Reads one streamed model response for an app that is both the agent and the renderer,
/// keeping the answer's parts (text, created surfaces, and rejected blocks) in order.
/// </summary>
public sealed class StreamedAnswer
{
    private readonly ResponseStream _stream;
    private List<AnswerPart> _parts = [];
    private bool _inText;

    /// <summary>
    /// Opens a streamed answer on <paramref name="processor"/> backed by <paramref name="renderer"/>
    /// (or a new <see cref="RendererState"/> created from the processor's active catalogs).
    /// </summary>
    /// <exception cref="A2uiCatalogError">
    /// Thrown when <paramref name="renderer"/> does not hold the processor's active catalogs in the same order.
    /// </exception>
    public StreamedAnswer(A2uiRequestProcessor processor, RendererState? renderer = null)
    {
        ArgumentNullException.ThrowIfNull(processor);
        Renderer = renderer ?? processor.CreateState();
        _stream = processor.OpenStream(state: Renderer, afterRejectedBlock: "continue");
    }

    /// <summary>
    /// The renderer state receiving surfaces applied by this answer.
    /// </summary>
    public RendererState Renderer { get; }

    /// <summary>
    /// Snapshot of the answer parts received so far, replaced whenever the parts change.
    /// </summary>
    public IReadOnlyList<AnswerPart> Parts => _parts;

    /// <summary>
    /// Whether the underlying stream currently ends inside an A2UI block.
    /// </summary>
    public bool IsInBlock => _stream.IsInBlock;

    /// <summary>
    /// Feeds the next streamed response chunk and updates <see cref="Parts"/>.
    /// </summary>
    public void Feed(string chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        Consume(_stream.Feed(chunk));
    }

    /// <summary>
    /// Closes the underlying response stream, flushing any trailing held text or unclosed-block error.
    /// </summary>
    public void Close() => Consume(_stream.Close());

    private void Consume(IReadOnlyList<StreamPart> streamParts)
    {
        if (streamParts.Count == 0)
        {
            return;
        }

        var next = new List<AnswerPart>(_parts);
        foreach (var part in streamParts)
        {
            if (part is TextPart textPart)
            {
                if (_inText && next.Count > 0 && next[^1] is AnswerTextPart prevText)
                {
                    next[^1] = new AnswerTextPart(prevText.Text + textPart.Text);
                }
                else
                {
                    next.Add(new AnswerTextPart(textPart.Text));
                }

                _inText = true;
                continue;
            }

            _inText = false;

            if (part is ErrorPart errorPart)
            {
                next.Add(new AnswerErrorPart(errorPart.Error));
                continue;
            }

            if (part is A2uiPart a2uiPart)
            {
                foreach (var message in a2uiPart.A2ui)
                {
                    var createdId = SurfaceIdOf(message, "createSurface")
                        ?? SurfaceIdOf(message, "beginRendering");
                    if (createdId is not null)
                    {
                        var surface = Renderer.GetSurface(createdId);
                        if (surface is not null &&
                            !next.Any(p => p is AnswerSurfacePart sp && sp.Surface.Id == createdId))
                        {
                            next.Add(new AnswerSurfacePart(surface));
                        }
                    }

                    var deletedId = SurfaceIdOf(message, "deleteSurface");
                    if (deletedId is not null)
                    {
                        var idx = next.FindIndex(p => p is AnswerSurfacePart sp && sp.Surface.Id == deletedId);
                        if (idx >= 0)
                        {
                            next.RemoveAt(idx);
                        }
                    }
                }
            }
        }

        // If a later rejected block rolled back RendererState via snapshot restore,
        // update existing AnswerSurfacePart references to point to the live SurfaceState instance.
        for (var i = 0; i < next.Count; i++)
        {
            if (next[i] is AnswerSurfacePart sp &&
                Renderer.GetSurface(sp.Surface.Id) is { } currentSurface &&
                !ReferenceEquals(sp.Surface, currentSurface))
            {
                next[i] = new AnswerSurfacePart(currentSurface);
            }
        }

        _parts = next;
    }

    private static string? SurfaceIdOf(JsonObject message, string action) =>
        message[action] is JsonObject body &&
        body["surfaceId"] is JsonValue sidVal &&
        sidVal.TryGetValue<string>(out var sid)
            ? sid
            : null;
}
