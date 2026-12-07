using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Prompt;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Generates system prompts, positional signatures, and examples for the A2UI Express DSL format.
/// </summary>
public sealed partial class ExpressPromptGenerator : PromptGenerator
{
    private static readonly string[] ExampleMessageKeys =
    [
        "createSurface",
        "updateComponents",
        "updateDataModel",
        "deleteSurface",
        "callFunction",
        "callRendererFunction"
    ];

    private const string EventRuleV10 =
        "8. Action events: represent server-side actions using the Event helper," +
        " `Event(name, context?, userMessage=...)`:\n" +
        "   Event(\"save_deal\", {rep: $/form/rep})\n" +
        "   Event(\"reply\", userMessage=\"Replying now\")\n" +
        "   Event(\"save_deal\", {rep: $/form/rep}, userMessage=$/form/summary)\n" +
        "   The context map is optional. Pass `userMessage=` as a keyword" +
        " argument (a string, `$path` binding, or function call) to set the" +
        " message shown on the user's behalf when the event fires.";

    private const string EventRulePreV10 =
        "8. Action events: represent server-side actions using the Event helper:\n" +
        "   Event(\"save_deal\", {rep: $/form/rep})";

    private const string ExpressRulesPrefix =
        """"
        # A2UI Express DSL Output Contract

        You must output the user interface using A2UI Express.

        IMPORTANT: You MUST always surround the entire A2UI Express block with the literal sentinel tags `<a2ui>` and `</a2ui>` (always include both the opening and closing tags; do NOT wrap the tags in backticks or replace the opening tag with a markdown code fence such as ```a2ui).

        The host compiler will compile your A2UI Express output into the correct JSON envelopes automatically.

        ## Grammar Rules

        1. Component constructors can be assigned to variables or nested inline inside parent component arguments:
           header = ComponentA(prop1="val1")
           root = ComponentB([header, ComponentC("Click", action=Event("submit"))])

           Keyword arguments (`param=value`) and positional arguments with `_` placeholders are supported.

           Variable names MUST start with a letter or underscore, and only contain letters, digits, and underscores.

        2. The interface tree must have a single entry point assigned to the reserved variable 'root'.

        3. Primitives:
           - Strings: Quoted with `"` or `"""`. Support for `\n`, `\t`, `\\`, and `\"` escapes.
             Raw Strings: Prefaced by `r` (e.g., `r"..."` or `r"""..."""`), with no escape processing.
           - Numbers: write as integers or decimals, e.g., 42
           - Booleans: write true or false
           - Null values: write null
           - Dates & Times: Values for date-time inputs (e.g. in DateTimeInput) must strictly use RFC 3339 format with a timezone offset (e.g. "2026-03-14T00:00:00Z").

        4. Lists: represent as arrays, e.g., [child1, child2].

        5. Maps: represent as key-value blocks, e.g., {title: "Overview", child: contentCol}. Map keys are always literal strings (dynamic variable resolution is not supported for keys).

        6. Data bindings: prefix absolute paths in the data model with '$', e.g., $/user/firstName.
           Prefix relative list scopes with '$', e.g., $firstName.
           A lone '$' represents an empty relative path which resolves to the root of the current context (e.g. inside a template, representing the entire item itself).

        7. Logic and validation: prefix client check rules with '?', e.g., ?required or ?regex("^[0-9]{5}$"). To specify a custom error message for validation failures, append it as an extra string argument, e.g. ?regex("^[0-9]{5}$", "Postal code must be 5 digits").
        """";

    private const string ExpressRulesSuffix =
        """
        9. Nested functions: call client functions directly using catalog signatures, for example myFunction("value").

        10. Data model population: Assign a value directly to an absolute data path (e.g. $/path/to/key = "value") to populate or initialize values inside the shared dataModel. The value can be a primitive, array, or map.

        11. Dynamic list templates: If a component expects a template child list, represent it using the _template helper:
            _template($/path/to/list, itemTemplate)
            And define the template component variable on another line, utilizing relative path references prefixed with $:
            itemTemplate = Image($url)

        12. To delete a user interface surface, output the standalone `deleteSurface(surfaceId)` command (no variable assignment):
            deleteSurface("dashboard-surface-1")

        13. Static properties: Arguments annotated with '(static)' in the signatures below MUST be defined as literal values or arrays inline. You CANNOT use a dynamic data binding path (prefixed by $) for these arguments.

        14. Required actions: Parameters named 'action' (or annotated in component signatures) are strictly required. You must pass a valid Event (e.g. Event("click")) or function call. If no specific action is described in the user request, you must provide a dummy click event like Event("click") instead of passing null or omitting the parameter.

