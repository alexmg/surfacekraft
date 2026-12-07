using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Core;

/// <summary>
/// Strategy interface for generating an A2UI system prompt for an agent.
/// </summary>
public interface IInferenceStrategy
{
    /// <summary>Generates a full system prompt incorporating role, workflow, UI description, schema, and examples.</summary>
    string GenerateSystemPrompt(
        string roleDescription,
        string workflowDescription = "",
        string uiDescription = "",
        JsonObject? clientUiCapabilities = null,
        IReadOnlyList<string>? allowedComponents = null,
        IReadOnlyList<string>? allowedMessages = null,
        bool includeSchema = false,
        bool includeExamples = false,
        bool validateExamples = false);
}
