using AGUI.Abstractions;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Input context supplied to an <see cref="IPresentationRouter"/> to decide the optimal presentation rail
/// for a user turn.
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

    /// <summary>Gets or sets the originating AG-UI <see cref="RunAgentInput"/>, when available.</summary>
    public RunAgentInput? RunInput { get; init; }

    /// <summary>
    /// Builds a bounded <see cref="PresentationRoutingContext"/> from AG-UI and fallback chat messages,
    /// stripping tool outputs, system prompts, and raw activity markup.
    /// </summary>
    public static PresentationRoutingContext Create(
        RunAgentInput? runInput,
        IReadOnlyList<ChatMessage> fallbackMessages,
        string? catalogSummary = null,
        bool hasPriorA2uiSurface = false,
        int maxRecentMessages = DefaultMaxRecentMessages,
        int maxMessageChars = DefaultMaxMessageChars)
    {
        ArgumentNullException.ThrowIfNull(fallbackMessages);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxRecentMessages, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxMessageChars, 0);

        var latestUser = AguiConversationInspector.ExtractLatestUserText(runInput, fallbackMessages, maxMessageChars);
        var recent = new List<PresentationRoutingMessage>();

        if (runInput?.Messages is { Count: > 0 } aguiMessages)
        {
            foreach (var msg in aguiMessages)
            {
                switch (msg)
                {
                    case AGUIUserMessage u:
                        var uText = AguiConversationInspector.ExtractContentText(u.Content);
                        if (!string.IsNullOrWhiteSpace(uText))
                        {
                            recent.Add(new PresentationRoutingMessage("human", Truncate(uText, maxMessageChars)));
                        }
                        break;

                    case AGUIAssistantMessage a when !string.IsNullOrWhiteSpace(a.Content):
                        recent.Add(new PresentationRoutingMessage("ai", Truncate(a.Content, maxMessageChars)));
                        break;
                }
            }
        }
        else
        {
            foreach (var msg in fallbackMessages)
            {
                if (msg.Role == ChatRole.User && !string.IsNullOrWhiteSpace(msg.Text))
                {
                    recent.Add(new PresentationRoutingMessage("human", Truncate(msg.Text, maxMessageChars)));
                }
                else if (msg.Role == ChatRole.Assistant && !string.IsNullOrWhiteSpace(msg.Text))
                {
                    recent.Add(new PresentationRoutingMessage("ai", Truncate(msg.Text, maxMessageChars)));
                }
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
            RunInput = runInput,
        };
    }

    private static string Truncate(string value, int maxLen) =>
        value.Length <= maxLen ? value : value[..maxLen];
}
