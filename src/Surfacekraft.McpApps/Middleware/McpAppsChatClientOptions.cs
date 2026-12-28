using Microsoft.Extensions.Logging;
using Surfacekraft.Abstractions;

namespace Surfacekraft.McpApps;

/// <summary>
/// Configuration options for <see cref="McpAppsChatClient"/> (<c>UseMcpApps</c>).
/// </summary>
public sealed class McpAppsChatClientOptions
{
    /// <summary>
    /// When <see langword="true"/> (default), inspects live streaming tool-call argument deltas via
    /// registered <see cref="IToolArgsDeltaExtractorFactory"/> plugins to pre-fetch <c>ui://</c> resources
    /// and emit <see cref="McpAppToolInputPartialContent"/> before tool execution finishes.
    /// </summary>
    public bool EnablePartialToolInputStreaming { get; set; } = true;

    /// <summary>
    /// Optional extractor factories used to detect in-flight MCP App tool-call argument deltas from
    /// provider-specific <see cref="Microsoft.Extensions.AI.ChatResponseUpdate.RawRepresentation"/>.
    /// </summary>
    public IList<IToolArgsDeltaExtractorFactory> ExtractorFactories { get; } = [];

    /// <summary>When <see langword="true"/> (default), appends <see cref="JsonElementToolArgsDeltaExtractor"/> after custom extractors.</summary>
    public bool IncludeJsonElementExtractor { get; set; } = true;

    /// <summary>Optional <see cref="ILoggerFactory"/> for diagnostic logging.</summary>
    public ILoggerFactory? LoggerFactory { get; set; }

    internal McpAppsChatClientOptions Clone()
    {
        var copy = new McpAppsChatClientOptions
        {
            EnablePartialToolInputStreaming = EnablePartialToolInputStreaming,
            IncludeJsonElementExtractor = IncludeJsonElementExtractor,
            LoggerFactory = LoggerFactory,
        };
        foreach (var factory in ExtractorFactories)
        {
            copy.ExtractorFactories.Add(factory);
        }

        return copy;
    }
}
