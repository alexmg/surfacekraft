using AGUI.Abstractions;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;

namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// AG-UI helpers for building and inspecting <see cref="PresentationRoutingContext"/> with
/// <see cref="RunAgentInput"/> metadata.
/// </summary>
public static class AguiPresentationRoutingContextExtensions
{
    private const string RunInputPropertyKey = "surfacekraft.agui.run_input";

    /// <summary>
    /// Builds a bounded <see cref="PresentationRoutingContext"/> from AG-UI <paramref name="runInput"/>
    /// and <paramref name="fallbackMessages"/>, attaching <paramref name="runInput"/> in
    /// <see cref="PresentationRoutingContext.Properties"/>.
    /// </summary>
    public static PresentationRoutingContext CreateFromAgui(
        RunAgentInput? runInput,
        IReadOnlyList<ChatMessage> fallbackMessages,
        string? catalogSummary = null,
        bool hasPriorA2uiSurface = false,
        int maxRecentMessages = PresentationRoutingContext.DefaultMaxRecentMessages,
        int maxMessageChars = PresentationRoutingContext.DefaultMaxMessageChars,
        IReadOnlyList<McpAppRoutingToolHint>? availableMcpAppTools = null)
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

        var props = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (runInput is not null)
        {
            props[RunInputPropertyKey] = runInput;
        }

        return new PresentationRoutingContext
        {
            LatestUserPrompt = latestUser,
            RecentMessages = recent,
            CatalogSummary = catalogSummary,
            HasPriorA2uiSurface = hasPriorA2uiSurface,
            AvailableMcpAppTools = availableMcpAppTools ?? [],
            Properties = props,
        };
    }

    /// <summary>Gets the originating AG-UI <see cref="RunAgentInput"/> attached to <paramref name="context"/>, if any.</summary>
    public static RunAgentInput? GetRunAgentInput(this PresentationRoutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Properties.TryGetValue(RunInputPropertyKey, out var value)
            ? value as RunAgentInput
            : null;
    }

    private static string Truncate(string value, int maxLen) =>
        value.Length <= maxLen ? value : value[..maxLen];
}
