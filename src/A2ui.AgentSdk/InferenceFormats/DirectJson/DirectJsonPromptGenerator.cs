using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.InferenceFormats.Shared;
using A2ui.AgentSdk.Parser;
using A2ui.AgentSdk.Prompt;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats.DirectJson;

public sealed class DirectJsonPromptGenerator : PromptGenerator
{
    public const string InlineCatalogName = "inline_catalog";

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly DirectJsonDecompiler _decompiler;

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

    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    public IReadOnlyList<IReadOnlyList<JsonObject>>? Examples => _examples;
    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;

    public override string GenerateBaseRules(IReadOnlyList<string>? allowedMessages = null)
    {
        var effectiveAllowed = allowedMessages ?? _allowedMessages;
        var protocolBlock = DirectJsonSchemaPrompt.ProtocolSchemaPrompt(_catalogs, effectiveAllowed);
        return $"{A2uiConstants.DefaultWorkflowRules}\n\n{protocolBlock}";
    }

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
