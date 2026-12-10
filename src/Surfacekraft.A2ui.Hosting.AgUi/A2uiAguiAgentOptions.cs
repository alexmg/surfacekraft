using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Extensions.AI;
using AGUI.Abstractions;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Configuration options for <see cref="A2uiAguiAgent"/>.
/// </summary>
public sealed class A2uiAguiAgentOptions
{
    /// <summary>Gets or sets the exposed AG-UI agent name.</summary>
    public string Name { get; set; } = "default";

    /// <summary>Gets or sets the human-readable AG-UI agent description.</summary>
    public string Description { get; set; } = "A2UI .NET Agent";

    /// <summary>Gets or sets the default <see cref="A2uiCatalog"/> used when <see cref="CatalogResolver"/> is unset or returns <see langword="null"/>.</summary>
    public A2uiCatalog? Catalog { get; set; }

    /// <summary>
    /// Optional delegate resolving the target <see cref="A2uiCatalog"/> for an incoming AG-UI request.
    /// When <c>null</c> or returning <c>null</c>, falls back to <see cref="Catalog"/>.
    /// </summary>
    public Func<RunAgentInput?, A2uiCatalog?>? CatalogResolver { get; set; }

    /// <summary>
    /// Optional delegate resolving renderer capabilities JSON for <see cref="Surfacekraft.A2ui.AgentSdk.Processor.A2uiGenerator.CreateProcessor"/>
    /// from an incoming AG-UI request.
    /// </summary>
    public Func<RunAgentInput?, JsonNode?>? RendererCapabilitiesResolver { get; set; }

    /// <summary>
    /// Optional delegate configuring per-run <see cref="ChatOptions"/> (for example, attaching catalog-scoped
    /// <see cref="AITool"/> instances or run-specific instructions).
    /// </summary>
    public Action<A2uiAguiRunContext, ChatOptions>? ConfigureChatOptions { get; set; }

    /// <summary>Gets or sets options used to wrap the inner <see cref="IChatClient"/> with <see cref="A2uiChatClient"/> when not already wrapped.</summary>
    public A2uiChatClientOptions? ChatClientOptions { get; set; }

    /// <summary>
    /// Configures how surfaces are wrapped in AG-UI <c>ACTIVITY_SNAPSHOT</c> / <c>ACTIVITY_DELTA</c> events.
    /// </summary>
    public A2uiSurfaceEnvelopeOptions Envelope { get; set; } = new();

    /// <summary>
    /// Optional delegate resolving the requested <see cref="A2uiInferenceFormat"/> from incoming
    /// AG-UI <see cref="RunAgentInput"/>. Defaults to <see cref="A2uiChatClientOptions.DefaultFormat"/>
    /// (or <see cref="A2uiInferenceFormat.Express"/>).
    /// </summary>
    public Func<RunAgentInput?, A2uiInferenceFormat>? FormatResolver { get; set; }

    /// <summary>
    /// Optional delegate resolving a prior surface to update in place from the incoming AG-UI request.
    /// When <c>null</c>, falls back to <see cref="AguiConversationInspector.FindTargetPriorSurface"/>
    /// using <see cref="Envelope"/>.<see cref="A2uiSurfaceEnvelopeOptions.ActivityType"/>.
    /// </summary>
    public Func<RunAgentInput?, string, AguiPriorSurface?>? PriorSurfaceResolver { get; set; }

    /// <summary>
    /// Optional factory producing placeholder component nodes for referenced-but-unwritten child IDs
    /// during progressive streaming (for example, a skeleton or blueprint placeholder component).
    /// When <c>null</c>, only written components are emitted.
    /// </summary>
    public Func<string, JsonObject>? PendingChildPlaceholderFactory { get; set; }

    /// <summary>
    /// When <c>true</c>, requests <see cref="A2uiRawDeltaContent"/> from <see cref="A2uiChatClient"/>
    /// and forwards each chunk to <see cref="IA2uiAguiRunObserver.OnRawTextDelta"/>. Defaults to <c>false</c>.
    /// </summary>
    public bool EmitRawTextDeltas { get; set; }

    /// <summary>
    /// When <c>true</c>, forwards <see cref="TextReasoningContent"/> updates emitted by the model as
    /// AG-UI <c>REASONING_*</c> events. Defaults to <c>true</c>.
    /// </summary>
    public bool EmitReasoningUpdates { get; set; } = true;

    /// <summary>
    /// Optional factory creating a per-run <see cref="IA2uiAguiRunObserver"/> that can emit
    /// custom AG-UI events (such as application-specific pipeline telemetry).
    /// </summary>
    public Func<IA2uiAguiRunObserver>? RunObserverFactory { get; set; }

    /// <summary>
    /// Optional delegate constructing the user prompt sent to the model for each attempt.
    /// </summary>
    public Func<string, string, AguiPriorSurface?, A2uiInferenceFormat, string>? UserPromptBuilder { get; set; }

    /// <summary>
    /// Optional delegate formatting assistant error text when A2UI composition fails.
    /// </summary>
    public Func<string, string>? ErrorMessageFormatter { get; set; }

    /// <summary>
    /// Generator for new surface IDs when creating a new surface.
    /// </summary>
    public Func<string> SurfaceIdGenerator { get; set; } = static () => $"ui-{Guid.NewGuid().ToString("N")[..6]}";

    /// <summary>Gets or sets the maximum number of trailing AG-UI history messages included in the conversation summary.</summary>
    public int MaxHistoryMessages { get; set; } = AguiConversationInspector.DefaultMaxHistoryMessages;

    /// <summary>Gets or sets the maximum character length retained for extracted user prompts.</summary>
    public int MaxPromptChars { get; set; } = AguiConversationInspector.DefaultMaxPromptChars;

    internal void Validate()
    {
        if (Catalog is null && CatalogResolver is null)
        {
            throw new InvalidOperationException(
                $"Either {nameof(Catalog)} or {nameof(CatalogResolver)} must be configured on {nameof(A2uiAguiAgentOptions)}.");
        }

        if (Envelope is null)
        {
            throw new InvalidOperationException($"{nameof(Envelope)} cannot be null.");
        }

        if (string.IsNullOrWhiteSpace(Envelope.OperationsPropertyName))
        {
            throw new InvalidOperationException(
                $"{nameof(Envelope)}.{nameof(A2uiSurfaceEnvelopeOptions.OperationsPropertyName)} cannot be null or whitespace.");
        }

        if (SurfaceIdGenerator is null)
        {
            throw new InvalidOperationException($"{nameof(SurfaceIdGenerator)} cannot be null.");
        }
    }
}
