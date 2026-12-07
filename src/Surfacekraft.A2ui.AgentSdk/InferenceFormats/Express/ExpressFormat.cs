using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Prompt;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Inference format that instructs LLMs to emit compact A2UI Express DSL inside <c>&lt;a2ui&gt;</c> blocks.
/// </summary>
public sealed class ExpressFormat : InferenceFormat
{
    /// <summary>
    /// The canonical format identifier (<c>"express"</c>).
    /// </summary>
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

    /// <summary>
    /// Initializes a new <see cref="ExpressFormat"/> bound to the specified catalogs and options.
    /// </summary>
    /// <param name="catalogs">The catalogs supported by this format (single catalog, or multiple catalogs on v1.0+).</param>
    /// <param name="examples">Optional conversation-turn examples represented as A2UI message sequences.</param>
    /// <param name="allowedMessages">Optional allowlist of A2UI message types included in generated prompts.</param>
    /// <param name="surfaceId">Default surface identifier used when Express statements omit <c>surface(...)</c>.</param>
    /// <param name="version">Optional protocol version override; defaults to the version shared by <paramref name="catalogs"/>.</param>
    /// <param name="progressiveKeys">Optional property keys whose string values may be emitted progressively while streaming.</param>
    /// <param name="agentConnectedFunctions">Optional agent-callable function configuration validated against <paramref name="catalogs"/>.</param>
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

    /// <summary>
    /// Initializes a new <see cref="ExpressFormat"/> with the specified catalogs and agent-callable functions.
    /// </summary>
    /// <param name="catalogs">The catalogs supported by this format.</param>
    /// <param name="agentConnectedFunctions">Optional agent-callable function configuration validated against <paramref name="catalogs"/>.</param>
    public ExpressFormat(
        IEnumerable<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions)
        : this(catalogs, examples: null, allowedMessages: null, surfaceId: "main", version: null, progressiveKeys: null, agentConnectedFunctions: agentConnectedFunctions)
    {
    }

    /// <summary>
    /// Gets the default surface identifier used when Express statements omit an explicit <c>surface(...)</c> directive.
    /// </summary>
    public string SurfaceId { get; }

    /// <summary>
    /// Gets the target wire-format protocol version string for this format.
    /// </summary>
    public string Version => _version ?? CatalogHelpers.CatalogsProtocolVersion(_catalogs);

    /// <inheritdoc />
    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;

    /// <summary>
    /// Gets the optional few-shot example message turns configured for prompt generation.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<JsonObject>>? Examples => _examples;

    /// <summary>
    /// Gets the optional allowlist of A2UI message types included in generated prompts.
    /// </summary>
    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;

    /// <summary>
    /// Gets the property keys whose string values may be emitted progressively while streaming.
    /// </summary>
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;

    /// <inheritdoc />
    public override bool SupportsStreaming => true;

    /// <inheritdoc />
    public override PromptGenerator PromptGenerator => _promptGenerator;

    /// <inheritdoc />
    public override FormatParser Parser => _parser;

    /// <inheritdoc />
    public override FormatParser CreateParser() =>
        new ExpressParser(_catalogs, _compiler, SurfaceId, _version, _progressiveKeys);

    /// <inheritdoc />
    public override ResponseStream CreateResponseStream(RendererState? state = null) =>
        new ExpressResponseStream(_catalogs, state, _parser, progressiveKeys: _progressiveKeys);

    /// <inheritdoc />
    public override string Decompile(IEnumerable<JsonObject> messages) =>
        _decompiler.Decompile(messages, includeTags: true);
}
