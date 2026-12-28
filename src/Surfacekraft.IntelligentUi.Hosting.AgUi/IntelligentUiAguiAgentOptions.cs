using System.Text.Json;
using AGUI.Abstractions;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// Configuration options for <see cref="IntelligentUiAguiAgent"/>.
/// </summary>
public sealed class IntelligentUiAguiAgentOptions
{
    /// <summary>Gets or sets the exposed AG-UI agent name.</summary>
    public string Name { get; set; } = "default";

    /// <summary>Gets or sets the human-readable AG-UI agent description.</summary>
    public string Description { get; set; } = "Surfacekraft Intelligent UI Agent (Text + A2UI + Intelligent UI Widgets)";

    /// <summary>
    /// Gets or sets the system prompt used when a turn routes to <see cref="PresentationMode.Text"/>.
    /// </summary>
    public string TextSystemPrompt { get; set; } =
        "You are a helpful, concise assistant. Respond directly in clear text or Markdown without fabricating live data.";

    /// <summary>
    /// Gets or sets the default system prompt used when a turn routes to <see cref="PresentationMode.McpApp"/>
    /// (unless overridden by <see cref="McpAppSystemPromptResolver"/>).
    /// </summary>
    public string McpAppSystemPrompt { get; set; } =
        "Prefer calling the attached UI-backed MCP App tools when they cover the user's request. " +
        "When an MCP App tool executes, the host renders its interactive ui:// app automatically alongside your reply. " +
        "Do NOT emit <a2ui>, <a2ui-json>, or raw HTML blocks; reply with a concise 1-2 sentence plain-text summary grounded in the tool output.";

    /// <summary>
    /// Optional per-request system prompt resolver for <see cref="PresentationMode.McpApp"/> turns.
    /// </summary>
    public Func<RunAgentInput?, string>? McpAppSystemPromptResolver { get; set; }

    /// <summary>
    /// Optional resolver supplying available UI-backed MCP App tool hints to <see cref="IPresentationRouter"/>
    /// so <c>auto</c> routing can select <see cref="PresentationMode.McpApp"/> directly.
    /// </summary>
    public Func<RunAgentInput?, IReadOnlyList<McpAppRoutingToolHint>>? McpAppToolsResolver { get; set; }

    /// <summary>
    /// Optional delegate configuring <see cref="ChatOptions"/> for <see cref="PresentationMode.McpApp"/> turns
    /// (defaults to <see cref="ConfigureTextChatOptions"/> when unset).
    /// </summary>
    public Action<RunAgentInput?, ChatOptions>? ConfigureMcpAppChatOptions { get; set; }

    /// <summary>
    /// Controls whether secondary A2UI or Intelligent UI activity frames are suppressed if an <c>mcp-app</c>
    /// activity fires during the same turn. Defaults to <see cref="McpAppCollisionPolicy.AllowBoth"/>.
    /// </summary>
    public McpAppCollisionPolicy McpAppCollisionPolicy { get; set; } = McpAppCollisionPolicy.AllowBoth;

    /// <summary>
    /// When <see langword="true"/>, emits an AG-UI <see cref="CustomEvent"/> (<see cref="IntelligentUiConstants.RoutingEventName"/>)
    /// reporting the selected mode, visualization kind, confidence, source, and routing latency. Defaults to <see langword="true"/>.
    /// </summary>
    public bool EmitRoutingEvent { get; set; } = true;

    /// <summary>
    /// When <see langword="true"/> and no explicit rail override is set, turns explicitly targeting an existing A2UI surface
    /// (via <c>forwardedProps.a2ui.action</c>, <c>forwardedProps.a2ui.surfaceId</c>, <c>forwardedProps.copilotkit.ui</c>,
    /// or naming a prior surface ID in the prompt) route directly to <see cref="PresentationMode.A2ui"/> so in-place surface
    /// updates stay intact. Heuristic edit-intent verbs alone still flow through <see cref="IPresentationRouter"/> with
    /// <see cref="PresentationRoutingContext.HasPriorA2uiSurface"/> set.
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool StickyA2uiSurfaceUpdates { get; set; } = true;

    /// <summary>
    /// Optional explicit per-request rail resolver. Returning a non-null <see cref="PresentationMode"/> bypasses
    /// <see cref="IPresentationRouter"/> for that turn; returning <see langword="null"/> delegates to the router.
    /// Defaults to <see cref="DefaultResolveExplicitMode"/> (reads <c>forwardedProps.rail</c>).
    /// </summary>
    public Func<RunAgentInput?, PresentationMode?>? ExplicitModeResolver { get; set; } = DefaultResolveExplicitMode;

    /// <summary>
    /// Optional resolver returning a concise description of the active A2UI catalog's capabilities for routing decisions.
    /// </summary>
    public Func<RunAgentInput?, string?>? CatalogSummaryResolver { get; set; }

    /// <summary>
    /// Optional predicate determining whether the incoming request targets an existing A2UI surface for an in-place update.
    /// When <see langword="null"/>, defaults to inspecting <c>forwardedProps</c> and <see cref="AguiConversationInspector"/>.
    /// </summary>
    public Func<RunAgentInput?, string, bool>? StickyA2uiUpdateDetector { get; set; }

    /// <summary>
    /// Optional delegate configuring <see cref="ChatOptions"/> for <see cref="PresentationMode.Text"/> turns
    /// (for example, forwarding model selection or attaching read-only data tools).
    /// </summary>
    public Action<RunAgentInput?, ChatOptions>? ConfigureTextChatOptions { get; set; }

    /// <summary>Gets or sets the maximum trailing conversation messages passed to the router and text turns.</summary>
    public int MaxHistoryMessages { get; set; } = AguiConversationInspector.DefaultMaxHistoryMessages;

    /// <summary>Gets or sets the maximum character length retained for extracted user prompt text.</summary>
    public int MaxPromptChars { get; set; } = AguiConversationInspector.DefaultMaxPromptChars;

    /// <summary>Optional factory creating a per-run <see cref="IIntelligentUiRunObserver"/> for custom AG-UI telemetry or audit events.</summary>
    public Func<RunAgentInput?, IIntelligentUiRunObserver?>? RunObserverFactory { get; set; }

    /// <summary>
    /// Default explicit rail resolver reading <c>forwardedProps.rail</c>
    /// (<c>"a2ui"</c>, <c>"intelligent-ui"</c>, <c>"text"</c>, or <c>"auto"</c>).
    /// Also accepts legacy wire aliases (<c>"open-gen-ui"</c>, <c>"open_generative_ui"</c>, <c>"open-generative-ui"</c>, <c>"opengenui"</c>).
    /// </summary>
    public static PresentationMode? DefaultResolveExplicitMode(RunAgentInput? runInput)
    {
        if (runInput?.ForwardedProperties is not { ValueKind: JsonValueKind.Object } root)
        {
            return null;
        }

        if (!root.TryGetProperty("rail", out var railProp) || railProp.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var raw = railProp.GetString()?.Trim().ToLowerInvariant();
        return raw switch
        {
            "a2ui" => PresentationMode.A2ui,
            "intelligent-ui" or "intelligent_ui" or "open-gen-ui" or "open_generative_ui" or "open-generative-ui" or "opengenui" => PresentationMode.IntelligentUi,
            "mcp-apps" or "mcp_apps" or "mcpapps" or "mcp-app" or "mcp_app" => PresentationMode.McpApp,
            "text" => PresentationMode.Text,
            "auto" or "" or null => null,
            _ => null,
        };
    }

    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Name);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(MaxHistoryMessages, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(MaxPromptChars, 0);
    }
}
