using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Utils;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Context passed to custom processor factories, message post-processors, and attempt message transformers.
/// </summary>
public sealed record A2uiRequestContext(
    string SurfaceId,
    A2uiInferenceFormat Format,
    JsonNode? RendererCapabilities,
    RendererState? RendererState,
    int Attempt,
    bool IsFallback,
    ChatOptions? ChatOptions);
