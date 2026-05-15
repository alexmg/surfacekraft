using System.Text.Json.Nodes;
using A2UI.AgentSdk.Parser;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.AgentFramework;

public sealed class SendA2uiToClientToolset(
    Func<object?, bool> a2uiEnabled,
    Func<object?, A2uiCatalog> a2uiCatalog,
    Func<object?, string> a2uiExamples)
{
    public const string ToolName = "send_a2ui_json_to_client";
    public const string ValidatedA2uiJsonKey = "validated_a2ui_json";
    public const string ToolErrorKey = "error";

    public bool IsEnabled(object? context = null) => a2uiEnabled(context);

    public string BuildInstructions(object? context = null)
    {
        var catalog = a2uiCatalog(context);
        var schemaInstructions = catalog.RenderAsLlmInstructions();
        var examples = a2uiExamples(context);
        return string.IsNullOrWhiteSpace(examples)
            ? schemaInstructions
            : $"{schemaInstructions}\n\n{examples}";
    }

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
