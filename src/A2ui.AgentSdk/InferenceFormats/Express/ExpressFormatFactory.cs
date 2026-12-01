using System.Text.Json.Nodes;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressFormatFactory : InferenceFormatFactory
{
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly string _surfaceId;
    private readonly string? _version;
    private readonly IReadOnlySet<string> _progressiveKeys;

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

    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;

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
