using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.InferenceFormats.Shared;
using A2ui.AgentSdk.Parser;
using A2ui.AgentSdk.Prompt;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats.Express;

public static partial class ExpressBlocks
{
    public const string OpenTag = "<a2ui>";
    public const string CloseTag = "</a2ui>";

    public static readonly Regex OpenTagRegex = new(@"<a2ui(?:\s[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    public static readonly Regex CloseTagRegex = new(@"</a2ui\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    public static readonly Regex OpenTagStartRegex = new(@"<a2ui\s[^>]*\z", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CloseTagStartRegex = new(@"</a2ui\s*\z", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [GeneratedRegex(@"^\s*(?:```[a-zA-Z0-9_-]*[ \t]*\r?\n|`+\s*)", RegexOptions.Compiled)]
    private static partial Regex LeadingFenceRegex();

    [GeneratedRegex(@"(?:\r?\n?[ \t]*```[a-zA-Z0-9_-]*|`+)\s*\z", RegexOptions.Compiled)]
    private static partial Regex TrailingFenceRegex();

    public static string? CleanExpressPayload(string text, int? end = null)
    {
        var slice = end.HasValue ? text[..end.Value] : text;
        var stripped = slice.TrimStart();
        if (stripped.Length > 0 && stripped.Length <= 3 && "```".StartsWith(stripped, StringComparison.Ordinal))
            return null;
        if (stripped.StartsWith("```", StringComparison.Ordinal) && !stripped.Contains('\n'))
            return null;
        var cleaned = LeadingFenceRegex().Replace(slice, "", 1);
        cleaned = TrailingFenceRegex().Replace(cleaned, "", 1);
        return cleaned;
    }

    public static int PossibleOpenTagStart(string text)
    {
        var idx = text.IndexOf('<');
        while (idx >= 0)
        {
            if (IsTagPrefix(text, idx, OpenTag) || OpenTagStartRegex.IsMatch(text[idx..]))
                return idx;
            idx = text.IndexOf('<', idx + 1);
        }
        return text.Length;
    }

    internal static bool IsTagPrefix(string text, int idx, string tag)
    {
        var rem = text.Length - idx;
        return rem < tag.Length && tag.StartsWith(text[idx..], StringComparison.OrdinalIgnoreCase);
    }

    internal static (int? CloseStart, int ReadableEnd, int ResumePos) ScanExpressBlockFrom(string content, int start = 0)
    {
        var i = start;
        var n = content.Length;
        while (i < n)
        {
            var (nextI, completed) = SkipBlockLiteralOrComment(content, i, n);
            if (nextI > i)
            {
                if (!completed)
                    return (null, n, i);
                i = nextI;
                continue;
            }

            if (content[i] == '<')
            {
                var hit = CheckCloseTagAt(content, i);
                if (hit is not null)
                    return (hit.Value.CloseStart, hit.Value.ReadableEnd, i);
            }
            i++;
        }

        var resumePos = n > 0 && content[n - 1] is 'r' or 'R' or '/' or '-' ? n - 1 : n;
        return (null, n, resumePos);
    }

    private static (int NextI, bool Completed) SkipBlockLiteralOrComment(string content, int i, int n)
    {
        if (content[i] is 'r' or 'R' &&
            i + 1 < n &&
            content[i + 1] == '"' &&
            (i == 0 || (!char.IsLetterOrDigit(content[i - 1]) && content[i - 1] != '_')))
        {
            var end = SkipStringLiteral(content, i + 1, n, raw: true);
            return end.HasValue ? (end.Value, true) : (n, false);
        }

        if (content[i] == '"')
        {
            var end = SkipStringLiteral(content, i, n, raw: false);
            return end.HasValue ? (end.Value, true) : (n, false);
        }

        if (i + 2 <= n && string.Compare(content, i, "/*", 0, 2, StringComparison.Ordinal) == 0)
        {
            var endComment = content.IndexOf("*/", i + 2, StringComparison.Ordinal);
            return endComment >= 0 ? (endComment + 2, true) : (n, false);
        }

        if (content[i] == '#' ||
            (i + 2 <= n && (string.Compare(content, i, "//", 0, 2, StringComparison.Ordinal) == 0 ||
                            string.Compare(content, i, "--", 0, 2, StringComparison.Ordinal) == 0)))
        {
            var j = i + (content[i] == '#' ? 1 : 2);
            while (j < n && content[j] is not ('\n' or '\r'))
            {
                if (content[j] == '<' && CheckCloseTagAt(content, j) is not null)
                    return (j, true);
                j++;
            }
            return j < n ? (j + 1, true) : (n, false);
        }

        return (i, true);
    }

    private static (int? CloseStart, int ReadableEnd)? CheckCloseTagAt(string content, int i)
    {
        var tail = content[i..];
        var m = CloseTagRegex.Match(tail);
        if (m.Success && m.Index == 0)
            return (i, i);
        if (IsTagPrefix(content, i, CloseTag) || CloseTagStartRegex.IsMatch(tail))
            return (null, i);
        return null;
    }

    private static int? SkipStringLiteral(string content, int start, int n, bool raw)
    {
        var quote = content[start];
        var triple = start + 3 <= n && content[start] == quote && content[start + 1] == quote && content[start + 2] == quote;
        var delim = triple ? new string(quote, 3) : quote.ToString();
        var i = start + delim.Length;

        while (i < n)
        {
            if (!raw && content[i] == '\\')
            {
                if (i + 1 >= n)
                    return null;
                i += 2;
                continue;
            }
            if (i + delim.Length <= n && string.Compare(content, i, delim, 0, delim.Length, StringComparison.Ordinal) == 0)
            {
                var end = i + delim.Length;
                if (!triple && end == n && end - start == 2)
                    return null;
                return end;
            }
            i++;
        }

        return null;
    }
}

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

    public ExpressPromptGenerator(
        IEnumerable<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions,
        ExpressDecompiler? decompiler = null)
        : this(catalogs, examples: null, allowedMessages: null, version: null, agentConnectedFunctions: agentConnectedFunctions, decompiler: decompiler)
    {
    }

    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    public IReadOnlyDictionary<string, CatalogSchemaHelper> Helpers => _helpers;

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

    public string Decompile(IEnumerable<JsonObject> a2uiPayload) =>
        _decompiler.Decompile(a2uiPayload, includeTags: false);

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
        var catalogInstructions = h?.Catalog["instructions"]?.GetValue<string>() ?? "";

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
                bool isComponentId = pSchema?["$ref"]?.GetValue<string>() is { } refStr &&
                                     refStr.Contains("ComponentId", StringComparison.Ordinal);

                if (isComponentId)
                    argLabel += " (component ID)";
                else if (!SchemaAllowsDatabinding(pSchema))
                    argLabel += " (static)";

                orderedArgs.Add(argLabel);

                var pDesc = pSchema?["description"]?.GetValue<string>();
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

                if (pSchema is not null)
                {
                    if (UnwrapObjectProperties(h, pSchema, out var objReqs) is { } objProps)
                    {
                        var subKeys = FormatMapKeys(objProps, objReqs);
                        if (propDetails.Count > 0 && propDetails[^1].StartsWith($"  - {p}:", StringComparison.Ordinal))
                            propDetails[^1] += "\n    Map keys:\n" + string.Join("\n", subKeys);
                        else
                            propDetails.Add($"  - {p}: Map with keys:\n" + string.Join("\n", subKeys));
                    }
                    else if (UnwrapArrayOfObjectProperties(h, pSchema, out var itemReqs) is { } itemProps)
                    {
                        var subKeys = FormatMapKeys(itemProps, itemReqs);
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
                var pDesc = pSchema?["description"]?.GetValue<string>();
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

    private static bool SchemaAllowsDatabinding(JsonObject? propSchema)
    {
        if (propSchema is null)
            return false;
        if (propSchema["$ref"]?.GetValue<string>() is { } refStr)
        {
            if (refStr.Contains("DataBinding", StringComparison.Ordinal) ||
                refStr.Contains("Dynamic", StringComparison.Ordinal) ||
                refStr.Contains("ChildList", StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (var key in new[] { "oneOf", "anyOf", "allOf" })
        {
            if (propSchema[key] is JsonArray arr)
            {
                foreach (var sub in arr.OfType<JsonObject>())
                {
                    if (SchemaAllowsDatabinding(sub))
                        return true;
                }
            }
        }
        return false;
    }

    private static List<string>? GetSchemaEnum(JsonObject? propSchema)
    {
        if (propSchema is null)
            return null;
        if (propSchema["enum"] is JsonArray enumArr)
            return enumArr.Select(x => x?.ToString() ?? "").ToList();

        foreach (var key in new[] { "oneOf", "anyOf" })
        {
            if (propSchema[key] is JsonArray arr)
            {
                foreach (var sub in arr.OfType<JsonObject>())
                {
                    var enumVal = GetSchemaEnum(sub);
                    if (enumVal is not null && enumVal.Count > 0)
                        return enumVal;
                }
            }
        }
        return null;
    }

    private static bool IsDynamicBindingBranch(JsonObject branch)
    {
        if (branch["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var refStr) &&
            refStr.Contains("common_types.json", StringComparison.Ordinal))
        {
            return true;
        }

        if (branch["properties"] is JsonObject props &&
            (props.ContainsKey("@path") || props.ContainsKey("@call")))
        {
            return true;
        }

        return false;
    }

    private static JsonObject? UnwrapSingleDynamicUnion(JsonObject schema)
    {
        foreach (var combinator in new[] { "anyOf", "oneOf" })
        {
            if (schema[combinator] is JsonArray branches)
            {
                var concrete = branches
                    .OfType<JsonObject>()
                    .Where(b => !IsDynamicBindingBranch(b))
                    .ToList();
                if (concrete.Count == 1)
                    return concrete[0];
            }
        }

        return null;
    }

    private static JsonObject? UnwrapObjectProperties(
        CatalogSchemaHelper h,
        JsonObject? schema,
        out HashSet<string> requiredKeys,
        int depth = 0)
    {
        requiredKeys = new HashSet<string>(StringComparer.Ordinal);
        if (schema is null || depth > 5)
            return null;

        if (IsDynamicBindingBranch(schema))
            return null;

        var resolved = schema["$ref"] is not null ? h.ResolveRef(schema) : schema;
        if (resolved["type"] is JsonValue typeVal &&
            typeVal.TryGetValue<string>(out var typeStr) &&
            typeStr == "object" &&
            resolved["properties"] is JsonObject objProps &&
            !objProps.ContainsKey("@path") &&
            !objProps.ContainsKey("@call"))
        {
            if (resolved["required"] is JsonArray reqArr)
            {
                foreach (var item in reqArr)
                {
                    if (item is JsonValue tv && tv.TryGetValue<string>(out var reqName))
                        requiredKeys.Add(reqName);
                }
            }

            return objProps;
        }

        if (UnwrapSingleDynamicUnion(resolved) is { } singleBranch)
            return UnwrapObjectProperties(h, singleBranch, out requiredKeys, depth + 1);

        return null;
    }

    private static JsonObject? UnwrapArrayOfObjectProperties(
        CatalogSchemaHelper h,
        JsonObject? schema,
        out HashSet<string> requiredKeys,
        int depth = 0)
    {
        requiredKeys = new HashSet<string>(StringComparer.Ordinal);
        if (schema is null || depth > 5)
            return null;

        if (IsDynamicBindingBranch(schema))
            return null;

        var resolved = schema["$ref"] is not null ? h.ResolveRef(schema) : schema;
        if (resolved["type"] is JsonValue typeVal &&
            typeVal.TryGetValue<string>(out var typeStr) &&
            typeStr == "array" &&
            resolved["items"] is JsonObject itemsSchema)
        {
            return UnwrapObjectProperties(h, itemsSchema, out requiredKeys, depth + 1);
        }

        if (UnwrapSingleDynamicUnion(resolved) is { } singleBranch)
            return UnwrapArrayOfObjectProperties(h, singleBranch, out requiredKeys, depth + 1);

        return null;
    }

    private static List<string> FormatMapKeys(JsonObject props, HashSet<string> requiredKeys)
    {
        var subKeys = new List<string>();
        foreach (var (subK, subV) in props)
        {
            var subObj = subV as JsonObject;
            var opt = requiredKeys.Count > 0 && !requiredKeys.Contains(subK) ? "?" : "";
            var desc = subObj?["description"]?.GetValue<string>() ?? "";
            var enumVals = GetSchemaEnum(subObj);
            var enumSuffix = enumVals is { Count: > 0 }
                ? $" ({string.Join(" | ", enumVals.Select(v => $"'{v}'"))})"
                : "";
            var descSuffix = !string.IsNullOrEmpty(desc) ? $" - {desc}" : "";
            subKeys.Add($"    * {subK}{opt}{enumSuffix}{descSuffix}");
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

public sealed class ExpressParser : FormatParser
{
    public static readonly IReadOnlySet<string> DefaultProgressiveKeys =
        new HashSet<string>(StringComparer.Ordinal) { "text" };

    private static readonly BlockTokenizerOptions TokenizerOptions = new()
    {
        OpenTagPattern = ExpressBlocks.OpenTagRegex,
        CloseTagPattern = ExpressBlocks.CloseTagRegex,
        PayloadStartPattern = ResponseBlockTokenizer.ExpressPayloadStartRegex,
        StringDelimiters = new HashSet<char> { '"' },
        SupportRawStringPrefix = true,
        SingleLineComments = ["#", "//", "--"],
        BlockComments = [("/*", "*/")],
        StripAdjacentBackticksAroundTags = false,
    };

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    public string SurfaceId { get; }
    public string? Version { get; }
    public IReadOnlySet<string> ProgressiveKeys { get; }
    public ExpressCompiler Compiler { get; }

    public ExpressParser(
        IEnumerable<A2uiCatalog> catalogs,
        ExpressCompiler? compiler = null,
        string surfaceId = "main",
        string? version = null,
        IEnumerable<string>? progressiveKeys = null)
    {
        _catalogs = CatalogHelpers.CheckMixedCatalogs(catalogs);
        SurfaceId = surfaceId;
        Version = version;
        ProgressiveKeys = progressiveKeys is not null
            ? new HashSet<string>(progressiveKeys, StringComparer.Ordinal)
            : DefaultProgressiveKeys;
        Compiler = compiler ?? new ExpressCompiler(_catalogs, version);
    }

    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    public override bool SupportsStreaming => true;

    public override bool HasA2ui(string content) =>
        HasFormatContent(content, complete: true);

    public override bool HasFormatContent(string content, bool complete = false)
    {
        foreach (var part in Unwrap(content))
        {
            if (part.Part is RawA2uiPart && (!complete || part.IsFinal))
                return true;
        }
        return false;
    }

    public override IReadOnlyList<RawResponsePart> Unwrap(string content) =>
        ResponseBlockTokenizer.Tokenize(content, TokenizerOptions);

    public override string Wrap(IEnumerable<RawResponsePart> blocks)
    {
        var pieces = new List<string>();
        foreach (var block in blocks)
        {
            if (block.Part is TextPart tp)
            {
                pieces.Add(tp.Text);
            }
            else if (block.Part is RawA2uiPart rp)
            {
                pieces.Add($"{ExpressBlocks.OpenTag}\n{rp.A2uiRaw}\n{ExpressBlocks.CloseTag}");
            }
        }
        return string.Join("\n", pieces);
    }

    public override List<JsonObject> Compile(string formatContent, bool isFinal = true)
    {
        try
        {
            return Compiler.Compile(formatContent, defaultSurfaceId: SurfaceId, version: Version, isFinal: isFinal);
        }
        catch (Exception ex) when (ex is not A2uiError)
        {
            throw WrapCompilationError(ex, formatContent);
        }
    }

    public override string Decompile(IEnumerable<JsonObject> payload) =>
        new ExpressDecompiler(_catalogs, Version).Decompile(payload, includeTags: false);

    public string WrapDecompiledBlocks(IEnumerable<string> blocks) =>
        $"{ExpressBlocks.OpenTag}\n{string.Join("\n", blocks)}\n{ExpressBlocks.CloseTag}";

    public override IReadOnlyList<ResponsePart> Extract(string content)
    {
        var result = new List<ResponsePart>();
        foreach (var raw in Unwrap(content))
        {
            if (raw.Part is TextPart tp)
            {
                result.Add(tp);
            }
            else if (raw.Part is RawA2uiPart rp)
            {
                if (!raw.IsFinal)
                {
                    throw new A2uiCompilationParseError(
                        $"Unclosed A2UI block: missing closing tag '{ExpressBlocks.CloseTag}'.",
                        rawContent: rp.A2uiRaw);
                }
                var compiled = Compile(rp.A2uiRaw, isFinal: true);
                result.Add(new RawA2uiPart(MessageHelpers.ToMessageDicts(compiled)));
            }
        }
        return result;
    }

    public override IReadOnlyList<ResponsePart> Parse(string content, RendererState? state = null) =>
        ParseResponse(content, wrapped: true, state: state);

    public override IReadOnlyList<ResponsePart> ParseResponse(
        string content,
        bool wrapped = true,
        RendererState? state = null) =>
        ParseResponseWithUnwrap(content, wrapped, state);

    public override ResponseStream OpenStream(
        bool wrapped = true,
        RendererState? state = null,
        string afterRejectedBlock = "end") =>
        new ExpressResponseStream(
            _catalogs,
            state: state,
            parser: this,
            wrapped: wrapped,
            afterRejectedBlock: afterRejectedBlock,
            progressiveKeys: ProgressiveKeys);

    internal static A2uiError WrapCompilationError(Exception ex, string payload)
    {
        if (ex is A2uiError a2uiErr)
            return a2uiErr;
        if (ex is ExpressParseError pe)
            return new A2uiCompilationParseError(
                pe.Message,
                rawContent: payload,
                line: pe.Line,
                column: pe.Column,
                helpMessage: "Please correct the syntax error in your Express DSL.",
                innerException: pe);
        if (ex is ExpressValidationError ve)
            return new A2uiCompilationValidationError(
                ve.Message,
                rawContent: payload,
                helpMessage: "Please correct the syntax error in your Express DSL.",
                innerException: ve);
        return new A2uiCompilationError(
            $"Failed to compile A2UI block: {ex.Message}",
            rawContent: payload,
            innerException: ex);
    }
}

public sealed partial class ExpressResponseStream : ResponseStream
{
    [GeneratedRegex(@"(?:\s*```[a-zA-Z0-9_-]*[ \t]*(?:\r?\n[ \t]*)?|(?:^|(?<=\s))`{1,2})\z", RegexOptions.Compiled)]
    private static partial Regex OuterTrailingFenceRegex();

    [GeneratedRegex(@"(?:```[a-zA-Z0-9_-]*[ \t]*(?:\r?\n[ \t]*)?|`+)\z", RegexOptions.Compiled)]
    private static partial Regex OuterTrailingFencePrefixRegex();

    [GeneratedRegex(@"(?:^|(?<=\s))`{1,2}\z", RegexOptions.Compiled)]
    private static partial Regex OuterInlineOpenBacktickRegex();

    [GeneratedRegex(@"^\s*```[a-zA-Z0-9_-]*[ \t]*(?:\r?\n|\z)", RegexOptions.Compiled)]
    private static partial Regex OuterLeadingFenceRegex();

    [GeneratedRegex(@"^\s*(?:`{0,2}|```[a-zA-Z0-9_-]*[ \t]*\r?)\z", RegexOptions.Compiled)]
    private static partial Regex OuterLeadingFencePrefixRegex();

    [GeneratedRegex(@"^(?:\s*```[a-zA-Z0-9_-]*[ \t]*(?:\r?\n|\z)|`+)", RegexOptions.Compiled)]
    private static partial Regex OuterLeadingFenceInlineRegex();

    [GeneratedRegex(@"^(?:`+|\s*`{0,2}|\s*```[a-zA-Z0-9_-]*[ \t]*\r?)\z", RegexOptions.Compiled)]
    private static partial Regex OuterLeadingFenceInlinePrefixRegex();

    [GeneratedRegex(@"\s*```[a-zA-Z0-9_-]*[ \t]*\r?\n?\z", RegexOptions.Compiled)]
    private static partial Regex TrailingFenceCloseRegex();

    [GeneratedRegex(@"[a-zA-Z_][a-zA-Z0-9_]*", RegexOptions.Compiled)]
    private static partial Regex IdentRegex();

    [GeneratedRegex(@"^\s*\$(?<path>[a-zA-Z0-9_/]*)\s*=(?!=)", RegexOptions.Compiled)]
    private static partial Regex DataAssignRegex();

    private sealed class ScanCursor
    {
        public int Depth { get; set; }
        public bool HasToken { get; set; }
        public bool SawEquals { get; set; }
        public bool HasRhs { get; set; }
        public bool RhsClosed { get; set; }
        public int LastComplete { get; set; }

        public void ResetStatement(int pos)
        {
            HasToken = false;
            SawEquals = false;
            HasRhs = false;
            RhsClosed = false;
            LastComplete = pos;
        }
    }

    private sealed class OpenCallFrame(string name)
    {
        public string Name { get; } = name;
        public int ArgIndex { get; set; }
        public string? KwargName { get; set; }
        public string? LastIdent { get; set; }
    }

    private sealed class FragmentScanState
    {
        public List<char> Brackets { get; } = [];
        public List<OpenCallFrame> Calls { get; } = [];
        public string? LastIdent { get; set; }
    }

    private readonly ExpressParser _parser;
    private readonly ExpressCompiler _compiler;
    private readonly RendererState _state;
    private readonly bool _wrapped;
    private readonly bool _continues;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly TextRun _text = new();

    private bool _closed;
    private string _held = "";
    private bool _afterBlock;
    private bool _wrappedInInlineBackticks;
    private bool _inBlock;
    private bool _rejected;
    private string _block = "";
    private int _scanPos;
    private string _lastCompiledPrefix = "";
    private Dictionary<string, bool> _touched = new(StringComparer.Ordinal);
    private HashSet<string> _initialSurfaces;
    private ExpressStreamSession _session;

    public ExpressResponseStream(
        IEnumerable<A2uiCatalog> catalogs,
        RendererState? state = null,
        ExpressParser? parser = null,
        bool wrapped = true,
        string afterRejectedBlock = "end",
        IEnumerable<string>? progressiveKeys = null)
    {
        var checkedCatalogs = CatalogHelpers.CheckMixedCatalogs(catalogs);
        _parser = parser ?? new ExpressParser(checkedCatalogs);
        _compiler = new ExpressCompiler(_parser.Catalogs, _parser.Version);
        _state = state ?? new RendererState(checkedCatalogs);
        _wrapped = wrapped;
        _continues = afterRejectedBlock == "continue";
        _progressiveKeys = progressiveKeys is not null
            ? new HashSet<string>(progressiveKeys, StringComparer.Ordinal)
            : _parser.ProgressiveKeys;
        _inBlock = !wrapped;
        _initialSurfaces = _state.Surfaces.Keys.ToHashSet(StringComparer.Ordinal);
        _session = NewSession();
    }

    public override RendererState? State => _state;
    public override bool IsInBlock => !_closed && _inBlock;

    private ExpressStreamSession NewSession() =>
        _compiler.StartStream(_parser.SurfaceId, _parser.Version);

    private void ResetBlock()
    {
        _block = "";
        _scanPos = 0;
        _rejected = false;
        _lastCompiledPrefix = "";
        _touched.Clear();
        _initialSurfaces = _state.Surfaces.Keys.ToHashSet(StringComparer.Ordinal);
        _session = NewSession();
    }

    public override IReadOnlyList<StreamPart> Append(string chunk)
    {
        if (_closed)
            throw new InvalidOperationException("The response stream is closed.");

        var parts = new List<StreamPart>();
        try
        {
            FeedCore(chunk, parts);
        }
        catch (Exception ex)
        {
            Fail(ex, parts);
            throw;
        }
        return parts;
    }

    public override IReadOnlyList<StreamPart> FinalizeStream()
    {
        if (_closed)
            return [];
        _closed = true;

        var parts = new List<StreamPart>();
        try
        {
            if (!_wrapped)
            {
                if (!_rejected)
                    ReadBlock(parts, () => FinishBlock(parts, _block.Length));
                return parts;
            }
            if (_inBlock)
            {
                if (!_rejected)
                    ReadBlock(parts, RaiseUnclosed);
                _state.MarkChecked(_touched.Keys);
                return parts;
            }
        }
        catch (Exception ex)
        {
            Fail(ex, parts);
            throw;
        }

        if (_held.Length > 0)
        {
            var rest = _held;
            _held = "";
            if (_afterBlock)
            {
                var leadingRe = _wrappedInInlineBackticks
                    ? OuterLeadingFenceInlineRegex()
                    : OuterLeadingFenceRegex();
                rest = leadingRe.Replace(rest, "", 1);
                _wrappedInInlineBackticks = false;
            }
            _text.Emit(parts, TrailingFenceCloseRegex().Replace(rest, "", 1));
        }
        return parts;
    }

    private static void RaiseUnclosed() =>
        throw new A2uiParseError(
            $"The response ended inside an {ExpressBlocks.OpenTag} block, before its {ExpressBlocks.CloseTag} tag.");

    private void Fail(Exception error, List<StreamPart> parts)
    {
        _closed = true;
        _state.MarkChecked(_touched.Keys);
        if (error is A2uiError a2uiErr)
        {
            a2uiErr.PartialResults = parts.Where(p => p is not ErrorPart).Cast<object>().ToList();
        }
    }

    private void ReadBlock(List<StreamPart> parts, Action step)
    {
        try
        {
            step();
        }
        catch (A2uiError err)
        {
            if (!_continues)
                throw;
            parts.Add(new ErrorPart(err));
            _state.MarkChecked(_touched.Keys);
            _rejected = true;
        }
    }

    private void FeedCore(string chunk, List<StreamPart> parts)
    {
        if (!_wrapped)
        {
            _block += chunk;
            if (!_rejected)
                ReadBlock(parts, () => EmitReady(parts, _block.Length));
            return;
        }

        var input = _held + chunk;
        _held = "";
        while (input.Length > 0)
        {
            if (_inBlock)
            {
                input = ConsumeBlockText(parts, input);
                continue;
            }
            if (_afterBlock)
            {
                var prefixRe = _wrappedInInlineBackticks
                    ? OuterLeadingFenceInlinePrefixRegex()
                    : OuterLeadingFencePrefixRegex();
                if (prefixRe.IsMatch(input))
                {
                    _held = input;
                    return;
                }
                _afterBlock = false;
                var leadingRe = _wrappedInInlineBackticks
                    ? OuterLeadingFenceInlineRegex()
                    : OuterLeadingFenceRegex();
                _wrappedInInlineBackticks = false;
                input = leadingRe.Replace(input, "", 1);
                continue;
            }
            input = ConsumeOutsideText(parts, input);
        }
    }

    private string ConsumeBlockText(List<StreamPart> parts, string input)
    {
        _block += input;
        var (closeStart, readableEnd, scanPos) = ExpressBlocks.ScanExpressBlockFrom(_block, _scanPos);
        _scanPos = scanPos;
        if (!closeStart.HasValue)
        {
            if (!_rejected)
                ReadBlock(parts, () => EmitReady(parts, readableEnd));
            return "";
        }

        var closeMatch = ExpressBlocks.CloseTagRegex.Match(_block, closeStart.Value);
        var remaining = _block[(closeMatch.Index + closeMatch.Length)..];
        if (!_rejected)
            ReadBlock(parts, () => FinishBlock(parts, closeStart.Value));
        _inBlock = false;
        _afterBlock = true;
        ResetBlock();
        return remaining;
    }

    private string ConsumeOutsideText(List<StreamPart> parts, string input)
    {
        var openMatch = ExpressBlocks.OpenTagRegex.Match(input);
        if (openMatch.Success)
        {
            var beforeOpen = input[..openMatch.Index];
            _wrappedInInlineBackticks = OuterInlineOpenBacktickRegex().IsMatch(beforeOpen);
            var textBefore = OuterTrailingFenceRegex().Replace(beforeOpen, "", 1);
            _text.Emit(parts, textBefore);
            _text.Reset();
            _inBlock = true;
            ResetBlock();
            return input[(openMatch.Index + openMatch.Length)..];
        }

        var tagStart = ExpressBlocks.PossibleOpenTagStart(input);
        var hold = PossibleFenceStart(input[..tagStart]);
        _text.Emit(parts, input[..hold]);
        _held = input[hold..];
        return "";
    }

    private static int PossibleFenceStart(string text)
    {
        var m = OuterTrailingFencePrefixRegex().Match(text);
        return m.Success ? m.Index : text.Length;
    }

    private void EmitReady(List<StreamPart> parts, int end)
    {
        var payload = ExpressBlocks.CleanExpressPayload(_block, end);
        if (string.IsNullOrWhiteSpace(payload))
            return;

        string completePrefix;
        string trailingFragment;
        if ((_lastCompiledPrefix.EndsWith('\n') || _lastCompiledPrefix.EndsWith(';')) &&
            payload.StartsWith(_lastCompiledPrefix, StringComparison.Ordinal))
        {
            var (tailComplete, trailing) = SplitCompleteStatements(
                payload[_lastCompiledPrefix.Length..], isFinal: false);
            completePrefix = _lastCompiledPrefix + tailComplete;
            trailingFragment = trailing;
        }
        else
        {
            (completePrefix, trailingFragment) = SplitCompleteStatements(payload, isFinal: false);
        }

        var prefixMessages = new List<JsonObject>();
        if (!string.IsNullOrWhiteSpace(completePrefix) && completePrefix != _lastCompiledPrefix)
        {
            var snap = _session.Snapshot();
            var savedTouched = new Dictionary<string, bool>(_touched, StringComparer.Ordinal);
            try
            {
                _state.RunInTransaction(() =>
                {
                    prefixMessages = CompileStep(completePrefix, isFinal: false, cachePrefix: true);
                    if (prefixMessages.Count > 0)
                        Apply(prefixMessages);
                });
                _lastCompiledPrefix = completePrefix;
            }
            catch
            {
                _session.Restore(snap);
                _touched = savedTouched;
                throw;
            }
        }

        var healedMessages = TryCompileAndApplyHealed(completePrefix, trailingFragment);
        var readyMessages = MergeSameSurfaceUpdates([.. prefixMessages, .. healedMessages]);
        if (readyMessages.Count > 0)
            parts.Add(new A2uiPart(MessageHelpers.ToMessageModels(readyMessages)));
    }

    private List<JsonObject> TryCompileAndApplyHealed(string completePrefix, string trailingFragment)
    {
        var healed = HealProgressiveFragment(trailingFragment, _compiler.Helpers, _progressiveKeys);
        if (healed is null)
            return [];

        var combined = !string.IsNullOrWhiteSpace(completePrefix)
            ? $"{completePrefix}\n{healed}"
            : healed;
        var snap = _session.Snapshot();
        var savedTouched = new Dictionary<string, bool>(_touched, StringComparer.Ordinal);
        try
        {
            List<JsonObject> msgs = [];
            _state.RunInTransaction(() =>
            {
                msgs = CompileStep(combined, isFinal: false, cachePrefix: false);
                if (msgs.Count > 0)
                    Apply(msgs);
            });
            return msgs;
        }
        catch (A2uiError)
        {
            _session.Restore(snap);
            _touched = savedTouched;
            return [];
        }
    }

    private void FinishBlock(List<StreamPart> parts, int end)
    {
        var payload = ExpressBlocks.CleanExpressPayload(_block, end) ?? "";
        List<JsonObject> models = [];
        _state.RunInTransaction(() =>
        {
            if (!_session.HasEmitted && _initialSurfaces.Count == 0)
            {
                List<JsonObject> rawModels;
                try
                {
                    rawModels = _parser.Compile(payload, isFinal: true);
                }
                catch (A2uiError)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    throw ExpressParser.WrapCompilationError(ex, payload);
                }
                Apply(rawModels);
                models = MessageHelpers.ToMessageModels(rawModels);
            }
            else
            {
                var messages = CompileStep(payload, isFinal: true, cachePrefix: true);
                if (messages.Count > 0)
                    Apply(messages);
                models = MessageHelpers.ToMessageModels(messages);
            }
            _state.CheckTopology(_touched.Keys);
        });
        if (models.Count > 0)
            parts.Add(new A2uiPart(models));
    }

    private List<JsonObject> CompileStep(string source, bool isFinal, bool cachePrefix = true)
    {
        try
        {
            return _session.CompileStep(
                source,
                isFinal: isFinal,
                existingSurfaces: _initialSurfaces,
                cachePrefix: cachePrefix);
        }
        catch (Exception ex) when (ex is not A2uiError)
        {
            throw ExpressParser.WrapCompilationError(ex, source);
        }
    }

    private void Apply(List<JsonObject> messages)
    {
        foreach (var (surfaceId, compId) in _session.SupersededComponents)
            _state.DropProvisionalComponent(surfaceId, compId);
        _session.SupersededComponents = [];
        foreach (var sid in _state.Apply(messages))
            _touched[sid] = true;
    }

    internal static (string CompletePrefix, string TrailingFragment) SplitCompleteStatements(
        string source,
        bool isFinal = false)
    {
        if (isFinal)
            return (source, "");

        var cur = new ScanCursor();
        var i = 0;
        var n = source.Length;
        while (i < n)
        {
            var (nextI, closedString) = StepStringOrComment(source, i, n);
            if (nextI > i)
            {
                if (closedString && cur.Depth == 0 && cur.SawEquals)
                {
                    cur.HasRhs = true;
                    cur.RhsClosed = true;
                    cur.LastComplete = nextI;
                }
                i = nextI;
                continue;
            }
            i = StepCodeChar(source, i, n, cur);
        }

        return (source[..cur.LastComplete], source[cur.LastComplete..]);
    }

    private static (int NextI, bool ClosedString) StepStringOrComment(string source, int i, int n)
    {
        if (source[i] is 'r' or 'R' && i + 1 < n && source[i + 1] == '"')
        {
            var end = ScanDoubleQuoted(source, i + 1, n, raw: true);
            if (!end.HasValue || (end.Value == n && end.Value - (i + 1) == 2))
                return (n, false);
            return (end.Value, true);
        }
        if (source[i] == '"')
        {
            var end = ScanDoubleQuoted(source, i, n, raw: false);
            if (!end.HasValue || (end.Value == n && end.Value - i == 2))
                return (n, false);
            return (end.Value, true);
        }
        if (i + 2 <= n && string.Compare(source, i, "/*", 0, 2, StringComparison.Ordinal) == 0)
        {
            var close = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
            return close >= 0 ? (close + 2, false) : (n, false);
        }
        if (source[i] == '#' ||
            (i + 2 <= n && (string.Compare(source, i, "//", 0, 2, StringComparison.Ordinal) == 0 ||
                            string.Compare(source, i, "--", 0, 2, StringComparison.Ordinal) == 0)))
        {
            var nl = source.IndexOf('\n', i);
            return nl >= 0 ? (nl, false) : (n, false);
        }
        return (i, false);
    }

    private static int? ScanDoubleQuoted(string source, int quoteStart, int n, bool raw)
    {
        var triple = quoteStart + 3 <= n &&
                     source[quoteStart] == '"' &&
                     source[quoteStart + 1] == '"' &&
                     source[quoteStart + 2] == '"';
        var delim = triple ? "\"\"\"" : "\"";
        var i = quoteStart + delim.Length;
        while (i < n)
        {
            if (!raw && source[i] == '\\')
            {
                if (i + 1 >= n)
                    return null;
                i += 2;
                continue;
            }
            if (i + delim.Length <= n && string.Compare(source, i, delim, 0, delim.Length, StringComparison.Ordinal) == 0)
                return i + delim.Length;
            i++;
        }
        return null;
    }

    private static int StepCodeChar(string source, int i, int n, ScanCursor cur)
    {
        var ch = source[i];
        if (ch is '(' or '[' or '{')
        {
            OnOpenBracket(cur);
        }
        else if (ch is ')' or ']' or '}')
        {
            OnCloseBracket(i, cur);
        }
        else if (cur.Depth == 0 && ch is '\n' or ';')
        {
            OnStatementSeparator(i, cur);
        }
        else if (!char.IsWhiteSpace(ch))
        {
            OnNonSpaceChar(source, i, n, cur);
        }
        return i + 1;
    }

    private static void OnOpenBracket(ScanCursor cur)
    {
        cur.Depth++;
        cur.HasToken = true;
        if (cur.SawEquals)
        {
            cur.HasRhs = true;
            cur.RhsClosed = false;
        }
    }

    private static void OnCloseBracket(int i, ScanCursor cur)
    {
        if (cur.Depth <= 0)
            return;
        cur.Depth--;
        if (cur.Depth == 0 && (cur.SawEquals || cur.HasToken))
        {
            cur.HasRhs = true;
            cur.RhsClosed = true;
            cur.LastComplete = i + 1;
        }
    }

    private static void OnStatementSeparator(int i, ScanCursor cur)
    {
        if (cur.RhsClosed || (cur.SawEquals && cur.HasRhs))
            cur.ResetStatement(i + 1);
        else if (!cur.HasToken)
            cur.LastComplete = i + 1;
    }

    private static void OnNonSpaceChar(string source, int i, int n, ScanCursor cur)
    {
        if (cur.Depth == 0 && source[i] == '=' && (i + 1 >= n || source[i + 1] != '='))
        {
            cur.SawEquals = true;
            cur.HasToken = true;
            return;
        }
        cur.HasToken = true;
        if (cur.Depth == 0 && cur.SawEquals)
            cur.HasRhs = true;
    }

    internal static string? HealProgressiveFragment(
        string fragment,
        IReadOnlyDictionary<string, CatalogSchemaHelper> helpers,
        IReadOnlySet<string> progressiveKeys)
    {
        if (progressiveKeys.Count == 0 || string.IsNullOrWhiteSpace(fragment))
            return null;

        var state = ScanFragmentForUnclosedString(fragment);
        if (state is null)
            return null;

        var (strStart, delim, isRaw, brackets, calls) = state.Value;
        var content = fragment[strStart..];
        if (IsUrlLike(content))
            return null;
        if (!IsProgressiveSlot(fragment, calls, helpers, progressiveKeys))
            return null;

        var healed = fragment;
        if (!isRaw && HasOddTrailingBackslashes(healed))
            healed = healed[..^1];
        if (delim == "\"\"\"" && healed[strStart..].EndsWith('"'))
        {
            if (isRaw)
                return null;
            healed = $"{healed[..^1]}\\\"";
        }

        var closingBrackets = new StringBuilder(brackets.Count);
        for (int b = brackets.Count - 1; b >= 0; b--)
        {
            closingBrackets.Append(ClosingDelimiter(brackets[b]));
        }
        return $"{healed}{delim}{closingBrackets}";
    }

    private static (int StrStart, string Delim, bool IsRaw, List<char> Brackets, List<OpenCallFrame> Calls)?
        ScanFragmentForUnclosedString(string fragment)
    {
        var i = 0;
        var n = fragment.Length;
        var st = new FragmentScanState();

        while (i < n)
        {
            var isRaw = fragment[i] is 'r' or 'R' && i + 1 < n && fragment[i + 1] == '"';
            if (isRaw || fragment[i] == '"')
            {
                var quotePos = isRaw ? i + 1 : i;
                var delim = quotePos + 3 <= n &&
                            fragment[quotePos] == '"' &&
                            fragment[quotePos + 1] == '"' &&
                            fragment[quotePos + 2] == '"'
                    ? "\"\"\""
                    : "\"";
                var end = ScanDoubleQuoted(fragment, quotePos, n, raw: isRaw);
                if (!end.HasValue)
                    return (quotePos + delim.Length, delim, isRaw, st.Brackets, st.Calls);
                i = end.Value;
                continue;
            }

            if (i + 2 <= n && string.Compare(fragment, i, "/*", 0, 2, StringComparison.Ordinal) == 0)
            {
                var close = fragment.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (close < 0)
                    return null;
                i = close + 2;
                continue;
            }
            if (fragment[i] == '#' ||
                (i + 2 <= n && (string.Compare(fragment, i, "//", 0, 2, StringComparison.Ordinal) == 0 ||
                                string.Compare(fragment, i, "--", 0, 2, StringComparison.Ordinal) == 0)))
            {
                var nl = fragment.IndexOf('\n', i);
                if (nl < 0)
                    return null;
                i = nl + 1;
                continue;
            }

            i = StepFragmentToken(fragment, i, st);
        }

        return null;
    }

    private static int StepFragmentToken(string fragment, int i, FragmentScanState st)
    {
        var m = IdentRegex().Match(fragment, i);
        if (m.Success && m.Index == i)
        {
            st.LastIdent = m.Value;
            if (st.Calls.Count > 0 && st.Brackets.Count > 0 && st.Brackets[^1] == '(')
                st.Calls[^1].LastIdent = st.LastIdent;
            return i + m.Length;
        }
        ApplyFragmentPunct(fragment[i], st);
        return i + 1;
    }

    private static void ApplyFragmentPunct(char ch, FragmentScanState st)
    {
        var inCallParens = st.Calls.Count > 0 && st.Brackets.Count > 0 && st.Brackets[^1] == '(';
        if (ch == '(')
        {
            st.Brackets.Add('(');
            st.Calls.Add(new OpenCallFrame(st.LastIdent ?? ""));
            st.LastIdent = null;
        }
        else if (ch is '[' or '{')
        {
            st.Brackets.Add(ch);
            st.LastIdent = null;
        }
        else if (ch is ')' or ']' or '}')
        {
            if (st.Brackets.Count > 0)
            {
                var popped = st.Brackets[^1];
                st.Brackets.RemoveAt(st.Brackets.Count - 1);
                if (popped == '(' && st.Calls.Count > 0)
                    st.Calls.RemoveAt(st.Calls.Count - 1);
            }
            st.LastIdent = null;
        }
        else if (ch == ',' && inCallParens)
        {
            st.Calls[^1].ArgIndex++;
            st.Calls[^1].KwargName = null;
            st.Calls[^1].LastIdent = null;
        }
        else if (ch == '=' && inCallParens && !string.IsNullOrEmpty(st.Calls[^1].LastIdent))
        {
            st.Calls[^1].KwargName = st.Calls[^1].LastIdent;
        }
        else if (!char.IsWhiteSpace(ch))
        {
            st.LastIdent = null;
        }
    }

    private static bool IsProgressiveSlot(
        string fragment,
        List<OpenCallFrame> calls,
        IReadOnlyDictionary<string, CatalogSchemaHelper> helpers,
        IReadOnlySet<string> progressiveKeys)
    {
        if (calls.Count == 0)
        {
            var match = DataAssignRegex().Match(fragment);
            if (!match.Success)
                return false;
            var path = match.Groups["path"].Value.TrimEnd('/');
            var slash = path.LastIndexOf('/');
            var last = slash >= 0 ? path[(slash + 1)..] : path;
            return progressiveKeys.Contains(last);
        }

        var frame = calls[^1];
        if (string.IsNullOrEmpty(frame.Name))
            return false;

        foreach (var helper in helpers.Values)
        {
            if (helper.Components.ContainsKey(frame.Name))
            {
                if (frame.KwargName is not null)
                    return progressiveKeys.Contains(frame.KwargName);
                var props = helper.GetComponentProperties(frame.Name)
                    .Where(p => p is not ("checks" or "@checks"))
                    .ToList();
                if (frame.ArgIndex < props.Count)
                    return progressiveKeys.Contains(props[frame.ArgIndex]);
            }
        }
        return false;
    }

    private static bool IsUrlLike(string content)
    {
        var trimmed = content.TrimStart();
        return trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
               trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
               trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasOddTrailingBackslashes(string text)
    {
        var count = 0;
        var idx = text.Length - 1;
        while (idx >= 0 && text[idx] == '\\')
        {
            count++;
            idx--;
        }
        return count % 2 == 1;
    }

    private static char ClosingDelimiter(char openCh) => openCh switch
    {
        '(' => ')',
        '[' => ']',
        '{' => '}',
        _ => ')'
    };

    private static List<JsonObject> MergeSameSurfaceUpdates(List<JsonObject> messages)
    {
        if (messages.Count <= 1)
            return messages;

        var merged = new List<JsonObject>();
        foreach (var msg in messages)
        {
            if (merged.Count > 0 &&
                msg["updateComponents"] is JsonObject curUc &&
                curUc["surfaceId"]?.GetValue<string>() is { } targetId)
            {
                JsonObject? targetList = null;
                if (merged[^1]["updateComponents"] is JsonObject prevUc &&
                    prevUc["surfaceId"]?.GetValue<string>() == targetId)
                {
                    targetList = prevUc;
                }
                else if (merged[^1]["createSurface"] is JsonObject prevCs &&
                         prevCs["components"] is JsonArray &&
                         prevCs["surfaceId"]?.GetValue<string>() == targetId)
                {
                    targetList = prevCs;
                }

                if (targetList is not null)
                {
                    var prevComps = targetList["components"] as JsonArray ?? [];
                    var curComps = curUc["components"] as JsonArray ?? [];
                    var byId = new Dictionary<string, int>(StringComparer.Ordinal);
                    for (int i = 0; i < prevComps.Count; i++)
                    {
                        if (prevComps[i] is JsonObject co && co["id"]?.GetValue<string>() is { } cid)
                            byId[cid] = i;
                    }
                    foreach (var comp in curComps.OfType<JsonObject>())
                    {
                        var cid = comp["id"]?.GetValue<string>() ?? "";
                        if (byId.TryGetValue(cid, out var idx))
                            prevComps[idx] = comp.DeepClone();
                        else
                        {
                            byId[cid] = prevComps.Count;
                            prevComps.Add(comp.DeepClone());
                        }
                    }
                    continue;
                }
            }
            merged.Add(msg);
        }
        return merged;
    }
}

public sealed class ExpressFormat : InferenceFormat
{
    public const string Name = "express";

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly string? _version;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly ExpressCompiler _compiler;
    private readonly ExpressDecompiler _decompiler;
    private readonly ExpressPromptGenerator _promptGenerator;
    private readonly ExpressParser _parser;

    public ExpressFormat(
        IEnumerable<A2uiCatalog> catalogs,
        IEnumerable<IEnumerable<JsonObject>>? examples = null,
        IEnumerable<string>? allowedMessages = null,
        string surfaceId = "main",
        string? version = null,
        IEnumerable<string>? progressiveKeys = null,
        AgentCallableFunctions? agentConnectedFunctions = null)
    {
        _catalogs = CatalogHelpers.CheckMixedCatalogs(catalogs);
        _examples = examples?.Select(t => (IReadOnlyList<JsonObject>)t.Select(m => (JsonObject)m.DeepClone()).ToList()).ToList();
        _allowedMessages = allowedMessages?.ToList();
        SurfaceId = surfaceId;
        _version = version;
        _progressiveKeys = progressiveKeys is not null
            ? new HashSet<string>(progressiveKeys, StringComparer.Ordinal)
            : ExpressParser.DefaultProgressiveKeys;
        agentConnectedFunctions?.ValidateAgainstCatalogs(_catalogs);
        _compiler = new ExpressCompiler(_catalogs, _version);
        _decompiler = new ExpressDecompiler(_catalogs, _version);
        _promptGenerator = new ExpressPromptGenerator(
            _catalogs,
            examples: _examples,
            allowedMessages: _allowedMessages,
            version: _version,
            agentConnectedFunctions: agentConnectedFunctions,
            decompiler: _decompiler);
        _parser = new ExpressParser(_catalogs, _compiler, SurfaceId, _version, _progressiveKeys);
    }

    public ExpressFormat(
        IEnumerable<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions)
        : this(catalogs, examples: null, allowedMessages: null, surfaceId: "main", version: null, progressiveKeys: null, agentConnectedFunctions: agentConnectedFunctions)
    {
    }

    public string SurfaceId { get; }
    public string Version => _version ?? CatalogHelpers.CatalogsProtocolVersion(_catalogs);
    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    public IReadOnlyList<IReadOnlyList<JsonObject>>? Examples => _examples;
    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;
    public override bool SupportsStreaming => true;
    public override PromptGenerator PromptGenerator => _promptGenerator;
    public override FormatParser Parser => _parser;

    public override FormatParser CreateParser() =>
        new ExpressParser(_catalogs, _compiler, SurfaceId, _version, _progressiveKeys);

    public override ResponseStream CreateResponseStream(RendererState? state = null) =>
        new ExpressResponseStream(_catalogs, state, _parser, progressiveKeys: _progressiveKeys);

    public override string Decompile(IEnumerable<JsonObject> messages) =>
        _decompiler.Decompile(messages, includeTags: true);
}

public sealed class ExpressFormatFactory : InferenceFormatFactory
{
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly string _surfaceId;
    private readonly string? _version;
    private readonly IReadOnlySet<string> _progressiveKeys;

    public ExpressFormatFactory(
        IEnumerable<string>? allowedMessages = null,
        string surfaceId = "main",
        string? version = null,
        IEnumerable<string>? progressiveKeys = null)
    {
        _allowedMessages = allowedMessages?.ToList();
        _surfaceId = surfaceId;
        _version = version;
        _progressiveKeys = progressiveKeys is not null
            ? new HashSet<string>(progressiveKeys, StringComparer.Ordinal)
            : ExpressParser.DefaultProgressiveKeys;
    }

    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;

    public override InferenceFormat CreateFormat(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples = null) =>
        new ExpressFormat(
            catalogs,
            examples: examples,
            allowedMessages: _allowedMessages,
            surfaceId: _surfaceId,
            version: _version,
            progressiveKeys: _progressiveKeys);

    public override InferenceFormat Create(
        IReadOnlyList<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions = null) =>
        new ExpressFormat(
            catalogs,
            allowedMessages: _allowedMessages,
            surfaceId: _surfaceId,
            version: _version,
            progressiveKeys: _progressiveKeys,
            agentConnectedFunctions: agentConnectedFunctions);
}
