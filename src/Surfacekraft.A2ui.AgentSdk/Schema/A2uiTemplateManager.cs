using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// An <see cref="IInferenceStrategy"/> that generates system prompts from predefined UI template strings
/// rather than dynamically loading and rendering catalog schemas.
/// </summary>
/// <remarks>
/// Use this when you have a pre-written, hand-crafted UI description that you want to inject into
/// the LLM system prompt instead of using a dynamically-generated schema block.
/// Template selection follows the same <c>supportedCatalogIds</c> matching logic as
/// <see cref="A2uiSchemaManager"/>: the first template whose <see cref="UiTemplate.Name"/> matches
/// an ID in the client's <c>supportedCatalogIds</c> capability list is used. When there is no match,
/// the first template is selected as the default.
/// </remarks>
public sealed class A2uiTemplateManager : IInferenceStrategy
{
    /// <summary>A named UI template containing pre-written instructions and optional few-shot examples.</summary>
    /// <param name="Name">Identifier used for catalog-style selection via <c>supportedCatalogIds</c>.</param>
    /// <param name="Instructions">Pre-written UI instructions injected when <c>includeSchema = true</c>.</param>
    /// <param name="Examples">Optional pre-written examples injected when <c>includeExamples = true</c>.</param>
    public sealed record UiTemplate(string Name, string Instructions, string? Examples = null);

    private readonly List<UiTemplate> _templates;

    /// <summary>
    /// Initializes a new instance of <see cref="A2uiTemplateManager"/> with one or more templates.
    /// </summary>
    public A2uiTemplateManager(IReadOnlyList<UiTemplate> templates)
    {
        ArgumentNullException.ThrowIfNull(templates);
        if (templates.Count == 0)
        {
            throw new ArgumentException("At least one template is required.", nameof(templates));
        }

        _templates = [..templates];
    }

    /// <summary>
    /// Gets the names of all registered UI templates.
    /// </summary>
    public IReadOnlyList<string> TemplateNames => _templates.Select(t => t.Name).ToList();

    /// <inheritdoc/>
    /// <remarks>
    /// <paramref name="allowedComponents"/>, <paramref name="allowedMessages"/>, and
    /// <paramref name="validateExamples"/> are not applicable to static templates and are ignored.
    /// </remarks>
    public string GenerateSystemPrompt(
        string roleDescription,
        string workflowDescription = "",
        string uiDescription = "",
        JsonObject? clientUiCapabilities = null,
        IReadOnlyList<string>? allowedComponents = null,
        IReadOnlyList<string>? allowedMessages = null,
        bool includeSchema = false,
        bool includeExamples = false,
        bool validateExamples = false)
    {
        var template = SelectTemplate(clientUiCapabilities);

        var parts = new List<string> { roleDescription };
        var workflow = string.IsNullOrWhiteSpace(workflowDescription)
            ? A2uiConstants.DefaultWorkflowRules
            : $"{A2uiConstants.DefaultWorkflowRules}\n{workflowDescription}";
        parts.Add($"## Workflow Description:\n{workflow}");

        if (!string.IsNullOrWhiteSpace(uiDescription))
        {
            parts.Add($"## UI Description:\n{uiDescription}");
        }

        if (includeSchema && !string.IsNullOrWhiteSpace(template.Instructions))
        {
            parts.Add(template.Instructions);
        }

        if (includeExamples && !string.IsNullOrWhiteSpace(template.Examples))
        {
            parts.Add($"### Examples:\n{template.Examples}");
        }

        return string.Join("\n\n", parts);
    }

    private UiTemplate SelectTemplate(JsonObject? clientUiCapabilities)
    {
        if (clientUiCapabilities is null)
        {
            return _templates[0];
        }

        var clientSupported = (clientUiCapabilities[A2uiConstants.SupportedCatalogIdsKey] as JsonArray)?
            .Select(n => n?.GetValue<string>())
            .OfType<string>()
            .ToList() ?? [];

        if (clientSupported.Count == 0)
        {
            return _templates[0];
        }

        var templateMap = _templates.ToDictionary(t => t.Name, StringComparer.Ordinal);
        foreach (var id in clientSupported)
        {
            if (templateMap.TryGetValue(id, out var found))
            {
                return found;
            }
        }

        return _templates[0];
    }
}
