using System.Text.Json.Nodes;
using A2ui.AgentSdk.InferenceFormats.Shared;
using A2ui.AgentSdk.Parser;
using A2ui.AgentSdk.Prompt;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats.DirectJson;

public sealed class DirectJsonFormat : InferenceFormat
{
    public const string Name = "direct_json";

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly bool _bufferIncompleteComponents;
    private readonly DirectJsonDecompiler _decompiler;
    private DirectJsonPromptGenerator? _promptGenerator;

    public DirectJsonFormat(
        IEnumerable<A2uiCatalog> catalogs,
        IEnumerable<IEnumerable<JsonObject>>? examples = null,
        IEnumerable<string>? allowedMessages = null,
        IEnumerable<string>? progressiveKeys = null,
        bool bufferIncompleteComponents = false,
        AgentCallableFunctions? agentConnectedFunctions = null)
    {
        _catalogs = CatalogHelpers.CheckCatalogs(catalogs);
        agentConnectedFunctions?.ValidateAgainstCatalogs(_catalogs);
        _examples = examples?.Select(t => (IReadOnlyList<JsonObject>)t.Select(m => (JsonObject)m.DeepClone()).ToList()).ToList();
        _allowedMessages = allowedMessages?.ToList();
        _progressiveKeys = progressiveKeys is not null
            ? progressiveKeys.ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        _bufferIncompleteComponents = bufferIncompleteComponents;
        _decompiler = new DirectJsonDecompiler(_catalogs);
    }

    public DirectJsonFormat(
        IEnumerable<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions)
        : this(
            catalogs,
            examples: null,
            allowedMessages: null,
            progressiveKeys: null,
            bufferIncompleteComponents: false,
            agentConnectedFunctions: agentConnectedFunctions)
    {
    }

    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    public IReadOnlyList<IReadOnlyList<JsonObject>>? Examples => _examples;
    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;
    public bool BufferIncompleteComponents => _bufferIncompleteComponents;

    public override PromptGenerator PromptGenerator =>
        _promptGenerator ??= new DirectJsonPromptGenerator(
            _catalogs,
            examples: _examples,
            allowedMessages: _allowedMessages,
            decompiler: _decompiler);

    public override FormatParser CreateParser() =>
        new DirectJsonParser(
            _catalogs,
            progressiveKeys: _progressiveKeys,
            bufferIncompleteComponents: _bufferIncompleteComponents);

    public override ResponseStream CreateResponseStream(RendererState? state = null) =>
        new DirectJsonResponseStream(
            _catalogs,
            state,
            progressiveKeys: _progressiveKeys,
            bufferIncompleteComponents: _bufferIncompleteComponents);

    public override string Decompile(IEnumerable<JsonObject> messages) =>
        _decompiler.Decompile(messages, includeTags: true);
}
