using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Core;

public interface IInferenceStrategy
{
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
