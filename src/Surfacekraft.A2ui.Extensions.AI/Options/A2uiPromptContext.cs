using Surfacekraft.A2ui.AgentSdk.Processor;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Context passed to <see cref="A2uiChatClientOptions.SystemPromptBuilder"/> when composing the A2UI system prompt.
/// </summary>
public sealed record A2uiPromptContext(
    string PromptSnippet,
    string SurfaceId,
    A2uiInferenceFormat Format,
    string? ExistingSystemPrompt,
    A2uiRequestProcessor Processor);
