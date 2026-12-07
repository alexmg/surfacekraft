using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Utils;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Per-request overrides passed through <see cref="ChatOptions.AdditionalProperties"/> via
/// <see cref="A2uiChatExtensions.WithA2ui(ChatOptions, A2uiChatRequestOptions)"/>.
/// </summary>
public sealed class A2uiChatRequestOptions
{
    /// <summary>Gets or sets the surface identifier override for this request.</summary>
    public string? SurfaceId { get; set; }

    /// <summary>Gets or sets the inference format override for this request.</summary>
    public A2uiInferenceFormat? Format { get; set; }

    /// <summary>Gets or sets the renderer capabilities JSON override for catalog negotiation.</summary>
    public JsonNode? RendererCapabilities { get; set; }

    /// <summary>Gets or sets the optional renderer state passed into request processing.</summary>
    public RendererState? RendererState { get; set; }

    /// <summary>Gets or sets the maximum compile/validation retry count override for this request.</summary>
    public int? MaxCompileRetries { get; set; }

    /// <summary>Gets or sets whether Express-to-DirectJson fallback is enabled for this request.</summary>
    public bool? EnableExpressToDirectJsonFallback { get; set; }

    /// <summary>Gets or sets whether responses with zero components are treated as validation failures for this request.</summary>
    public bool? RequireComponents { get; set; }

    /// <summary>Gets or sets whether the A2UI prompt snippet is injected into the system prompt for this request.</summary>
    public bool? InjectPromptSnippet { get; set; }

    /// <summary>Gets or sets whether raw text delta content items are emitted for this request.</summary>
    public bool? EmitRawTextDeltas { get; set; }

    /// <summary>Gets or sets whether lifecycle milestone content items are emitted for this request.</summary>
    public bool? EmitLifecycleEvents { get; set; }

    /// <summary>Gets or sets a per-request system prompt builder override.</summary>
    public Func<A2uiPromptContext, string>? SystemPromptBuilder { get; set; }

    /// <summary>Gets or sets a per-request attempt messages transformer override.</summary>
    public Func<IReadOnlyList<ChatMessage>, A2uiRequestContext, IReadOnlyList<ChatMessage>>? AttemptMessagesTransformer { get; set; }
}
