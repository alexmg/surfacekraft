using System.Text.Json.Nodes;
using A2ui.AgentSdk.Utils;
using Microsoft.Extensions.AI;

namespace A2ui.Extensions.AI;

/// <summary>
/// Per-request overrides passed through <see cref="ChatOptions.AdditionalProperties"/> via
/// <see cref="A2uiChatExtensions.WithA2ui(ChatOptions, A2uiChatRequestOptions)"/>.
/// </summary>
public sealed class A2uiChatRequestOptions
{
    public string? SurfaceId { get; set; }
    public A2uiInferenceFormat? Format { get; set; }
    public JsonNode? RendererCapabilities { get; set; }
    public RendererState? RendererState { get; set; }
    public int? MaxCompileRetries { get; set; }
    public bool? EnableExpressToDirectJsonFallback { get; set; }
    public bool? RequireComponents { get; set; }
    public bool? InjectPromptSnippet { get; set; }
    public bool? EmitRawTextDeltas { get; set; }
    public bool? EmitLifecycleEvents { get; set; }
    public Func<A2uiPromptContext, string>? SystemPromptBuilder { get; set; }
    public Func<IReadOnlyList<ChatMessage>, A2uiRequestContext, IReadOnlyList<ChatMessage>>? AttemptMessagesTransformer { get; set; }
}
