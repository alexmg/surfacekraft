using System.Text.Json.Nodes;
using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.InferenceFormats.DirectJson;

public sealed class DirectJsonFormatFactory : InferenceFormatFactory
{
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly bool _bufferIncompleteComponents;

    public DirectJsonFormatFactory(
        IEnumerable<string>? allowedMessages = null,
        IEnumerable<string>? progressiveKeys = null,
        bool bufferIncompleteComponents = false)
    {
        _allowedMessages = allowedMessages?.ToList();
        _progressiveKeys = progressiveKeys is not null
            ? progressiveKeys.ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        _bufferIncompleteComponents = bufferIncompleteComponents;
    }

    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;
    public bool BufferIncompleteComponents => _bufferIncompleteComponents;

    public override InferenceFormat CreateFormat(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples = null) =>
        new DirectJsonFormat(
            catalogs,
            examples: examples,
            allowedMessages: _allowedMessages,
            progressiveKeys: _progressiveKeys,
            bufferIncompleteComponents: _bufferIncompleteComponents);
}
