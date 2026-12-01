using System.Text.Json.Nodes;
using A2ui.AgentSdk.InferenceFormats.Shared;
using A2ui.AgentSdk.Parser;
using A2ui.AgentSdk.Prompt;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressFormat : InferenceFormat
{
    public const string Name = "express";

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly string? _version;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly ExpressCompiler _compiler;
    private readonly ExpressDecompiler _decompiler;
    private readonly ExpressPromptGenerator _promptGenerator;
    private readonly ExpressParser _parser;

    public ExpressFormat(
        IEnumerable<A2uiCatalog> catalogs,
        IEnumerable<IEnumerable<JsonObject>>? examples = null,
        IEnumerable<string>? allowedMessages = null,
        string surfaceId = "main",
        string? version = null,
        IEnumerable<string>? progressiveKeys = null,
        AgentCallableFunctions? agentConnectedFunctions = null)
    {
        _catalogs = CatalogHelpers.CheckMixedCatalogs(catalogs);
        _examples = examples?.Select(t => (IReadOnlyList<JsonObject>)t.Select(m => (JsonObject)m.DeepClone()).ToList()).ToList();
        _allowedMessages = allowedMessages?.ToList();
        SurfaceId = surfaceId;
        _version = version;
        _progressiveKeys = progressiveKeys is not null
            ? new HashSet<string>(progressiveKeys, StringComparer.Ordinal)
            : ExpressParser.DefaultProgressiveKeys;
        agentConnectedFunctions?.ValidateAgainstCatalogs(_catalogs);
        _compiler = new ExpressCompiler(_catalogs, _version);
        _decompiler = new ExpressDecompiler(_catalogs, _version);
        _promptGenerator = new ExpressPromptGenerator(
            _catalogs,
            examples: _examples,
            allowedMessages: _allowedMessages,
            version: _version,
            agentConnectedFunctions: agentConnectedFunctions,
            decompiler: _decompiler);
        _parser = new ExpressParser(_catalogs, _compiler, SurfaceId, _version, _progressiveKeys);
    }

    public ExpressFormat(
        IEnumerable<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions)
        : this(catalogs, examples: null, allowedMessages: null, surfaceId: "main", version: null, progressiveKeys: null, agentConnectedFunctions: agentConnectedFunctions)
    {
    }

    public string SurfaceId { get; }
    public string Version => _version ?? CatalogHelpers.CatalogsProtocolVersion(_catalogs);
    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    public IReadOnlyList<IReadOnlyList<JsonObject>>? Examples => _examples;
    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;
    public override bool SupportsStreaming => true;
    public override PromptGenerator PromptGenerator => _promptGenerator;
    public override FormatParser Parser => _parser;

    public override FormatParser CreateParser() =>
        new ExpressParser(_catalogs, _compiler, SurfaceId, _version, _progressiveKeys);

    public override ResponseStream CreateResponseStream(RendererState? state = null) =>
        new ExpressResponseStream(_catalogs, state, _parser, progressiveKeys: _progressiveKeys);

    public override string Decompile(IEnumerable<JsonObject> messages) =>
        _decompiler.Decompile(messages, includeTags: true);
}
