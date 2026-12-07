using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Prompt;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;

/// <summary>
/// Generates system prompts for the Direct JSON inference format.
/// </summary>
public sealed class DirectJsonPromptGenerator : PromptGenerator
{
    /// <summary>
    /// Identifier constant representing an inline catalog in prompt definitions.
    /// </summary>
    public const string InlineCatalogName = "inline_catalog";

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly DirectJsonDecompiler _decompiler;

    /// <summary>
    /// Initializes a new <see cref="DirectJsonPromptGenerator"/> for the specified catalogs and options.
    /// </summary>
    /// <param name="catalogs">The catalogs to document in generated prompts.</param>
    /// <param name="examples">Optional conversation-turn examples represented as A2UI message sequences.</param>
    /// <param name="allowedMessages">Optional allowlist of A2UI message types included in schema instructions.</param>
    /// <param name="agentConnectedFunctions">Optional agent-callable function configuration validated against <paramref name="catalogs"/>.</param>
    /// <param name="decompiler">Optional decompiler used to format examples.</param>
    public DirectJsonPromptGenerator(
        IEnumerable<A2uiCatalog> catalogs,
        IEnumerable<IEnumerable<JsonObject>>? examples = null,
        IEnumerable<string>? allowedMessages = null,
        AgentCallableFunctions? agentConnectedFunctions = null,
        DirectJsonDecompiler? decompiler = null)
    {
        _catalogs = CatalogHelpers.CheckCatalogs(catalogs);
        agentConnectedFunctions?.ValidateAgainstCatalogs(_catalogs);
        _examples = examples?.Select(t => (IReadOnlyList<JsonObject>)t.Select(m => (JsonObject)m.DeepClone()).ToList()).ToList();
        _allowedMessages = allowedMessages?.ToList();
        _decompiler = decompiler ?? new DirectJsonDecompiler();
    }

    /// <summary>
    /// Gets the catalogs bound to this prompt generator.
    /// </summary>
    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;

    /// <summary>
    /// Gets the optional few-shot example message turns configured for this generator.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<JsonObject>>? Examples => _examples;

    /// <summary>
    /// Gets the optional allowlist of A2UI message types included in generated rules.
    /// </summary>
    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;

    /// <summary>
    /// Generates workflow rules and pruned protocol schema instructions for Direct JSON output.
    /// </summary>
    /// <param name="allowedMessages">Optional allowlist overriding <see cref="AllowedMessages"/>.</param>
    /// <returns>The base rules and protocol schema prompt section.</returns>
    public override string GenerateBaseRules(IReadOnlyList<string>? allowedMessages = null)
    {
        var effectiveAllowed = allowedMessages ?? _allowedMessages;
        var protocolBlock = DirectJsonSchemaPrompt.ProtocolSchemaPrompt(_catalogs, effectiveAllowed);
        return $"{A2uiConstants.DefaultWorkflowRules}\n\n{protocolBlock}";
    }

    /// <summary>
    /// Generates Direct JSON catalog schema instructions.
    /// </summary>
    /// <param name="includeSchema"><c>true</c> to include the catalog JSON schema; <c>false</c> to return an empty string.</param>
    /// <param name="catalog">Optional specific catalog to format instead of all <see cref="Catalogs"/>.</param>
    /// <returns>The formatted catalog schema instructions, or an empty string.</returns>
    public override string GenerateCatalogInstructions(
        bool includeSchema = true,
        A2uiCatalog? catalog = null)
    {
        if (!includeSchema)
        {
            return "";
        }

        var targetCatalogs = catalog is not null ? new[] { catalog } : _catalogs;
        return DirectJsonSchemaPrompt.CatalogSchemaPrompt(targetCatalogs);
    }

    /// <summary>
    /// Generates tagged <c>&lt;a2ui-json&gt;</c> example blocks from <see cref="Examples"/>.
    /// </summary>
    /// <param name="catalog">Optional catalog prioritized when validating examples.</param>
    /// <param name="validate"><c>true</c> to validate each example payload before formatting.</param>
    /// <returns>Formatted example blocks, or an empty string when no examples are configured.</returns>
    public override string GenerateExamples(
        A2uiCatalog? catalog = null,
        bool validate = false)
    {
        if (_examples is null || _examples.Count == 0)
        {
            return "";
        }

        var activeCatalogs = _catalogs.ToList();
        if (catalog is not null)
        {
            activeCatalogs = [catalog, .. activeCatalogs.Where(c => !ReferenceEquals(c, catalog))];
        }

        var blocks = new List<string>();
        foreach (var turn in _examples)
        {
            var dicts = MessageHelpers.ToMessageDicts(turn);
            if (validate)
            {
                RendererState.ValidatePayload(dicts, activeCatalogs);
            }

            var decompiled = _decompiler.Decompile(dicts);
            blocks.Add($"{DirectJsonBlocks.OpenTag}\n{decompiled}\n{DirectJsonBlocks.CloseTag}");
        }

        return string.Join("\n\n", blocks);
    }

    /// <summary>
    /// Generates a complete system prompt, optionally loading few-shot examples from <paramref name="examplePaths"/>.
    /// </summary>
    /// <param name="roleDescription">Optional agent role description.</param>
    /// <param name="workflowDescription">Optional workflow description.</param>
    /// <param name="uiDescription">Optional UI description.</param>
    /// <param name="examplePaths">Optional paths to JSON example files or directories.</param>
    /// <param name="includeSchema"><c>true</c> to include catalog schema instructions.</param>
    /// <param name="validateExamples"><c>true</c> to validate loaded examples against <see cref="Catalogs"/>.</param>
    /// <returns>The assembled system prompt text.</returns>
    public override string GenerateSystemPrompt(
        string? roleDescription = null,
        string? workflowDescription = null,
        string? uiDescription = null,
        IEnumerable<string>? examplePaths = null,
        bool includeSchema = true,
        bool validateExamples = true)
    {
        if (examplePaths is not null)
        {
            var promptParts = AssembleInstructions(roleDescription, workflowDescription, uiDescription);
            var baseAndCatalog = AssembleInstructions(
                this,
                includeSchema: includeSchema,
                includeExamples: false);
            if (!string.IsNullOrEmpty(baseAndCatalog))
            {
                promptParts.Add(baseAndCatalog);
            }

            var examplesStr = ExamplesLoader.LoadExamples(
                examplePaths,
                _catalogs,
                msgs => _decompiler.Decompile(msgs, includeTags: true),
                validate: validateExamples);
            if (!string.IsNullOrEmpty(examplesStr))
            {
                promptParts.Add($"### Examples:\n\n{examplesStr}");
            }

            return string.Join("\n\n", promptParts);
        }

        return Generate(
            roleDescription: roleDescription,
            workflowDescription: workflowDescription,
            uiDescription: uiDescription,
            includeSchema: includeSchema,
            includeExamples: true,
            validateExamples: validateExamples);
    }
}
