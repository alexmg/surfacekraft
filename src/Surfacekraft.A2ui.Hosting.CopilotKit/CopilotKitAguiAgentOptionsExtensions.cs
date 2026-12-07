using Surfacekraft.A2ui.Hosting.AgUi;
using AGUI.Abstractions;

namespace Surfacekraft.A2ui.Hosting.CopilotKit;

/// <summary>
/// Convenience extensions configuring <see cref="A2uiAguiAgentOptions"/> for CopilotKit v2
/// (<c>generative-ui-surface</c> activity envelope and <c>forwardedProps.copilotkit.ui</c> targeting).
/// </summary>
public static class CopilotKitAguiAgentOptionsExtensions
{
    /// <summary>
    /// Configures <paramref name="options"/> to emit CopilotKit Generative UI v2 <c>generative-ui-surface</c>
    /// envelopes and resolve prior surfaces from <c>forwardedProps.copilotkit.ui</c> targeting.
    /// </summary>
    /// <param name="options">The <see cref="A2uiAguiAgentOptions"/> instance to configure.</param>
    /// <param name="target">Target slot written to the CopilotKit activity envelope (defaults to <see cref="CopilotKitSurfaceEnvelope.DefaultTarget"/>).</param>
    /// <param name="customSurfaceIdResolver">Optional callback to select a prior surface ID from the AG-UI run input and prior surfaces.</param>
    /// <param name="enableEditIntentHeuristic">Whether to fall back to the latest-prompt edit-intent heuristic when no explicit surface ID is targeted.</param>
    /// <returns>The configured <paramref name="options"/> instance for chaining.</returns>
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
