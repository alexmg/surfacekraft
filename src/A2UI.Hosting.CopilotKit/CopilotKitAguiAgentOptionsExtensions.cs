using A2UI.Hosting.AGUI;
using AGUI.Abstractions;

namespace A2UI.Hosting.CopilotKit;

/// <summary>
/// Convenience extensions configuring <see cref="A2uiAguiAgentOptions"/> for CopilotKit v2
/// (<c>generative-ui-surface</c> activity envelope and <c>forwardedProps.copilotkit.ui</c> targeting).
/// </summary>
public static class CopilotKitAguiAgentOptionsExtensions
{
    public static A2uiAguiAgentOptions UseCopilotKit(
        this A2uiAguiAgentOptions options,
        string target = CopilotKitSurfaceEnvelope.DefaultTarget,
        Func<RunAgentInput, IReadOnlyDictionary<string, AguiPriorSurface>, string?>? customSurfaceIdResolver = null,
        bool enableEditIntentHeuristic = true)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.Envelope = CopilotKitSurfaceEnvelope.CreateOptions(target);
        options.PriorSurfaceResolver = (runInput, latestUserPrompt) =>
            CopilotKitConversationHelper.FindTargetPriorSurface(
                runInput,
                latestUserPrompt,
                customSurfaceIdResolver,
                enableEditIntentHeuristic,
                options.Envelope.OperationsPropertyName);

        return options;
    }
}
