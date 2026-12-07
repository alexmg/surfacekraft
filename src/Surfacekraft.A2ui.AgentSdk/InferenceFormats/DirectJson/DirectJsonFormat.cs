using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Prompt;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;

/// <summary>
/// Inference format that instructs LLMs to emit raw A2UI JSON inside <c>&lt;a2ui-json&gt;</c> blocks.
/// </summary>
public sealed class DirectJsonFormat : InferenceFormat
{
    /// <summary>
    /// The canonical format identifier (<c>"direct_json"</c>).
    /// </summary>
    public const string Name = "direct_json";

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly bool _bufferIncompleteComponents;
    private readonly DirectJsonDecompiler _decompiler;
    private DirectJsonPromptGenerator? _promptGenerator;

    /// <summary>
    /// Initializes a new <see cref="DirectJsonFormat"/> bound to the specified catalogs and options.
    /// </summary>
    /// <param name="catalogs">The catalogs supported by this format.</param>
    /// <param name="examples">Optional conversation-turn examples represented as A2UI message sequences.</param>
    /// <param name="allowedMessages">Optional allowlist of A2UI message types included in generated prompts.</param>
    /// <param name="progressiveKeys">Optional property keys whose string values may be emitted progressively while streaming.</param>
    /// <param name="bufferIncompleteComponents"><c>true</c> to hold back incomplete component objects until closed during streaming.</param>
    /// <param name="agentConnectedFunctions">Optional agent-callable function configuration validated against <paramref name="catalogs"/>.</param>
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

    /// <summary>
    /// Initializes a new <see cref="DirectJsonFormat"/> with the specified catalogs and agent-callable functions.
    /// </summary>
    /// <param name="catalogs">The catalogs supported by this format.</param>
    /// <param name="agentConnectedFunctions">Optional agent-callable function configuration validated against <paramref name="catalogs"/>.</param>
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

    /// <summary>
    /// Gets a value indicating whether incomplete component objects are buffered until closed during streaming.
    /// </summary>
    public bool BufferIncompleteComponents => _bufferIncompleteComponents;

    /// <inheritdoc />
    public override PromptGenerator PromptGenerator =>
        _promptGenerator ??= new DirectJsonPromptGenerator(
            _catalogs,
            examples: _examples,
            allowedMessages: _allowedMessages,
            decompiler: _decompiler);

    /// <inheritdoc />
    public override FormatParser CreateParser() =>
        new DirectJsonParser(
            _catalogs,
            progressiveKeys: _progressiveKeys,
            bufferIncompleteComponents: _bufferIncompleteComponents);

    /// <inheritdoc />
    public override ResponseStream CreateResponseStream(RendererState? state = null) =>
        new DirectJsonResponseStream(
            _catalogs,
            state,
            progressiveKeys: _progressiveKeys,
            bufferIncompleteComponents: _bufferIncompleteComponents);

    /// <inheritdoc />
    public override string Decompile(IEnumerable<JsonObject> messages) =>
        _decompiler.Decompile(messages, includeTags: true);
}
