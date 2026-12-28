using Microsoft.Extensions.AI;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Transport-neutral input context supplied to an <see cref="IPresentationRouter"/> to decide the optimal
/// presentation rail for a user turn.
/// </summary>
public sealed class PresentationRoutingContext
{
    /// <summary>Maximum number of trailing user/assistant messages forwarded to routers by default.</summary>
    public const int DefaultMaxRecentMessages = 4;

    /// <summary>Maximum character count per message forwarded to routers by default.</summary>
    public const int DefaultMaxMessageChars = 6_000;

    /// <summary>Gets or sets the latest user prompt text.</summary>
    public string LatestUserPrompt { get; init; } = string.Empty;

    /// <summary>Gets or sets the bounded trailing conversation messages (user/assistant text only).</summary>
    public IReadOnlyList<PresentationRoutingMessage> RecentMessages { get; init; } = [];

    /// <summary>Gets or sets an optional concise summary of the active A2UI catalog's capabilities.</summary>
    public string? CatalogSummary { get; init; }

    /// <summary>Gets or sets a value indicating whether the conversation already contains a prior A2UI surface.</summary>
    public bool HasPriorA2uiSurface { get; init; }

    /// <summary>Gets or sets available UI-backed MCP App tools connected in the current session.</summary>
    public IReadOnlyList<McpAppRoutingToolHint> AvailableMcpAppTools { get; init; } = [];

    /// <summary>Optional transport-specific properties bag (for example, AG-UI <c>RunAgentInput</c>).</summary>
    public IDictionary<string, object?> Properties { get; init; } = new Dictionary<string, object?>(StringComparer.Ordinal);

    /// <summary>
    /// Builds a bounded <see cref="PresentationRoutingContext"/> from <see cref="ChatMessage"/> history,
    /// stripping tool outputs and system prompts.
    /// </summary>
    public static PresentationRoutingContext Create(
        IReadOnlyList<ChatMessage> messages,
        string? catalogSummary = null,
        bool hasPriorA2uiSurface = false,
        int maxRecentMessages = DefaultMaxRecentMessages,
        int maxMessageChars = DefaultMaxMessageChars)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxRecentMessages, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxMessageChars, 0);

        var latestUser = string.Empty;
        var recent = new List<PresentationRoutingMessage>();

        foreach (var msg in messages)
        {
            if (msg.Role == ChatRole.User && !string.IsNullOrWhiteSpace(msg.Text))
            {
                var truncated = Truncate(msg.Text, maxMessageChars);
                latestUser = truncated;
                recent.Add(new PresentationRoutingMessage("human", truncated));
            }
            else if (msg.Role == ChatRole.Assistant && !string.IsNullOrWhiteSpace(msg.Text))
            {
                recent.Add(new PresentationRoutingMessage("ai", Truncate(msg.Text, maxMessageChars)));
            }
        }

        if (recent.Count > maxRecentMessages)
        {
            recent = recent.GetRange(recent.Count - maxRecentMessages, maxRecentMessages);
        }

        return new PresentationRoutingContext
        {
            LatestUserPrompt = latestUser,
            RecentMessages = recent,
            CatalogSummary = catalogSummary,
            HasPriorA2uiSurface = hasPriorA2uiSurface,
        };
    }

    private static string Truncate(string value, int maxLen) =>
        value.Length <= maxLen ? value : value[..maxLen];
}
