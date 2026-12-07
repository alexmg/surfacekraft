using System.Text.Json;
using Surfacekraft.A2ui.Hosting.AgUi;
using AGUI.Abstractions;

namespace Surfacekraft.A2ui.Hosting.CopilotKit;

/// <summary>
/// CopilotKit-specific AG-UI conversation inspection helpers (resolving action-targeted surface IDs
/// from <c>forwardedProps.copilotkit.ui</c> and reading <c>generative-ui-surface</c> history).
/// </summary>
public static class CopilotKitConversationHelper
{
    /// <summary>
    /// Reads the target <c>surfaceId</c> from CopilotKit's <c>forwardedProps.copilotkit.ui.action.surfaceId</c>
    /// or <c>forwardedProps.copilotkit.ui.surfaceId</c>, if present.
    /// </summary>
    public static string? ResolveActionSurfaceId(JsonElement? forwardedProps)
    {
        if (forwardedProps is not { ValueKind: JsonValueKind.Object } root)
        {
            return null;
        }

        if (!root.TryGetProperty("copilotkit", out var ck) ||
            ck.ValueKind != JsonValueKind.Object ||
            !ck.TryGetProperty("ui", out var ui) ||
            ui.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (ui.TryGetProperty("action", out var action) &&
            action.ValueKind == JsonValueKind.Object &&
            action.TryGetProperty("surfaceId", out var sid) &&
            sid.ValueKind == JsonValueKind.String)
        {
            return sid.GetString();
        }

        if (ui.TryGetProperty("surfaceId", out var directSid) &&
            directSid.ValueKind == JsonValueKind.String)
        {
            return directSid.GetString();
        }

        return null;
    }

    /// <summary>
    /// Resolves a prior CopilotKit <c>generative-ui-surface</c> from AG-UI conversation history,
    /// honoring <c>forwardedProps.copilotkit.ui</c> action targeting and optional application-specific
    /// resolution rules.
    /// </summary>
    public static AguiPriorSurface? FindTargetPriorSurface(
        RunAgentInput? runInput,
        string latestUserPrompt,
        Func<RunAgentInput, IReadOnlyDictionary<string, AguiPriorSurface>, string?>? customSurfaceIdResolver = null,
        bool enableEditIntentHeuristic = true,
        string operationsPropertyName = A2uiSurfaceEnvelopeOptions.DefaultOperationsPropertyName)
    {
        var actionSurfaceId = ResolveActionSurfaceId(runInput?.ForwardedProperties);
        return AguiConversationInspector.FindTargetPriorSurface(
            runInput,
            CopilotKitSurfaceEnvelope.ActivityType,
            actionSurfaceId,
            latestUserPrompt,
            customSurfaceIdResolver,
            enableEditIntentHeuristic,
            operationsPropertyName);
    }
}
