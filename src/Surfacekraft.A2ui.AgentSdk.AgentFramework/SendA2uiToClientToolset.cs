using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Provides the <c>send_a2ui_json_to_client</c> tool helper that builds catalog instructions and validates
/// A2UI JSON payloads emitted via tool calls.
/// </summary>
/// <param name="a2uiEnabled">Callback determining whether A2UI is enabled for the current context.</param>
/// <param name="a2uiCatalog">Callback resolving the active <see cref="A2uiCatalog"/> for the current context.</param>
/// <param name="a2uiExamples">Callback returning example A2UI payloads to append to instructions.</param>
public sealed class SendA2uiToClientToolset(
    Func<object?, bool> a2uiEnabled,
    Func<object?, A2uiCatalog> a2uiCatalog,
    Func<object?, string> a2uiExamples)
{
    /// <summary>Canonical tool name exposed to agents (<c>send_a2ui_json_to_client</c>).</summary>
    public const string ToolName = "send_a2ui_json_to_client";

    /// <summary>Result dictionary key holding the validated A2UI JSON payload on success.</summary>
    public const string ValidatedA2uiJsonKey = "validated_a2ui_json";

    /// <summary>Result dictionary key holding the error message when parsing or validation fails.</summary>
    public const string ToolErrorKey = "error";

    /// <summary>Returns whether A2UI tool output is enabled for <paramref name="context"/>.</summary>
    public bool IsEnabled(object? context = null) => a2uiEnabled(context);

    /// <summary>Builds LLM instructions combining catalog schema instructions and any configured examples.</summary>
    public string BuildInstructions(object? context = null)
    {
        var catalog = a2uiCatalog(context);
        var schemaInstructions = catalog.RenderAsLlmInstructions();
        var examples = a2uiExamples(context);
        return string.IsNullOrWhiteSpace(examples)
            ? schemaInstructions
            : $"{schemaInstructions}\n\n{examples}";
    }

    /// <summary>
    /// Parses, repairs, and validates <paramref name="a2uiJson"/> against the context's catalog, returning
    /// either <see cref="ValidatedA2uiJsonKey"/> or <see cref="ToolErrorKey"/>.
    /// </summary>
    public IReadOnlyDictionary<string, object> SendA2uiJsonToClient(string a2uiJson, object? context = null)
    {
        try
        {
            var catalog = a2uiCatalog(context);
            var payload = PayloadFixer.ParseAndFix(a2uiJson);
            catalog.Validator.Validate(payload);
            return new Dictionary<string, object>
            {
                [ValidatedA2uiJsonKey] = payload,
            };
        }
        catch (Exception ex)
        {
            return new Dictionary<string, object>
            {
                [ToolErrorKey] = $"Failed to call A2UI tool {ToolName}: {ex.Message}",
            };
        }
    }
}
