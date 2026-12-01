using A2ui.Hosting.AGUI;

namespace A2ui.Hosting.CopilotKit;

/// <summary>
/// Options for mapping CopilotKit Runtime v2 companion endpoints (<c>/info</c>, <c>/agent/{agentId}/connect</c>,
/// <c>/agent/{agentId}/stop/{threadId}</c>).
/// </summary>
public sealed class CopilotKitRuntimeOptions
{
    public string RoutePrefix { get; set; } = "/api/copilotkit";
    public string Version { get; set; } = "1.85.0-dotnet";
    public string AgentId { get; set; } = "default";
    public string AgentDescription { get; set; } = "A2UI .NET Agent (Microsoft Agent Framework + A2ui.AgentSdk)";
    public string AgentClassName { get; set; } = nameof(A2uiAguiAgent);
    public bool AudioFileTranscriptionEnabled { get; set; }
}