        15. Surface targeting: Output `surface(surfaceId)` to specify or target a user interface surface:
            surface("dashboard-surface-1")
            root = ComponentA(...)
        """;

    /// <summary>
    /// Full A2UI Express DSL output contract and grammar rules for A2UI v1.0+.
    /// </summary>
    public static readonly string ExpressRules =
        $"{ExpressRulesPrefix}\n\n{EventRuleV10}\n\n{ExpressRulesSuffix}".Replace("\r\n", "\n");

    private static readonly string ExpressRulesPreV10 =
        $"{ExpressRulesPrefix}\n\n{EventRulePreV10}\n\n{ExpressRulesSuffix}".Replace("\r\n", "\n");

    private const string RootExampleLine = "root = ComponentA(...)";

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly AgentCallableFunctions? _agentConnectedFunctions;
    private readonly string _version;
    private readonly Dictionary<string, CatalogSchemaHelper> _helpers;
    private readonly ExpressDecompiler _decompiler;

    /// <summary>
    /// Initializes a new <see cref="ExpressPromptGenerator"/> for the specified catalogs and options.
    /// </summary>
    /// <param name="catalogs">The catalogs to document in generated prompts.</param>
    /// <param name="examples">Optional conversation-turn examples represented as A2UI message sequences.</param>
    /// <param name="allowedMessages">Optional allowlist of A2UI message types included in generated rules.</param>
    /// <param name="version">Optional protocol version override.</param>
    /// <param name="agentConnectedFunctions">Optional agent-callable function configuration validated against <paramref name="catalogs"/>.</param>
    /// <param name="decompiler">Optional decompiler used to format examples.</param>
    public ExpressPromptGenerator(
        IEnumerable<A2uiCatalog> catalogs,
        IEnumerable<IEnumerable<JsonObject>>? examples = null,
        IEnumerable<string>? allowedMessages = null,
        string? version = null,
        AgentCallableFunctions? agentConnectedFunctions = null,
        ExpressDecompiler? decompiler = null)
    {
        var checkedCatalogs = CatalogHelpers.CheckMixedCatalogs(catalogs);
        _catalogs = checkedCatalogs;
        _examples = examples?.Select(t => (IReadOnlyList<JsonObject>)t.Select(m => (JsonObject)m.DeepClone()).ToList()).ToList();
        _allowedMessages = allowedMessages?.ToList();
        _version = version ?? CatalogHelpers.CatalogsProtocolVersion(checkedCatalogs);
        var (_, _, helpers) = CatalogHelpers.BuildCatalogHelpers(checkedCatalogs, _version);
        _helpers = helpers;
        agentConnectedFunctions?.ValidateAgainstCatalogs(_catalogs);
        _agentConnectedFunctions = agentConnectedFunctions;
        _decompiler = decompiler ?? new ExpressDecompiler(_catalogs, _version);
    }

    /// <summary>
    /// Initializes a new <see cref="ExpressPromptGenerator"/> with the specified catalogs, agent-callable functions, and optional decompiler.
    /// </summary>
    /// <param name="catalogs">The catalogs to document in generated prompts.</param>
    /// <param name="agentConnectedFunctions">Optional agent-callable function configuration validated against <paramref name="catalogs"/>.</param>
    /// <param name="decompiler">Optional decompiler used to format examples.</param>
    public ExpressPromptGenerator(
        IEnumerable<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions,
        ExpressDecompiler? decompiler = null)
        : this(catalogs, examples: null, allowedMessages: null, version: null, agentConnectedFunctions: agentConnectedFunctions, decompiler: decompiler)
    {
    }

    /// <summary>
    /// Gets the catalogs bound to this prompt generator.
    /// </summary>
    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;

    /// <summary>
    /// Gets the schema helpers keyed by catalog identifier.
    /// </summary>
    public IReadOnlyDictionary<string, CatalogSchemaHelper> Helpers => _helpers;

    /// <summary>
    /// Generates the Express DSL output contract, grammar rules, and optional system function signatures.
    /// </summary>
    /// <param name="allowedMessages">Optional allowlist of A2UI message types overriding the configured allowlist.</param>
    /// <returns>The base Express rules section.</returns>
    public override string GenerateBaseRules(IReadOnlyList<string>? allowedMessages = null)
    {
        var effectiveAllowed = allowedMessages?.ToList() ?? _allowedMessages;
        var callableFns = new List<string>();
        if (A2uiVersionExtensions.IsAtLeastVersion(_version, "1.0"))
        {
            var autoCallable = CatalogHelpers.GetAgentCallableFunctions(_catalogs);
            if (_agentConnectedFunctions is not null)
            {
                foreach (var fn in _agentConnectedFunctions.ResolveFunctionNames(_catalogs))
                {
                    if (!autoCallable.Contains(fn, StringComparer.Ordinal))
                        autoCallable.Add(fn);
                }
            }
            callableFns.AddRange(autoCallable);
        }

        var sourceRules = A2uiVersionExtensions.IsAtLeastVersion(_version, "1.0")
            ? ExpressRules
            : ExpressRulesPreV10;

        var baseRules = (effectiveAllowed is null && callableFns.Count == 0)
            ? sourceRules
            : FilterExpressRules(effectiveAllowed, callableFns, sourceRules);

        var rootComponent = ExampleRootComponent(_catalogs);
        if (rootComponent is not null)
            baseRules = baseRules.Replace(RootExampleLine, $"root = {rootComponent}(...)", StringComparison.Ordinal);

        HashSet<string>? allowedSet = effectiveAllowed is not null
            ? new HashSet<string>(effectiveAllowed, StringComparer.Ordinal)
            : null;

        bool Allows(params string[] messages) =>
            allowedSet is null || messages.Any(allowedSet.Contains);

        string[] componentMessages =
        [
            "createSurface",
            "CreateSurfaceMessage",
            "updateComponents",
            "UpdateComponentsMessage"
        ];
        string[] dataMessages = ["updateDataModel", "UpdateDataModelMessage"];

        var prompt = baseRules;
        if (_catalogs.Count > 1 && Allows([.. componentMessages, .. dataMessages]))
            prompt = RenumberRules($"{baseRules}\n\n{MultiCatalogRules(_helpers)}");

        var sections = new List<string> { prompt };
        if (Allows(componentMessages))
        {
            var sysFunctions = GenerateSystemFunctionSignatures();
            if (!string.IsNullOrEmpty(sysFunctions))
                sections.Add(sysFunctions);
        }

        return string.Join("\n\n", sections);
    }

    /// <summary>
    /// Generates positional component and function signatures along with catalog instructions.
    /// </summary>
    /// <param name="includeSchema"><c>true</c> to include catalog signatures and instructions; <c>false</c> to return an empty string.</param>
    /// <param name="catalog">Optional specific catalog to describe instead of all <see cref="Catalogs"/>.</param>
    /// <returns>The formatted catalog instructions, or an empty string.</returns>
    public override string GenerateCatalogInstructions(
        bool includeSchema = true,
        A2uiCatalog? catalog = null)
    {
        if (!includeSchema)
            return "";
        if (catalog is not null)
            return BuildCatalogDescription(includeSchema: true, catalog: catalog);
        if (_catalogs.Count <= 1)
            return BuildCatalogDescription(includeSchema: true);

        var sections = new List<string>();
        foreach (var cat in _catalogs)
        {
            var desc = BuildCatalogDescription(includeSchema: true, catalog: cat);
            sections.Add($"# Catalog `{cat.CatalogId}`\n\n{desc}");
        }
        return string.Join("\n\n", sections);
    }

    /// <summary>
    /// Generates tagged <c>&lt;a2ui&gt;</c> Express DSL examples from the configured example message turns.
    /// </summary>
    /// <param name="catalog">Optional catalog prioritized when validating examples.</param>
    /// <param name="validate"><c>true</c> to validate each example payload before decompiling.</param>
    /// <returns>Formatted Express example blocks, or an empty string when no examples are configured.</returns>
    public override string GenerateExamples(
        A2uiCatalog? catalog = null,
        bool validate = false)
    {
        if (_examples is null || _examples.Count == 0)
            return "";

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
                RendererState.ValidatePayload(activeCatalogs, dicts);
            var dsl = Decompile(dicts);
            blocks.Add(WrapDecompiledBlocks([dsl]));
        }
        return string.Join("\n\n", blocks);
    }

    /// <summary>
    /// Decompiles A2UI JSON messages into untagged Express DSL text.
    /// </summary>
    /// <param name="a2uiPayload">The A2UI protocol messages to decompile.</param>
    /// <returns>The formatted Express DSL text.</returns>
    public string Decompile(IEnumerable<JsonObject> a2uiPayload) =>
        _decompiler.Decompile(a2uiPayload, includeTags: false);

    /// <summary>
    /// Wraps one or more decompiled Express DSL blocks in <c>&lt;a2ui&gt;</c> and <c>&lt;/a2ui&gt;</c> sentinel tags.
    /// </summary>
    /// <param name="blocks">The decompiled Express DSL block strings.</param>
    /// <returns>The tagged Express DSL string.</returns>
    public string WrapDecompiledBlocks(IEnumerable<string> blocks) =>
        $"{ExpressBlocks.OpenTag}\n{string.Join("\n", blocks)}\n{ExpressBlocks.CloseTag}";

    private string GenerateSystemFunctionSignatures()
    {
        var h = _helpers.Values.FirstOrDefault();
        if (h is null || h.SystemFunctions.Count == 0)
            return "";
        var sigs = FormatFunctionSignatures(h, h.SystemFunctions.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList());
        return
            "## System Functions\n\nThese functions are defined by the A2UI" +
            " protocol, not by a catalog. Call them by their `@` name, like any" +
            " function, and never add a `catalogId` to them:\n" +
            sigs;
    }

    private string BuildCatalogDescription(bool includeSchema = true, A2uiCatalog? catalog = null)
    {
        if (!includeSchema)
            return "";

        CatalogSchemaHelper? h;
        if (catalog is not null)
        {
            if (!_helpers.TryGetValue(catalog.CatalogId, out h))
                h = new CatalogSchemaHelper(catalog, _version);
        }
        else
        {
            h = _helpers.Values.FirstOrDefault();
        }

        var compSigs = GenerateComponentSignatures(h);
        var funcSigs = GenerateFunctionSignatures(h);
        var catalogInstructions = TryGetString(h?.Catalog["instructions"]) ?? "";

        if (!string.IsNullOrEmpty(catalogInstructions) && h is not null)
        {
            var instructionsCatalogId = h.CatalogModel.CatalogId;
            catalogInstructions = Regex.Replace(
                catalogInstructions,
                @"```json\s*\r?\n(.*?)\r?\n```",
                match => ReplaceJsonBlockInInstructions(match, instructionsCatalogId),
                RegexOptions.Singleline);
        }

        var catalogInstructionsBlock = !string.IsNullOrEmpty(catalogInstructions)
            ? $"\n\n## Catalog Instructions\n\n{catalogInstructions}"
            : "";

        return
            "## Positional Component Signatures\n\nUse these exact positional" +
            " signatures to instantiate components. Do not output property" +
            $" keys:\n{compSigs}\n\n## Positional Function Signatures\n\nUse these" +
            " exact positional signatures to instantiate check rules or logic" +
            $" functions:\n{funcSigs}{catalogInstructionsBlock}";
    }

    private string ReplaceJsonBlockInInstructions(Match match, string catalogId)
    {
        var dsl = DecompileExampleMessages(match.Groups[1].Value.Trim(), catalogId);
        if (dsl is null)
            return match.Value;
        return $"```\n{WrapDecompiledBlocks([dsl])}\n```";
    }

    private string? DecompileExampleMessages(string jsonContent, string? defaultCatalogId = null)
    {
        try
        {
            var parsed = JsonNode.Parse(jsonContent);
            List<JsonObject> messages;
            if (parsed is JsonObject singleObj)
                messages = [singleObj];
            else if (parsed is JsonArray arr && arr.Count > 0 && arr.All(n => n is JsonObject))
                messages = arr.OfType<JsonObject>().ToList();
            else
                return null;

            if (!messages.All(msg => ExampleMessageKeys.Any(msg.ContainsKey)))
                return null;

            var normalized = CatalogHelpers.NormalizePromptExampleMessages(
                messages,
                version: _version,
                defaultCatalogId: defaultCatalogId ?? CatalogHelpers.SurfaceCatalogId(_catalogs));
            return Decompile(normalized);
        }
        catch
        {
            return null;
        }
    }

    private string GenerateComponentSignatures(CatalogSchemaHelper? helper = null)
    {
        var h = helper ?? _helpers.Values.FirstOrDefault();
        if (h is null)
            return "";

        var signatures = new List<string>();
        foreach (var name in h.ComponentProperties.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            var props = h.GetComponentProperties(name);
            var reqs = new HashSet<string>(h.GetComponentRequired(name), StringComparer.Ordinal);
            var compDesc = h.GetComponentDescription(name);

            var orderedArgs = new List<string>();
            var propDetails = new List<string>();

            foreach (var p in props)
            {
                bool isReq = reqs.Contains(p);
                var optSuffix = isReq ? "" : "?";
                var pSchema = h.GetPropertySchema(name, p);

                var argLabel = $"{p}{optSuffix}";
                bool isComponentId = TryGetString(pSchema?["$ref"]) is { } refStr &&
                                     refStr.Contains("ComponentId", StringComparison.Ordinal);

                if (isComponentId)
                    argLabel += " (component ID)";
                else if (!SchemaAllowsDatabinding(pSchema, h.PathKey))
                    argLabel += " (static)";

                orderedArgs.Add(argLabel);

                var pDesc = TryGetString(pSchema?["description"]);
                var enumVals = GetSchemaEnum(pSchema);

                if (!string.IsNullOrEmpty(pDesc) || (enumVals is not null && enumVals.Count > 0))
                {
                    var pLineParts = new List<string>();
                    if (!string.IsNullOrEmpty(pDesc))
                        pLineParts.Add(pDesc);
                    if (enumVals is not null && enumVals.Count > 0)
                    {
                        var enumValsStr = string.Join(", ", enumVals.Select(v => $"'{v}'"));
                        pLineParts.Add($"Must be one of: {enumValsStr}");
                    }
                    propDetails.Add($"  - {p}: {string.Join(" ", pLineParts)}");
                }

                if (pSchema is not null && enumVals is not { Count: > 0 })
                {
                    var structured = ResolveStructuredProperty(h, pSchema, h.PathKey, h.CallKey);
                    if (structured is { Kind: "object", Properties: var objProps })
                    {
                        var subKeys = FormatSubKeyLines(objProps);
                        if (propDetails.Count > 0 && propDetails[^1].StartsWith($"  - {p}:", StringComparison.Ordinal))
                            propDetails[^1] += "\n    Map keys:\n" + string.Join("\n", subKeys);
                        else
                            propDetails.Add($"  - {p}: Map with keys:\n" + string.Join("\n", subKeys));
                    }
                    else if (structured is { Kind: "array", Properties: var itemProps })
                    {
                        var subKeys = FormatSubKeyLines(itemProps);
                        if (propDetails.Count > 0 && propDetails[^1].StartsWith($"  - {p}:", StringComparison.Ordinal))
                            propDetails[^1] += "\n    List of maps keys:\n" + string.Join("\n", subKeys);
                        else
                            propDetails.Add($"  - {p}: List of maps with keys:\n" + string.Join("\n", subKeys));
                    }
                }
            }

            var sig = $"• {name}({string.Join(", ", orderedArgs)})";
            if (!string.IsNullOrEmpty(compDesc))
            {
                var descIndented = compDesc.Replace("\n", "\n    ", StringComparison.Ordinal);
                sig += $"\n  - Description: {descIndented}";
            }
            if (propDetails.Count > 0)
                sig += "\n" + string.Join("\n", propDetails);

            signatures.Add(sig);
        }

        return string.Join("\n", signatures);
    }

    private string GenerateFunctionSignatures(CatalogSchemaHelper? helper = null)
    {
        var h = helper ?? _helpers.Values.FirstOrDefault();
        if (h is null)
            return "";
        return FormatFunctionSignatures(h, h.FunctionProperties.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList());
    }

    private static string FormatFunctionSignatures(CatalogSchemaHelper h, IReadOnlyList<string> names)
    {
        var signatures = new List<string>();
        foreach (var name in names)
        {
            var props = h.GetFunctionProperties(name);
            var reqs = new HashSet<string>(h.GetFunctionRequired(name), StringComparer.Ordinal);
            var fDesc = h.GetFunctionDescription(name);

            var orderedArgs = new List<string>();
            var propDetails = new List<string>();

            var funcSchema = h.Functions.GetValueOrDefault(name) ?? h.SystemFunctions.GetValueOrDefault(name);
            var argsProperties = funcSchema?["properties"]?["args"]?["properties"] as JsonObject;

            foreach (var p in props)
            {
                bool isReq = reqs.Contains(p);
                var optSuffix = isReq ? "" : "?";
                orderedArgs.Add($"{p}{optSuffix}");

                var pSchema = argsProperties?[p] as JsonObject;
                var pDesc = TryGetString(pSchema?["description"]);
                if (!string.IsNullOrEmpty(pDesc))
                    propDetails.Add($"  - {p}: {pDesc}");
            }

            var sig = $"• {name}({string.Join(", ", orderedArgs)})";
            if (!string.IsNullOrEmpty(fDesc))
            {
                var descIndented = fDesc.Replace("\n", "\n    ", StringComparison.Ordinal);
                sig += $"\n  - Description: {descIndented}";
            }
            if (propDetails.Count > 0)
                sig += "\n" + string.Join("\n", propDetails);

            signatures.Add(sig);
        }

        return string.Join("\n", signatures);
    }

    private static string? TryGetString(JsonNode? node) =>
        node is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : null;

    private static bool IsObjectSchemaType(JsonNode? typeNode)
    {
        if (typeNode is null)
            return true;
        if (typeNode is JsonValue tv && tv.TryGetValue<string>(out var s))
            return s == "object";
        if (typeNode is JsonArray arr)
            return arr.Any(item => item is JsonValue iv && iv.TryGetValue<string>(out var itemType) && itemType == "object");
        return false;
    }

    private static bool SchemaAllowsDatabinding(
        JsonObject? propSchema,
        string pathKey = "@path",
        HashSet<JsonObject>? visited = null)
    {
        if (propSchema is null)
            return false;
        visited ??= new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        if (!visited.Add(propSchema))
            return false;

        if (TryGetString(propSchema["$ref"]) is { } refStr)
        {
            if (refStr.Contains("DataBinding", StringComparison.Ordinal) ||
                refStr.Contains("Dynamic", StringComparison.Ordinal) ||
                refStr.Contains("ChildList", StringComparison.Ordinal))
            {
                return true;
            }
        }

        if (IsObjectSchemaType(propSchema["type"]) &&
            propSchema["properties"] is JsonObject props &&
            propSchema["required"] is JsonArray reqArr)
        {
            var reqSet = reqArr
                .Select(r => r is JsonValue rv && rv.TryGetValue<string>(out var s) ? s : null)
                .Where(s => s is not null)
                .ToHashSet(StringComparer.Ordinal);
            if (props.Count == 1 && props.ContainsKey(pathKey) && reqSet.Contains(pathKey))
                return true;
            if (props.Count == 2 && props.ContainsKey("componentId") && props.ContainsKey("path") &&
                reqSet.Contains("componentId") && reqSet.Contains("path"))
                return true;
        }

        foreach (var key in new[] { "oneOf", "anyOf", "allOf" })
        {
            if (propSchema[key] is JsonArray arr)
            {
                foreach (var sub in arr.OfType<JsonObject>())
                {
                    if (SchemaAllowsDatabinding(sub, pathKey, visited))
                        return true;
                }
            }
        }
        return false;
    }

    private static List<string>? GetSchemaEnum(JsonObject? propSchema, HashSet<JsonObject>? visited = null)
    {
        if (propSchema is null)
            return null;
        visited ??= new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        if (!visited.Add(propSchema))
            return null;

        if (propSchema["enum"] is JsonArray enumArr)
            return enumArr.Select(x => x?.ToString() ?? "").ToList();

        foreach (var key in new[] { "oneOf", "anyOf", "allOf" })
        {
            if (propSchema[key] is JsonArray arr)
            {
                foreach (var sub in arr.OfType<JsonObject>())
                {
                    var enumVal = GetSchemaEnum(sub, visited);
                    if (enumVal is not null && enumVal.Count > 0)
                        return enumVal;
                }
            }
        }
        return null;
    }

    private static bool HasWireEnvelopeProperties(JsonObject schema, string pathKey, string callKey)
    {
        if (schema["properties"] is not JsonObject props || schema["required"] is not JsonArray reqArr)
            return false;

        var reqSet = reqArr
            .Select(r => r is JsonValue rv && rv.TryGetValue<string>(out var s) ? s : null)
            .Where(s => s is not null)
            .ToHashSet(StringComparer.Ordinal);

        if (props.Count == 1 && props.ContainsKey(pathKey) && reqSet.Contains(pathKey))
            return true;
        if (props.Count == 2 && props.ContainsKey("componentId") && props.ContainsKey("path") &&
            reqSet.Contains("componentId") && reqSet.Contains("path"))
            return true;

        if (callKey == "@call")
        {
            if (props.ContainsKey("@call") && reqSet.Contains("@call"))
                return true;
        }
        else if (props.ContainsKey("call") &&
                 (props.ContainsKey("args") || props.ContainsKey("returnType")) &&
                 reqSet.Contains("call"))
        {
            return true;
        }

        if (props.Count == 1)
        {
            var onlyKey = props.First().Key;
            if (onlyKey is "event" or "functionCall")
                return reqSet.Contains(onlyKey) && CatalogSchemaHelper.IsObjectOrRefSchema(props[onlyKey]);
        }

        return false;
    }

    private static bool IsProtocolWireEnvelope(
        JsonObject schema,
        string pathKey,
        string callKey,
        HashSet<JsonObject>? visited = null)
    {
        if (CatalogSchemaHelper.CommonDefName(TryGetString(schema["$ref"])) is not null)
            return true;

        visited ??= new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        if (!visited.Add(schema))
            return false;

        if (schema["allOf"] is JsonArray allOf &&
            allOf.OfType<JsonObject>().Any(s => IsProtocolWireEnvelope(s, pathKey, callKey, visited)))
        {
            return true;
        }

        return HasWireEnvelopeProperties(schema, pathKey, callKey);
    }

    private static Dictionary<string, JsonObject?>? ResolveObjectProperties(
        CatalogSchemaHelper h,
        JsonObject schema,
        string pathKey,
        string callKey,
        HashSet<JsonObject> visited)
    {
        if (visited.Contains(schema) || IsProtocolWireEnvelope(schema, pathKey, callKey))
            return null;

        visited.Add(schema);
        try
        {
            var resolved = schema["$ref"] is not null && !ReferenceEquals(h.ResolveRef(schema), schema)
                ? h.ResolveRef(schema)
                : schema;
            if (!ReferenceEquals(resolved, schema))
            {
                if (visited.Contains(resolved) || IsProtocolWireEnvelope(resolved, pathKey, callKey))
                    return null;
                visited.Add(resolved);
            }

            try
            {
                if (resolved["allOf"] is JsonArray allOf)
                {
                    var merged = new Dictionary<string, JsonObject?>(StringComparer.Ordinal);
                    foreach (var sub in allOf.OfType<JsonObject>())
                    {
                        var subProps = ResolveObjectProperties(h, sub, pathKey, callKey, visited);
                        if (subProps is not null)
                        {
                            foreach (var (k, v) in subProps)
                                merged[k] = v;
                        }
                    }

                    if (resolved["properties"] is JsonObject ownProps)
                    {
                        foreach (var (k, v) in ownProps)
                            merged[k] = v as JsonObject;
                    }

                    if (merged.Count > 0)
                        return merged;
                }

                var sType = resolved["type"] is JsonValue tv && tv.TryGetValue<string>(out var ts) ? ts : null;
                if ((sType is null || sType == "object") &&
                    resolved["properties"] is JsonObject props &&
                    props.Count > 0)
                {
                    var dict = new Dictionary<string, JsonObject?>(StringComparer.Ordinal);
                    foreach (var (k, v) in props)
                        dict[k] = v as JsonObject;
                    return dict;
                }

                foreach (var combinator in new[] { "oneOf", "anyOf" })
                {
                    if (resolved[combinator] is JsonArray branches)
                    {
                        foreach (var sub in branches.OfType<JsonObject>())
                        {
                            var found = ResolveObjectProperties(h, sub, pathKey, callKey, visited);
                            if (found is not null)
                                return found;
                        }
                    }
                }

                return null;
            }
            finally
            {
                if (!ReferenceEquals(resolved, schema))
                    visited.Remove(resolved);
            }
        }
        finally
        {
            visited.Remove(schema);
        }
    }

    private static (string Kind, Dictionary<string, JsonObject?> Properties)? ResolveStructuredProperty(
        CatalogSchemaHelper h,
        JsonObject? schema,
        string pathKey,
        string callKey,
        HashSet<JsonObject>? visited = null)
    {
        if (schema is null)
            return null;
        visited ??= new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        if (visited.Contains(schema) || IsProtocolWireEnvelope(schema, pathKey, callKey))
            return null;

        var resolved = schema["$ref"] is not null && !ReferenceEquals(h.ResolveRef(schema), schema)
            ? h.ResolveRef(schema)
            : schema;
        if (!ReferenceEquals(resolved, schema) &&
            (visited.Contains(resolved) || IsProtocolWireEnvelope(resolved, pathKey, callKey)))
        {
            return null;
        }

        if (resolved["allOf"] is JsonArray)
        {
            var mergedProps = ResolveObjectProperties(h, resolved, pathKey, callKey, visited);
            if (mergedProps is { Count: > 0 })
                return ("object", mergedProps);
        }

        visited.Add(schema);
        if (!ReferenceEquals(resolved, schema))
            visited.Add(resolved);
        try
        {
            var sType = resolved["type"] is JsonValue tv && tv.TryGetValue<string>(out var ts) ? ts : null;
            if ((sType is null || sType == "object") &&
                resolved["properties"] is JsonObject props &&
                props.Count > 0)
            {
                var dict = new Dictionary<string, JsonObject?>(StringComparer.Ordinal);
                foreach (var (k, v) in props)
                    dict[k] = v as JsonObject;
                return ("object", dict);
            }

            if (sType == "array" && resolved["items"] is JsonObject itemsSchema)
            {
                var itemProps = ResolveObjectProperties(h, itemsSchema, pathKey, callKey, visited);
                if (itemProps is { Count: > 0 })
                    return ("array", itemProps);
            }

            foreach (var combinator in new[] { "oneOf", "anyOf", "allOf" })
            {
                if (resolved[combinator] is JsonArray branches)
                {
                    foreach (var sub in branches.OfType<JsonObject>())
                    {
                        var found = ResolveStructuredProperty(h, sub, pathKey, callKey, visited);
                        if (found is not null)
                            return found;
                    }
                }
            }

            return null;
        }
        finally
        {
            if (!ReferenceEquals(resolved, schema))
                visited.Remove(resolved);
            visited.Remove(schema);
        }
    }

    private static List<string> FormatSubKeyLines(Dictionary<string, JsonObject?> props)
    {
        var subKeys = new List<string>();
        foreach (var (subK, subObj) in props)
        {
            var desc = TryGetString(subObj?["description"]) ?? "";
            var enumVals = GetSchemaEnum(subObj);
            var enumSuffix = enumVals is { Count: > 0 }
                ? $" ({string.Join(" | ", enumVals.Select(v => $"'{v}'"))})"
                : "";
            var descSuffix = !string.IsNullOrEmpty(desc) ? $" - {desc}" : "";
            subKeys.Add($"    * {subK}{enumSuffix}{descSuffix}");
        }

        return subKeys;
    }

    private static string? ExampleRootComponent(IReadOnlyList<A2uiCatalog> catalogs)
    {
        foreach (var catalog in catalogs)
        {
            foreach (var name in catalog.Components.Keys)
            {
                if (catalog.ComponentRefMap.TryGetValue(name, out var spec) && spec.SingleRefs.Count > 0)
                    return name;
            }
        }
        foreach (var catalog in catalogs)
        {
            foreach (var name in catalog.Components.Keys)
                return name;
        }
        return null;
    }

    private static string MultiCatalogRules(IReadOnlyDictionary<string, CatalogSchemaHelper> helpers)
    {
        var catalogIds = helpers.Keys.ToList();
        var exampleId = catalogIds[^1];
        var listing = string.Join("\n", catalogIds.Select(id => $"- `{id}`"));
        var rules = new List<string>
        {
            "## Multiple Catalogs",
            "",
            "Several component catalogs are active. Each is identified by its catalog ID, and the signatures below are grouped by catalog:",
            listing,
            "",
            "16. A surface has no catalog of its own: do not name a catalog on a `surface` line. Each component and function call, including checks, actions, nested function calls and inline child components, is found by its name in whichever catalog defines it.",
            "",
            "17. When several catalogs define the same component or function name, you MUST say which one you mean: add a `catalogId` keyword argument to the component or function call, or a `{catalogId: ...}` argument to a check. Do not add `catalogId` to any other name:",
            $"    widget = ComponentName(..., catalogId=\"{exampleId}\")",
            $"    action = functionName(..., catalogId=\"{exampleId}\")",
            $"    ?checkName(..., {{catalogId: \"{exampleId}\"}})"
        };

        var shared = new List<string>();
        foreach (var (kind, label) in new[] { ("component", "Component"), ("function", "Function") })
        {
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var helper in helpers.Values)
            {
                var keys = kind == "component" ? helper.Components.Keys : helper.Functions.Keys;
                foreach (var n in keys)
                    names.Add(n);
            }

            foreach (var name in names)
            {
                var defining = CatalogHelpers.CatalogsDefining(helpers, kind, name);
                if (defining.Count > 1)
                {
                    var ids = string.Join(", ", defining.Select(id => $"`{id}`"));
                    shared.Add($"- {label} `{name}`: {ids}");
                }
            }
        }

        if (shared.Count > 0)
        {
            rules.Add("");
            rules.Add("These names are defined in several catalogs and need a `catalogId`:");
            rules.AddRange(shared);
        }

        return string.Join("\n", rules);
    }

    private static string RendererCallRule(IReadOnlyList<string> callableFns)
    {
        var formatted = string.Join(", ", callableFns.Select(n => $"`{n}`"));
        return
            "To have the renderer run a function right away, output the call as a standalone command (no variable assignment):\n" +
            $"{callableFns[0]}(...)\n" +
            $"Only these functions can be called this way: {formatted}.";
    }

    private static string StripRulePrefix(string rule)
    {
        var match = Regex.Match(rule, @"^(\d+\. )");
        if (!match.Success)
            return rule;
        int prefixLen = match.Groups[1].Value.Length;
        return Regex.Replace(rule[prefixLen..], $@"\n {{{prefixLen}}}", "\n");
    }

    private static string RenumberRules(string text)
    {
        int ruleIndex = 0;
        return Regex.Replace(
            text,
            @"(?<=\n\n)(\d+\. )([^\n]*(?:\n(?!\n)[^\n]*)*)",
            match =>
            {
                ruleIndex++;
                var oldPrefix = match.Groups[1].Value;
                var body = match.Groups[2].Value;
                var newPrefix = $"{ruleIndex}. ";
                if (oldPrefix.Length != newPrefix.Length)
                {
                    body = Regex.Replace(
                        body,
                        $@"\n {{{oldPrefix.Length}}}",
                        "\n" + new string(' ', newPrefix.Length));
                }
                return $"{newPrefix}{body}";
            });
    }

    private static string FilterExpressRules(
        IReadOnlyList<string>? allowedMessages,
        IReadOnlyList<string> callableFns,
        string rulesSource)
    {
        rulesSource = rulesSource.Replace("\r\n", "\n");
        bool creates, components, data, delete, callRenderer;
        if (allowedMessages is null)
        {
            creates = components = data = delete = callRenderer = true;
        }
        else
        {
            var allowed = new HashSet<string>(allowedMessages, StringComparer.Ordinal);
            creates = allowed.Contains("createSurface") || allowed.Contains("CreateSurfaceMessage");
            components = creates || allowed.Contains("updateComponents") || allowed.Contains("UpdateComponentsMessage");
            data = allowed.Contains("updateDataModel") || allowed.Contains("UpdateDataModelMessage");
            delete = allowed.Contains("deleteSurface") || allowed.Contains("DeleteSurfaceMessage");
            callRenderer = allowed.Contains("callRendererFunction") || allowed.Contains("CallRendererFunctionMessage");
        }

        const string separator = "## Grammar Rules\n\n";
        int sepIdx = rulesSource.IndexOf(separator, StringComparison.Ordinal);
        var contract = sepIdx >= 0 ? rulesSource[..sepIdx] : "";
        var rulesBlock = sepIdx >= 0 ? rulesSource[(sepIdx + separator.Length)..].Trim() : rulesSource.Trim();

        var rawRules = Regex.Split(rulesBlock, @"\n\n(?=\d+\. )");
        var ruleBodies = rawRules.Select(StripRulePrefix).ToList();

        var selected = new List<string>();
        if (components)
            selected.Add(ruleBodies[0]);
        if (creates)
            selected.Add(ruleBodies[1]);
        selected.AddRange(ruleBodies.GetRange(2, 4));
        if (components)
            selected.AddRange(ruleBodies.GetRange(6, 3));
        if (data)
            selected.Add(ruleBodies[9]);
        if (components)
            selected.Add(ruleBodies[10]);
        if (delete)
            selected.Add(ruleBodies[11]);
        if (callRenderer && callableFns.Count > 0)
            selected.Add(RendererCallRule(callableFns));
        if (components)
            selected.AddRange(ruleBodies.GetRange(12, 2));
        if (components || data)
        {
            var surfaceRule = ruleBodies[14];
            if (!creates)
            {
                var lines = surfaceRule.Split('\n');
                surfaceRule = string.Join("\n", lines[..^1]);
            }
            selected.Add(surfaceRule);
        }

        var output = new List<string> { $"{contract}## Grammar Rules" };
        for (int i = 0; i < selected.Count; i++)
        {
            var prefix = $"{i + 1}. ";
            var indented = Regex.Replace(selected[i], @"\n(?!\n)", "\n" + new string(' ', prefix.Length));
            output.Add($"{prefix}{indented}");
        }
        return string.Join("\n\n", output);
    }
}
