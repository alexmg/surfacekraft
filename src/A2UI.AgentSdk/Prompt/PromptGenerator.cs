using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.Prompt;

/// <summary>
/// Generates system prompt text for one inference format.
/// </summary>
public abstract class PromptGenerator
{
    public virtual IReadOnlyList<A2uiCatalog> Catalogs => [];

    public abstract string GenerateBaseRules(IReadOnlyList<string>? allowedMessages = null);

    public abstract string GenerateCatalogInstructions(
        bool includeSchema = true,
        A2uiCatalog? catalog = null);

    public abstract string GenerateExamples(
        A2uiCatalog? catalog = null,
        bool validate = false);

    public virtual string Generate(
        string? roleDescription = null,
        string? workflowDescription = null,
        string? uiDescription = null,
        bool includeSchema = true,
        bool includeExamples = true,
        bool validateExamples = false,
        IReadOnlyList<string>? allowedMessages = null)
    {
        var promptParts = new List<string>();
        if (!string.IsNullOrEmpty(roleDescription))
        {
            promptParts.Add(roleDescription);
        }

        if (!string.IsNullOrEmpty(workflowDescription))
        {
            promptParts.Add($"## Workflow Description:\n{workflowDescription}");
        }

        if (!string.IsNullOrEmpty(uiDescription))
        {
            promptParts.Add($"## UI Description:\n{uiDescription}");
        }

        var instructions = AssembleInstructions(
            this,
            includeSchema: includeSchema,
            includeExamples: includeExamples,
            validateExamples: validateExamples,
            allowedMessages: allowedMessages);
        if (!string.IsNullOrEmpty(instructions))
        {
            promptParts.Add(instructions);
        }

        return string.Join("\n\n", promptParts);
    }

    public virtual string GenerateSystemPrompt(
        string? roleDescription = null,
        string? workflowDescription = null,
        string? uiDescription = null,
        IEnumerable<string>? examplePaths = null,
        bool includeSchema = true,
        bool validateExamples = true) =>
        Generate(
            roleDescription: roleDescription,
            workflowDescription: workflowDescription,
            uiDescription: uiDescription,
            includeSchema: includeSchema,
            includeExamples: true,
            validateExamples: validateExamples);

    public static string AssembleInstructions(
        PromptGenerator generator,
        IReadOnlyList<A2uiCatalog>? catalogs = null,
        bool includeSchema = true,
        bool includeExamples = true,
        bool validateExamples = false,
        IReadOnlyList<string>? allowedMessages = null)
    {
        ArgumentNullException.ThrowIfNull(generator);

        var promptParts = new List<string>();
        var baseRules = generator.GenerateBaseRules(allowedMessages: allowedMessages);
        if (!string.IsNullOrEmpty(baseRules))
        {
            promptParts.Add(baseRules);
        }

        if (catalogs is not null)
        {
            foreach (var cat in catalogs)
            {
                var catInstructions = generator.GenerateCatalogInstructions(
                    includeSchema: includeSchema,
                    catalog: cat);
                if (!string.IsNullOrEmpty(catInstructions))
                {
                    promptParts.Add(catInstructions);
                }
            }
        }
        else
        {
            var catInstructions = generator.GenerateCatalogInstructions(includeSchema: includeSchema);
            if (!string.IsNullOrEmpty(catInstructions))
            {
                promptParts.Add(catInstructions);
            }
        }

        var instructions = string.Join("\n\n", promptParts);
        if (!includeExamples)
        {
            return instructions;
        }

        var examplesBlocks = new List<string>();
        if (catalogs is not null)
        {
            var seenExamples = new HashSet<string>(StringComparer.Ordinal);
            foreach (var cat in catalogs)
            {
                var exStr = generator.GenerateExamples(catalog: cat, validate: validateExamples);
                if (!string.IsNullOrEmpty(exStr) && seenExamples.Add(exStr))
                {
                    examplesBlocks.Add(exStr);
                }
            }
        }
        else
        {
            var exStr = generator.GenerateExamples(validate: validateExamples);
            if (!string.IsNullOrEmpty(exStr))
            {
                examplesBlocks.Add(exStr);
            }
        }

        if (examplesBlocks.Count > 0)
        {
            var allExamples = string.Join("\n\n", examplesBlocks);
            instructions = !string.IsNullOrEmpty(instructions)
                ? $"{instructions}{A2uiConstants.ExamplesHeading}{allExamples}"
                : $"{A2uiConstants.ExamplesHeading.TrimStart()}{allExamples}";
        }

        return instructions;
    }

    public static List<string> AssembleInstructions(
        string? roleDescription = null,
        string? workflowDescription = null,
        string? uiDescription = null)
    {
        var sections = new List<string>();
        if (!string.IsNullOrEmpty(roleDescription))
        {
            sections.Add(roleDescription);
        }

        if (!string.IsNullOrEmpty(workflowDescription))
        {
            sections.Add($"## Workflow Description:\n{workflowDescription}");
        }

        if (!string.IsNullOrEmpty(uiDescription))
        {
            sections.Add($"## UI Description:\n{uiDescription}");
        }

        return sections;
    }
}
