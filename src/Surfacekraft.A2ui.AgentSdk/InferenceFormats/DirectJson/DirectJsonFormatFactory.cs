using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;

/// <summary>
/// Factory that creates <see cref="DirectJsonFormat"/> instances with shared configuration.
/// </summary>
public sealed class DirectJsonFormatFactory : InferenceFormatFactory
{
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly bool _bufferIncompleteComponents;

    /// <summary>
    /// Initializes a new <see cref="DirectJsonFormatFactory"/> with default format options.
    /// </summary>
    /// <param name="allowedMessages">Optional allowlist of A2UI message types included in generated prompts.</param>
    /// <param name="progressiveKeys">Optional property keys whose string values may be emitted progressively while streaming.</param>
    /// <param name="bufferIncompleteComponents"><c>true</c> to hold back incomplete component objects until closed during streaming.</param>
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

    /// <summary>
    /// Gets the optional allowlist of A2UI message types configured for created formats.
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
