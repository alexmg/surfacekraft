using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Factory that creates <see cref="ExpressFormat"/> instances with shared configuration.
/// </summary>
public sealed class ExpressFormatFactory : InferenceFormatFactory
{
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly string _surfaceId;
    private readonly string? _version;
    private readonly IReadOnlySet<string> _progressiveKeys;

    /// <summary>
    /// Initializes a new <see cref="ExpressFormatFactory"/> with default Express format options.
    /// </summary>
    /// <param name="allowedMessages">Optional allowlist of A2UI message types included in generated prompts.</param>
    /// <param name="surfaceId">Default surface identifier used when Express statements omit <c>surface(...)</c>.</param>
    /// <param name="version">Optional protocol version override.</param>
    /// <param name="progressiveKeys">Optional property keys whose string values may be emitted progressively while streaming.</param>
    public ExpressFormatFactory(
        IEnumerable<string>? allowedMessages = null,
        string surfaceId = "main",
        string? version = null,
        IEnumerable<string>? progressiveKeys = null)
    {
        _allowedMessages = allowedMessages?.ToList();
        _surfaceId = surfaceId;
        _version = version;
        _progressiveKeys = progressiveKeys is not null
            ? new HashSet<string>(progressiveKeys, StringComparer.Ordinal)
            : ExpressParser.DefaultProgressiveKeys;
    }

    /// <summary>
    /// Gets the optional allowlist of A2UI message types configured for created formats.
    /// </summary>
    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;

    /// <summary>
    /// Gets the property keys whose string values may be emitted progressively while streaming.
    /// </summary>
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;

    /// <inheritdoc />
    public override InferenceFormat CreateFormat(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples = null) =>
        new ExpressFormat(
            catalogs,
            examples: examples,
            allowedMessages: _allowedMessages,
            surfaceId: _surfaceId,
            version: _version,
            progressiveKeys: _progressiveKeys);

    /// <inheritdoc />
    public override InferenceFormat Create(
        IReadOnlyList<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions = null) =>
        new ExpressFormat(
            catalogs,
            allowedMessages: _allowedMessages,
            surfaceId: _surfaceId,
            version: _version,
            progressiveKeys: _progressiveKeys,
            agentConnectedFunctions: agentConnectedFunctions);
}
