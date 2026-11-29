using System.Runtime.CompilerServices;
using A2ui.AgentSdk.A2A;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.AgentFramework;

public enum EventTextMode
{
    CompleteResponse,
    StreamingChunk,
}

public delegate bool TextEventExtractor<in TEvent>(TEvent @event, out string text);

public delegate bool ToolResultEventExtractor<in TEvent>(
    TEvent @event,
    out string toolName,
    out IReadOnlyDictionary<string, object> toolResult);

public sealed record EventConversionResult<TEvent>(TEvent Event, IReadOnlyList<A2uiDataPart> Parts);

public sealed class EventToPartConverter<TEvent>
{
    private readonly TextEventExtractor<TEvent>? _textEventExtractor;
    private readonly ToolResultEventExtractor<TEvent>? _toolResultEventExtractor;
    private readonly TextToPartConverter _textToPartConverter;
    private readonly A2uiValidator? _validator;
    private readonly A2uiVersion? _version;
    private readonly EventTextMode _textMode;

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
                !A2ui.AgentSdk.Parser.A2uiResponseParser.HasA2uiParts(text))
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

    public EventConversionResult<TEvent> Convert(TEvent @event) =>
        new(@event, ConvertEvent(@event));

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
