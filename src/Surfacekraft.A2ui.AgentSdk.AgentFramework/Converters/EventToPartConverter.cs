using System.Runtime.CompilerServices;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Converts agent framework events into <see cref="A2uiDataPart"/> instances by inspecting tool results and/or text.
/// </summary>
/// <typeparam name="TEvent">Type of the source agent event.</typeparam>
public sealed class EventToPartConverter<TEvent>
{
    private readonly TextEventExtractor<TEvent>? _textEventExtractor;
    private readonly ToolResultEventExtractor<TEvent>? _toolResultEventExtractor;
    private readonly TextToPartConverter _textToPartConverter;
    private readonly A2uiValidator? _validator;
    private readonly A2uiVersion? _version;
    private readonly EventTextMode _textMode;

    /// <summary>
    /// Initializes a new <see cref="EventToPartConverter{TEvent}"/> with at least one event extractor delegate.
    /// </summary>
    public EventToPartConverter(
        TextEventExtractor<TEvent>? textEventExtractor = null,
        ToolResultEventExtractor<TEvent>? toolResultEventExtractor = null,
        A2uiCatalog? catalog = null,
        A2uiValidator? validator = null,
        A2uiVersion? version = null,
        EventTextMode textMode = EventTextMode.CompleteResponse)
    {
        if (textEventExtractor is null && toolResultEventExtractor is null)
        {
            throw new InvalidOperationException(
                "At least one event extractor must be configured.");
        }

        _textEventExtractor = textEventExtractor;
        _toolResultEventExtractor = toolResultEventExtractor;
        _textToPartConverter = new TextToPartConverter(catalog, version);
        _validator = validator;
        _version = version ?? catalog?.Version;
        _textMode = textMode;
    }

    /// <summary>Extracts all <see cref="A2uiDataPart"/> payloads found in <paramref name="event"/>.</summary>
    public IReadOnlyList<A2uiDataPart> ConvertEvent(TEvent @event)
    {
        ArgumentNullException.ThrowIfNull(@event);
        var output = new List<A2uiDataPart>();

        if (_toolResultEventExtractor is not null &&
            _toolResultEventExtractor(@event, out var toolName, out var toolResult) &&
            string.Equals(toolName, SendA2uiToClientToolset.ToolName, StringComparison.Ordinal))
        {
            output.AddRange(ToolToPartConverter.ConvertFromToolResultParts(toolResult, _version));
        }

        if (_textEventExtractor is not null &&
            _textEventExtractor(@event, out var text) &&
            !string.IsNullOrWhiteSpace(text))
        {
            if (_textMode == EventTextMode.CompleteResponse &&
                !Surfacekraft.A2ui.AgentSdk.Parser.A2uiResponseParser.HasA2uiParts(text))
            {
                return output;
            }

            var textParts = _textMode == EventTextMode.StreamingChunk
                ? _textToPartConverter.ProcessChunk(text)
                : _textToPartConverter.ConvertText(text, _validator);
            output.AddRange(textParts);
        }

        return output;
    }

    /// <summary>Converts a single event into an <see cref="EventConversionResult{TEvent}"/>.</summary>
    public EventConversionResult<TEvent> Convert(TEvent @event) =>
        new(@event, ConvertEvent(@event));

    /// <summary>Streams <paramref name="events"/> and yields an <see cref="EventConversionResult{TEvent}"/> for each item.</summary>
    public async IAsyncEnumerable<EventConversionResult<TEvent>> ConvertAsync(
        IAsyncEnumerable<TEvent> events,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);

        await foreach (var @event in events.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return Convert(@event);
        }
    }
}
