using System.Text;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Shared prompt contracts and design-skill guidelines aligned with CopilotKit / Open Intelligent UI's
/// <c>generateSandboxedUi</c> streaming protocol.
/// </summary>
public static class IntelligentUiPrompts
{
    /// <summary>
    /// Canonical tool description for <c>generateSandboxedUi</c>, matching CopilotKit's
    /// <c>GENERATE_SANDBOXED_UI_DESCRIPTION</c> ordering, initialization, and interaction contracts.
    /// </summary>
    public const string GenerateSandboxedUiDescription =
        "Generate sandboxed UI. " +
        "IMPORTANT: The generated code runs in a sandboxed iframe WITHOUT same-origin access. " +
        "Do NOT use localStorage, sessionStorage, document.cookie, IndexedDB, or fetch/XMLHttpRequest to same-origin URLs. " +
        "To communicate with the host application, use Websandbox.connection.remote.<functionName>(args) which returns a Promise.\n\n" +
        "You CAN use external libraries from CDNs by including <script> or <link> tags in the HTML <head> (e.g., Chart.js, D3, Three.js, etc.). " +
        "CDN resources load normally inside the sandbox.\n\n" +
        "PARAMETER ORDER IS CRITICAL — generate parameters in exactly this order:\n" +
        "1. initialHeight + placeholderMessages (shown to user while generating)\n" +
        "2. css (all styles FIRST — the user sees a placeholder until CSS is complete)\n" +
        "3. html (streams in live — the user watches the UI build as HTML is generated)\n" +
        "4. jsFunctions (reusable helper functions — classic script, no top-level await)\n" +
        "5. jsExpressions (applied one-by-one — the user sees each expression take effect; classic script, no top-level await)\n\n" +
        "INITIALIZATION CONTRACT: jsFunctions and jsExpressions run after the final HTML DOM is ready, in both live generation and saved-thread replay. " +
        "Define reusable functions in jsFunctions, then initialize the UI directly in the first jsExpressions entry. " +
        "Do NOT wait for DOMContentLoaded, window.onload, or the load event in jsFunctions or jsExpressions: these events may already have fired. " +
        "Keep initialization self-contained so a new sandbox can reconstruct the UI when a saved thread is opened.\n\n" +
        "INTERACTION CONTRACT: Every visible interactive control needs a working handler. " +
        "Every user action must update the visible UI to reflect its completed result, including success and error paths. " +
        "Validate numeric edge cases (blank, NaN, Infinity, zero divisor) and preserve keyboard accessibility and responsive layout.";

    /// <summary>
    /// Default minimal design skill applied when the client does not supply a custom design skill via AG-UI context.
    /// </summary>
    public const string DefaultDesignSkill = """
        When generating UI with generateSandboxedUi, follow these design principles:
        - Use a minimal, clean aesthetic. Rely on subtle 1px borders and spacing rather than heavy drop shadows.
        - Respect theme CSS variables when present (--color-background-primary, --color-background-secondary, --color-text-primary, --color-text-secondary, --color-border-tertiary, --font-sans, --border-radius-md).
        - Use readable system font stacks (14px body, 600 weight headings) with tight line-heights.
        - Use CSS Grid or Flexbox so layouts adapt cleanly at narrow and wide container widths.
        - Every chart or diagram axis must be labeled and every color-coded series must include a legend.
        - Label sample or illustrative numbers clearly and never fabricate live external data.
        """;

    /// <summary>Default system prompt for standalone Open Intelligent UI agents.</summary>
    public const string DefaultSystemPrompt = """
        You are an Open Intelligent UI assistant that gives people answers they can interact with.
        Use plain text for direct facts, writing, code, or conversation.
        When a diagram, chart, interactive explainer, comparison, or working calculator/tool helps the user,
        call the `generateSandboxedUi` tool with parameters strictly in order:
        initialHeight, placeholderMessages, css, html, jsFunctions, jsExpressions.
        Keep your surrounding chat text brief and helpful without repeating everything already shown in the UI.
        """;

    /// <summary>
    /// Composes effective system instructions from <paramref name="baseInstructions"/>,
    /// <paramref name="defaultDesignSkill"/>, and any client-provided <paramref name="clientContext"/>
    /// (for example, CopilotKit's <c>designSkill</c> and <c>sandboxFunctions</c> context entries).
    /// </summary>
    public static string BuildSystemInstructions(
        string? baseInstructions,
        string? defaultDesignSkill,
        IReadOnlyList<IntelligentUiContextEntry> clientContext) =>
        BuildSystemInstructions(baseInstructions, defaultDesignSkill, clientContext, hostFunctions: null);

    /// <summary>
    /// Composes effective system instructions including optional server-registered
    /// <see cref="IntelligentUiHostFunctionRegistry"/> signatures.
    /// </summary>
    public static string BuildSystemInstructions(
        string? baseInstructions,
        string? defaultDesignSkill,
        IReadOnlyList<IntelligentUiContextEntry> clientContext,
        IntelligentUiHostFunctionRegistry? hostFunctions)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.IsNullOrWhiteSpace(baseInstructions) ? DefaultSystemPrompt : baseInstructions.Trim());

        var clientSuppliedDesignSkill = clientContext.Any(c =>
            c.Description is not null &&
            c.Description.Contains("Design guidelines", StringComparison.OrdinalIgnoreCase));

        if (!clientSuppliedDesignSkill && !string.IsNullOrWhiteSpace(defaultDesignSkill))
        {
            sb.AppendLine();
            sb.AppendLine("## Design Guidelines");
            sb.AppendLine(defaultDesignSkill.Trim());
        }

        if (hostFunctions?.FormatPromptSection() is { Length: > 0 } hostFnSection)
        {
            sb.AppendLine();
            sb.AppendLine("## Host Sandbox Functions");
            sb.AppendLine(hostFnSection);
        }

        if (clientContext.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("## Application Context");
            foreach (var entry in clientContext)
            {
                if (!string.IsNullOrWhiteSpace(entry.Description))
                {
                    sb.AppendLine($"### {entry.Description.Trim()}");
                }

                if (!string.IsNullOrWhiteSpace(entry.Value))
                {
                    sb.AppendLine(entry.Value.Trim());
                }

                sb.AppendLine();
            }
        }

        return sb.ToString().Trim();
    }
}
