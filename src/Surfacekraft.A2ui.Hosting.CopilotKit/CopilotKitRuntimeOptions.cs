using Surfacekraft.A2ui.Hosting.AgUi;

namespace Surfacekraft.A2ui.Hosting.CopilotKit;

/// <summary>
/// Options for mapping CopilotKit Runtime v2 companion endpoints (<c>/info</c>, <c>/agent/{agentId}/connect</c>,
/// <c>/agent/{agentId}/stop/{threadId}</c>).
/// </summary>
public sealed class CopilotKitRuntimeOptions
{
    /// <summary>Gets or sets the base route prefix for CopilotKit Runtime endpoints.</summary>
    public string RoutePrefix { get; set; } = "/api/copilotkit";

    /// <summary>Gets or sets the CopilotKit runtime protocol version reported by <c>/info</c>.</summary>
    public string Version { get; set; } = "1.85.0-dotnet";

    /// <summary>Gets or sets the agent identifier exposed under <c>agents</c> and matched in route parameters.</summary>
    public string AgentId { get; set; } = "default";

    /// <summary>Gets or sets the human-readable agent description reported by <c>/info</c>.</summary>
    public string AgentDescription { get; set; } = "A2UI .NET Agent (Microsoft Agent Framework + Surfacekraft.A2ui.AgentSdk)";

    /// <summary>Gets or sets the agent class name reported by <c>/info</c>.</summary>
    public string AgentClassName { get; set; } = nameof(A2uiAguiAgent);

    /// <summary>Gets or sets a value indicating whether audio file transcription is advertised as enabled in <c>/info</c>.</summary>
    public bool AudioFileTranscriptionEnabled { get; set; }

    /// <summary>Gets or sets a value indicating whether A2UI generative UI is advertised as enabled in <c>/info</c>. Defaults to <see langword="true"/>.</summary>
    public bool A2uiEnabled { get; set; } = true;

    /// <summary>
    /// Optional agent IDs to advertise under <c>a2ui.agents</c> in <c>/info</c> when <see cref="A2uiEnabled"/> is <see langword="true"/>.
    /// When <see langword="null"/> or empty, A2UI applies to all runtime agents.
    /// </summary>
    public IReadOnlyList<string>? A2uiAgentIds { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether Intelligent UI (wire activity <c>open-generative-ui</c> / <c>generateSandboxedUi</c>)
    /// is advertised as enabled via <c>openGenerativeUIEnabled</c> in <c>/info</c>. Defaults to <see langword="false"/>.
    /// </summary>
    public bool IntelligentUiEnabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether MCP Apps (SEP-1865 / <c>mcp-app</c>) are advertised as enabled
    /// via <c>mcpAppsEnabled</c> in <c>/info</c>. Defaults to <see langword="false"/>.
    /// </summary>
    public bool McpAppsEnabled { get; set; }

    /// <summary>
    /// Optional base route prefix for the mediated MCP Apps host bridge endpoints (for example <c>"/api/mcp-apps"</c>),
    /// advertised under <c>mcpApps.bridgeBaseUrl</c> when <see cref="McpAppsEnabled"/> is <see langword="true"/>.
    /// </summary>
    public string? McpAppsBridgeRoutePrefix { get; set; }

    /// <summary>Gets or sets the maximum accepted request body size in bytes for stop requests (default 16 KiB).</summary>
    public int MaxStopBodyBytes { get; set; } = 16 * 1024;
}
