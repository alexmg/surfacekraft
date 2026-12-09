using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Diagnostics;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Decompiles A2UI JSON messages into the compact A2UI Express DSL notation.
/// </summary>
public sealed partial class ExpressDecompiler
{
    private static readonly JsonSerializerOptions StringJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly HashSet<string> ReservedWords =
        ["_", "true", "false", "null"];

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly bool _v1;
    private readonly string _callKey;
    private readonly string _pathKey;
    private readonly ILogger<ExpressDecompiler> _logger;

    /// <summary>
    /// Gets the target wire-format protocol version string.
    /// </summary>
    public string Version { get; }

    /// <summary>
    /// Gets the catalog schema helpers keyed by catalog identifier.
    /// </summary>
    public Dictionary<string, CatalogSchemaHelper> Helpers { get; }

    /// <summary>
    /// Initializes a new <see cref="ExpressDecompiler"/> for the specified catalogs.
    /// </summary>
    /// <param name="catalogs">The catalogs used to resolve positional signatures during decompilation.</param>
    /// <param name="version">Optional protocol version override; defaults to the version shared by <paramref name="catalogs"/>.</param>
    /// <param name="loggerFactory">Optional logger factory used to record decompilation diagnostics.</param>
    public ExpressDecompiler(
        IEnumerable<A2uiCatalog> catalogs,
        string? version = null,
        ILoggerFactory? loggerFactory = null)
    {
        var (checkedCatalogs, resolvedVersion, helpers) = CatalogHelpers.BuildCatalogHelpers(catalogs, version);
        _catalogs = checkedCatalogs;
        Version = resolvedVersion;
        Helpers = helpers;
        _v1 = A2uiVersionExtensions.IsAtLeastVersion(resolvedVersion, "1.0");
        _callKey = _v1 ? "@call" : "call";
        _pathKey = _v1 ? "@path" : "path";
        _logger = loggerFactory is not null
            ? loggerFactory.CreateLogger<ExpressDecompiler>()
            : NullLogger<ExpressDecompiler>.Instance;
    }

    /// <summary>
    /// Decompiles <paramref name="messages"/> into A2UI Express DSL text.
    /// </summary>
    /// <param name="messages">The A2UI protocol messages to decompile.</param>
    /// <param name="includeTags"><c>true</c> to wrap the output in <c>&lt;a2ui&gt;</c> and <c>&lt;/a2ui&gt;</c> tags.</param>
    /// <returns>The formatted Express DSL text.</returns>
    public string Decompile(IEnumerable<JsonObject> messages, bool includeTags = false)
    {
        using var activity = A2uiDiagnostics.ActivitySource.StartActivity("a2ui.decompile");
        activity?.SetTag("a2ui.version", Version);
        activity?.SetTag("a2ui.catalog.id", A2uiDiagnostics.GetPrimaryCatalogId(_catalogs));
        var startTimestamp = Stopwatch.GetTimestamp();

        try
        {
            var dicts = MessageHelpers.ToMessageDicts(messages);
            activity?.SetTag("a2ui.messages.count", dicts.Count);

            var output = DecompileMessages(dicts, includeTags);
            RecordDecompileSuccess(activity, startTimestamp, dicts.Count, output.Length);
            return output;
        }
        catch (Exception ex)
        {
            RecordDecompileFailure(activity, startTimestamp, ex);
            throw;
        }
    }

    private string DecompileMessages(List<JsonObject> dicts, bool includeTags)
    {
        var defaultCatId = CatalogHelpers.SurfaceCatalogId(_catalogs);
        var coalesced = SurfaceMessageCoalescer.CoalesceSurfaceMessages(
            dicts,
            _v1,
            defaultCatId,
            ComponentCatalogOverride);

        var lines = new List<string>();
        var callCounter = 0;

        for (var i = 0; i < coalesced.Count; i++)
        {
            AppendCoalescedEntry(lines, coalesced[i], i, defaultCatId, ref callCounter);
        }

        var body = string.Join("\n", lines);
        return includeTags ? $"<a2ui>\n{body}\n</a2ui>" : body;
    }

    private void AppendCoalescedEntry(
        List<string> lines,
        CoalescedMessage entry,
        int index,
        string? defaultCatId,
        ref int callCounter)
    {
        if (lines.Count > 0 && entry.Kind is "create" or "update" or "delete")
            lines.Add("");

        if (entry.Kind == "delete")
        {
            lines.Add($"deleteSurface({DecompileString(entry.SurfaceId)})");
            return;
        }

        if (entry.Kind == "call")
        {
            callCounter++;
            var defaultCallId = $"call_{callCounter}";
            lines.Add(DecompileStandaloneCall(entry.FunctionCallId ?? defaultCallId, defaultCallId, entry.CallFunction ?? new JsonObject()));
            return;
        }

        AppendSurfaceEntry(lines, entry, index, defaultCatId);
    }

    private void AppendSurfaceEntry(
        List<string> lines,
        CoalescedMessage entry,
        int index,
        string? defaultCatId)
    {
        var isUpdate = entry.Kind == "update";
        var surfCatId = ResolveSurfaceCatalogId(entry, defaultCatId);
        var components = entry.Components ?? [];
        var hasRoot = isUpdate && components.Any(c => c["id"]?.GetValue<string>() == "root");
        var surfExt = _v1 ? entry.Extensions : null;

        if (NeedsSurfaceHeader(entry, index, isUpdate, hasRoot, surfExt))
        {
            lines.Add(BuildSurfaceHeader(entry, isUpdate, hasRoot, surfExt, surfCatId));
        }

        var varNames = BuildVarNameMap(components);
        AppendCreateDataModel(lines, entry, varNames, surfCatId);

        foreach (var comp in components)
            lines.Add(DecompileComponent(comp, varNames, surfCatId));

        AppendUpdateDataModel(lines, entry, isUpdate, varNames, surfCatId);
    }

    private string? ResolveSurfaceCatalogId(CoalescedMessage entry, string? defaultCatId)
    {
        var surfCatId = entry.CatalogId;
        if (surfCatId is not null && surfCatId != CatalogHelpers.MixedCatalogsId && !Helpers.ContainsKey(surfCatId))
        {
            throw new ExpressValidationError(
                $"Surface '{entry.SurfaceId}' references unknown catalog '{surfCatId}'.");
        }

        return defaultCatId ?? surfCatId;
    }

    private static bool NeedsSurfaceHeader(
        CoalescedMessage entry,
        int index,
        bool isUpdate,
        bool hasRoot,
        JsonObject? surfExt) =>
        isUpdate
            ? hasRoot || !(index == 0 && entry.SurfaceId == "default")
            : !(index == 0 && entry.SurfaceId == "default" && entry.SendDataModel is null && surfExt is null);

    private string BuildSurfaceHeader(
        CoalescedMessage entry,
        bool isUpdate,
        bool hasRoot,
        JsonObject? surfExt,
        string? surfCatId)
    {
        var headerArgs = new List<string> { DecompileString(entry.SurfaceId) };
        if (hasRoot)
            headerArgs.Add("update=true");
        if (!isUpdate && entry.SendDataModel.HasValue)
            headerArgs.Add($"sendDataModel={(entry.SendDataModel.Value ? "true" : "false")}");
        if (!isUpdate && surfExt is not null)
            headerArgs.Add($"extensions={DecompileValue(surfExt, new Dictionary<string, string>(), false, surfCatId)}");

        return $"surface({string.Join(", ", headerArgs)})";
    }

    private void AppendCreateDataModel(
        List<string> lines,
        CoalescedMessage entry,
        Dictionary<string, string> varNames,
        string? surfCatId)
    {
        if (entry.Kind != "create" || entry.Data is not { Count: > 0 })
            return;

        foreach (var (path, val) in FlattenDataModel(entry.Data).OrderBy(p => p.Path, StringComparer.Ordinal))
            lines.Add($"${path} = {DecompileValue(val, varNames, false, surfCatId)}");
    }

    private void AppendUpdateDataModel(
        List<string> lines,
        CoalescedMessage entry,
        bool isUpdate,
        Dictionary<string, string> varNames,
        string? surfCatId)
    {
        if (!isUpdate || entry.DataUpdates is not { Count: > 0 })
            return;

        foreach (var (path, val) in entry.DataUpdates)
            lines.Add($"{DecompilePath(path)} = {DecompileValue(val, varNames, false, surfCatId)}");
    }

    private void RecordDecompileSuccess(Activity? activity, long startTimestamp, int messageCount, int outputLength)
    {
        var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        activity?.SetTag("a2ui.output.chars", outputLength);
        A2uiDiagnostics.DecompileDurationMs.Record(
            elapsedMs,
            new KeyValuePair<string, object?>("a2ui.version", Version),
            new KeyValuePair<string, object?>("a2ui.result", "ok"));
        A2uiDiagnostics.DecompileRequests.Add(
            1,
            new KeyValuePair<string, object?>("a2ui.version", Version),
            new KeyValuePair<string, object?>("a2ui.result", "ok"));
        A2uiLogMessages.DecompileCompleted(_logger, Version, messageCount, outputLength, elapsedMs);
    }

    private void RecordDecompileFailure(Activity? activity, long startTimestamp, Exception ex)
    {
        var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        var errorCode = A2uiDiagnostics.GetErrorCode(ex);
        A2uiDiagnostics.RecordError(activity, ex);
        A2uiDiagnostics.DecompileDurationMs.Record(
            elapsedMs,
            new KeyValuePair<string, object?>("a2ui.version", Version),
            new KeyValuePair<string, object?>("a2ui.result", "error"));
        A2uiDiagnostics.DecompileRequests.Add(
            1,
            new KeyValuePair<string, object?>("a2ui.version", Version),
            new KeyValuePair<string, object?>("a2ui.result", "error"),
            new KeyValuePair<string, object?>("a2ui.error.code", errorCode));
        A2uiLogMessages.DecompileFailed(_logger, Version, errorCode, elapsedMs, ex.Message);
    }

    private static List<(string Path, JsonNode? Value)> FlattenDataModel(JsonObject data)
    {
        var results = new List<(string, JsonNode?)>();
        void Recurse(JsonNode? current, string path)
        {
            if (current is JsonObject obj && obj.Count > 0)
            {
                foreach (var (k, v) in obj)
                    Recurse(v, $"{path}/{k}");
            }
            else
            {
                results.Add((path, current));
            }
        }
        Recurse(data, "");
        return results;
    }

    private string DecompileStandaloneCall(string functionCallId, string defaultCallId, JsonObject callFn)
    {
        var fnName = ReservedValue(callFn, "call") ?? "";
        var args = callFn["args"] as JsonObject ?? new JsonObject();
        var defaultCatId = _catalogs.Count == 1 ? _catalogs[0].CatalogId : null;
        var (fnHelper, writeCatId) = Resolve("function", fnName, callFn["catalogId"]?.GetValue<string>(), defaultCatId, "function");
        var fnProps = fnHelper.GetFunctionProperties(fnName);
        var argsReprs = new List<string>();
        var varNames = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var p in fnProps)
        {
            if (args.ContainsKey(p))
                argsReprs.Add(DecompileValue(args[p], varNames, false, null));
            else
                argsReprs.Add("_");
        }
        StripTrailingPlaceholders(argsReprs);

        if (writeCatId is not null)
            argsReprs.Add($"catalogId={DecompileString(writeCatId)}");
        if (!string.IsNullOrEmpty(functionCallId) && functionCallId != defaultCallId)
            argsReprs.Add($"functionCallId={DecompileString(functionCallId)}");

        return $"{fnName}({string.Join(", ", argsReprs)})";
    }

    private Dictionary<string, string> BuildVarNameMap(List<JsonObject> components)
    {
        if (_v1)
        {
            var details = new List<A2uiErrorDetail>();
            foreach (var comp in components)
            {
                var cid = comp["id"]?.GetValue<string>() ?? "";
                if (!Uax31.IsValidIdentifier(cid))
                {
                    details.Add(new A2uiErrorDetail(
                        $"components.{cid}.id",
                        "invalid_identifier",
                        $"Component id '{cid}' must be a valid UAX #31 identifier"));
                }
            }
            if (details.Count > 0)
                throw new A2uiValidationError(details[0].Message, details);
        }

        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var comp in components)
        {
            var id = comp["id"]?.GetValue<string>() ?? "";
            if (IsValidIdentifier(id) && taken.Add(id))
                map[id] = id;
        }

        foreach (var comp in components)
        {
            var id = comp["id"]?.GetValue<string>() ?? "";
            if (map.ContainsKey(id)) continue;

            var baseName = DeriveVariableName(id);
            var candidate = baseName;
            int suffix = 2;
            while (!taken.Add(candidate))
            {
                candidate = $"{baseName}_{suffix}";
                suffix++;
            }
            map[id] = candidate;
        }

        return map;
    }

    private static string DeriveVariableName(string componentId)
    {
        var sb = new StringBuilder();
        foreach (var rune in componentId.EnumerateRunes())
            sb.Append(Uax31.IsXidContinue(rune) ? rune.ToString() : "_");
        var baseName = sb.ToString();
        while (!IsValidIdentifier(baseName))
            baseName = $"_{baseName}";
        return baseName;
    }

    private string DecompileComponent(
        JsonObject comp,
        Dictionary<string, string> varNames,
        string? surfaceCatId)
    {
        var compId = comp["id"]?.GetValue<string>() ?? "";
        var varName = varNames.TryGetValue(compId, out var vn) ? vn : compId;
        var compName = comp["component"]?.GetValue<string>() ?? "";
        var overrideCatId = ComponentCatalogOverride(comp, surfaceCatId);
        var (compHelper, writeCatId) = Resolve("component", compName, overrideCatId, surfaceCatId, "component");

        var props = compHelper.GetComponentProperties(compName);
        var customEnvelope = compHelper.GetCustomEnvelopeProperties(compName);
        var nonCheckProps = customEnvelope.Contains("checks")
            ? props.ToList()
            : props.Where(p => p != "checks").ToList();

        var posReprs = new List<string>();
        for (int idx = 0; idx < nonCheckProps.Count; idx++)
        {
            var p = nonCheckProps[idx];
            if (comp.ContainsKey(p) && comp[p] is not null)
            {
                var pType = compHelper.GetPropertyType(compName, p);
                bool isRef = pType is "Child" or "ChildList";
                var valNode = comp[p];
                if (pType == "ChildList" && valNode is JsonArray childArr)
                {
                    var items = childArr.Select(c => DecompileValue(c, varNames, true, surfaceCatId));
                    posReprs.Add($"[{string.Join(", ", items)}]");
                }
                else
                {
                    posReprs.Add(DecompileValue(valNode, varNames, isRef, surfaceCatId));
                }
            }
            else
            {
                posReprs.Add("_");
            }
        }
        StripTrailingPlaceholders(posReprs);

        var checkRulesNode = ComponentEnvelope.GetEnvelopeValue(comp, "checks", _v1, customEnvelope);
        if (checkRulesNode is JsonArray checksArr && checksArr.Count > 0)
        {
            var checkReprs = checksArr.OfType<JsonObject>()
                .Select(ruleNode => DecompileCheck(ruleNode, comp, varNames, surfaceCatId))
                .ToList();
            if (checkReprs.Count == 1)
                posReprs.Add(checkReprs[0]);
            else if (checkReprs.Count > 1)
                posReprs.Add($"[{string.Join(", ", checkReprs)}]");
        }

        if (writeCatId is not null)
            posReprs.Add($"catalogId={DecompileString(writeCatId)}");
        if (varName != compId)
            posReprs.Add($"id={DecompileString(compId)}");

        if (_v1)
        {
            var metaNode = ComponentEnvelope.GetEnvelopeValue(comp, "metadata", true, customEnvelope) as JsonObject;
            if (metaNode?["extensions"] is JsonObject extObj)
                posReprs.Add($"extensions={DecompileValue(extObj, varNames, false, surfaceCatId)}");
        }

        return $"{varName} = {compName}({string.Join(", ", posReprs)})";
    }

    private string? ComponentCatalogOverride(JsonObject component, string? surfaceCatId)
    {
        if (!_v1)
            return component["catalogId"]?.GetValue<string>();

        if (component.ContainsKey("@catalogId"))
        {
            var ov = component["@catalogId"]?.GetValue<string>();
            if (string.IsNullOrEmpty(ov))
            {
                throw new ExpressValidationError(
                    $"Component '{component["id"]?.GetValue<string>() ?? "<unknown>"}' has an invalid '@catalogId': {component["@catalogId"]}.");
            }
            return ov;
        }

        var legacy = component["catalogId"]?.GetValue<string>();
        if (string.IsNullOrEmpty(legacy))
            return null;

        var home = surfaceCatId is not null && Helpers.TryGetValue(surfaceCatId, out var h) ? h : null;
        var compName = component["component"]?.GetValue<string>();
        if (!string.IsNullOrEmpty(compName))
        {
            if (home is not null && home.Components.ContainsKey(compName))
            {
                if (home.GetCustomEnvelopeProperties(compName).Contains("catalogId"))
                    return null;
            }
            else
            {
                var declaring = Helpers.Values.Where(helper => helper.Components.ContainsKey(compName)).ToList();
                if (declaring.Count > 0 && declaring.All(helper => helper.GetCustomEnvelopeProperties(compName).Contains("catalogId")))
                    return null;
            }
        }
        return legacy;
    }

    private string DecompileCheck(
        JsonObject rule,
        JsonObject component,
        Dictionary<string, string> varNames,
        string? surfaceCatId)
    {
        if (!rule.ContainsKey("condition") && HasReservedKey(rule, "call"))
            rule = new JsonObject { ["condition"] = rule.DeepClone() };

        var condition = rule["condition"] as JsonObject;
        if (condition is null || !HasReservedKey(condition, "call"))
        {
            throw new ExpressValidationError(
                $"Express cannot write a check whose condition is not a function call: {condition}");
        }

        var checkName = ReservedValue(condition, "call") ?? "";
        var checkArgs = condition["args"] as JsonObject ?? new JsonObject();
        var (chkHelper, writeCatId) = Resolve("function", checkName, condition["catalogId"]?.GetValue<string>(), surfaceCatId, "check function");
        var checkProps = chkHelper.GetFunctionProperties(checkName);

        var componentValue = component["value"] as JsonObject;
        int startIdx = 0;
        if (checkProps.Count > 0 &&
            checkProps[0] == "value" &&
            componentValue is not null &&
            HasReservedKey(componentValue, "path") &&
            JsonNode.DeepEquals(checkArgs["value"], componentValue))
        {
            startIdx = 1;
        }

        var argsReprs = new List<string>();
        for (int i = startIdx; i < checkProps.Count; i++)
        {
            var p = checkProps[i];
            if (checkArgs.ContainsKey(p))
                argsReprs.Add(DecompileValue(checkArgs[p], varNames, false, surfaceCatId));
            else
                argsReprs.Add("_");
        }

        var message = rule["message"]?.GetValue<string>() ?? "";
        var defaultMsg = checkName.Length > 0
            ? $"{char.ToUpperInvariant(checkName[0])}{checkName[1..].ToLowerInvariant()} check failed"
            : "";
        if (!string.IsNullOrEmpty(message) && message != defaultMsg)
            argsReprs.Add(DecompileString(message));
        else
            StripTrailingPlaceholders(argsReprs);

        if (writeCatId is not null)
            argsReprs.Add($"{{catalogId: {DecompileString(writeCatId)}}}");

        return argsReprs.Count > 0
            ? $"?{checkName}({string.Join(", ", argsReprs)})"
            : $"?{checkName}";
    }

    private string DecompileCall(
        JsonObject fn,
        Dictionary<string, string> varNames,
        string? surfaceCatId)
    {
        var name = ReservedValue(fn, "call") ?? "";
        var argsNode = fn["args"];
        CatalogSchemaHelper fnHelper;
        string? writeCatId = null;

        if (name.StartsWith('@'))
        {
            fnHelper = Helpers.Values.First();
            if (!fnHelper.SystemFunctions.ContainsKey(name))
                throw new A2uiValidationError($"Unknown system function '{name}'.");
            if (fn.ContainsKey("catalogId"))
            {
                throw new A2uiValidationError(
                    $"System function '{name}' is defined by the protocol, not a catalog, so it takes no catalogId.");
            }
        }
        else
        {
            (fnHelper, writeCatId) = Resolve("function", name, fn["catalogId"]?.GetValue<string>(), surfaceCatId, "function");
        }

        var fnProps = fnHelper.GetFunctionProperties(name);
        var argsReprs = new List<string>();
        for (int idx = 0; idx < fnProps.Count; idx++)
        {
            var p = fnProps[idx];
            bool present;
            JsonNode? argVal = null;
            if (argsNode is JsonObject argsObj)
            {
                present = argsObj.ContainsKey(p);
                if (present) argVal = argsObj[p];
            }
            else if (argsNode is JsonArray argsArr)
            {
                present = idx < argsArr.Count;
                if (present) argVal = argsArr[idx];
            }
            else
            {
                present = false;
            }

            if (present)
                argsReprs.Add(DecompileValue(argVal, varNames, false, surfaceCatId));
            else
                argsReprs.Add("_");
        }
        StripTrailingPlaceholders(argsReprs);

        if (writeCatId is not null)
            argsReprs.Add($"catalogId={DecompileString(writeCatId)}");

        return $"{name}({string.Join(", ", argsReprs)})";
    }

    private string DecompileValue(
        JsonNode? val,
        Dictionary<string, string> varNames,
        bool isRef,
        string? surfaceCatId)
    {
        if (val is null)
            return "null";

        if (val is JsonObject obj)
        {
            if (obj.ContainsKey("componentId") && obj.ContainsKey("path") &&
                obj["componentId"]?.GetValue<string>() is { } tmplCid &&
                obj["path"]?.GetValue<string>() is { } tmplPath)
            {
                return $"_template({DecompilePath(tmplPath)}, {DecompileReference(tmplCid, varNames)})";
            }

            if (obj.Count == 1 && obj[_pathKey] is JsonValue pv && pv.TryGetValue<string>(out var boundPath))
                return DecompilePath(boundPath);

            if (obj["event"] is JsonObject evt && (_v1 || evt["userMessage"] is null))
            {
                var eventArgs = new List<string>
                {
                    DecompileString(evt["name"]?.GetValue<string>() ?? "")
                };
                if (evt.ContainsKey("context") && evt["context"] is JsonObject ctxObj)
                {
                    var ctxReprs = ctxObj.Select(kv =>
                        $"{DecompileKey(kv.Key)}: {DecompileValue(kv.Value, varNames, false, surfaceCatId)}");
                    eventArgs.Add("{" + string.Join(", ", ctxReprs) + "}");
                }
                if (evt["userMessage"] is not null)
                {
                    var um = DecompileValue(evt["userMessage"], varNames, false, surfaceCatId);
                    eventArgs.Add($"userMessage={um}");
                }
                return $"Event({string.Join(", ", eventArgs)})";
            }

            if (obj["functionCall"] is JsonObject fnCallObj)
                return DecompileCall(fnCallObj, varNames, surfaceCatId);

            if (IsFunctionCall(obj))
                return DecompileCall(obj, varNames, surfaceCatId);

            var itemsReprs = new List<string>();
            foreach (var (k, v) in obj)
            {
                bool itemIsRef = isRef || k is "child" or "componentId";
                var vRepr = DecompileValue(v, varNames, itemIsRef, surfaceCatId);
                itemsReprs.Add($"{DecompileKey(k)}: {vRepr}");
            }
            return "{" + string.Join(", ", itemsReprs) + "}";
        }

        if (val is JsonArray arr)
        {
            var listReprs = arr.Select(item => DecompileValue(item, varNames, isRef, surfaceCatId));
            return "[" + string.Join(", ", listReprs) + "]";
        }

        if (val is JsonValue jv)
        {
            if (jv.TryGetValue<string>(out var s))
                return isRef ? DecompileReference(s, varNames) : DecompileString(s);
            if (jv.TryGetValue<bool>(out var b))
                return b ? "true" : "false";
            if (jv.TryGetValue<long>(out var l))
                return l.ToString(CultureInfo.InvariantCulture);
            if (jv.TryGetValue<int>(out var i))
                return i.ToString(CultureInfo.InvariantCulture);
            if (jv.TryGetValue<double>(out var d))
                return DecompileNumber(d);
        }

        return val.ToJsonString(StringJsonOptions);
    }

    private bool IsFunctionCall(JsonObject obj)
    {
        if (_v1)
            return obj[_callKey] is JsonValue jv && jv.TryGetValue<string>(out _);
        return obj["call"] is JsonValue cjv && cjv.TryGetValue<string>(out _) &&
               (obj.ContainsKey("args") || obj.ContainsKey("catalogId"));
    }

    private static bool HasReservedKey(JsonObject obj, string bareKey) =>
        obj.ContainsKey(bareKey) || obj.ContainsKey($"@{bareKey}");

    private static string? ReservedValue(JsonObject obj, string bareKey) =>
        (obj[$"@{bareKey}"] ?? obj[bareKey])?.GetValue<string>();

    private (CatalogSchemaHelper Helper, string? WriteCatalogId) Resolve(
        string kind,
        string name,
        string? explicitCatId,
        string? surfaceCatId,
        string kindLabel)
    {
        var actual = explicitCatId ?? surfaceCatId;
        if (string.IsNullOrEmpty(actual))
        {
            throw new ExpressValidationError(
                $"{char.ToUpperInvariant(kindLabel[0])}{kindLabel[1..]} '{name}' names no catalogId, and its surface has no catalog.");
        }

        if (!Helpers.TryGetValue(actual, out var helper))
            throw new ExpressValidationError($"Unknown catalog '{actual}' for {kindLabel} '{name}'.");

        bool has = kind == "component" ? helper.Components.ContainsKey(name) : helper.Functions.ContainsKey(name);
        if (!has)
            throw new ExpressValidationError($"Unknown {kindLabel} '{name}' not defined in catalog '{actual}'.");

        if (_catalogs.Count <= 1)
            return (helper, null);

        var defining = CatalogHelpers.CatalogsDefining(Helpers, kind, name);
        string? writeCat = defining.Count == 1 && defining[0].CatalogModel.CatalogId == actual ? null : actual;
        return (helper, writeCat);
    }

    private static void StripTrailingPlaceholders(List<string> reprs)
    {
        while (reprs.Count > 0 && reprs[^1] == "_")
            reprs.RemoveAt(reprs.Count - 1);
    }

    private static bool IsValidIdentifier(string s) =>
        !string.IsNullOrEmpty(s) && !ReservedWords.Contains(s) && Uax31.IsValidIdentifier(s);

    private static string DecompileReference(string compId, Dictionary<string, string> varNames)
    {
        if (varNames.TryGetValue(compId, out var varName))
            return varName;
        if (IsValidIdentifier(compId) && !varNames.ContainsValue(compId))
            return compId;
        return DecompileString(compId);
    }

    private static string DecompileKey(string key) =>
        IsValidIdentifier(key) ? key : DecompileString(key);

    private static string DecompileString(string s)
    {
        bool hasNewline = s.Contains('\n') || s.Contains('\r');
        bool hasTab = s.Contains('\t');
        bool hasQuote = s.Contains('"');
        bool hasBackslash = s.Contains('\\');

        if (hasNewline && !s.EndsWith('"') && !s.Contains("\"\"\"", StringComparison.Ordinal))
        {
            if (hasBackslash && !hasTab)
                return $"r\"\"\"{s}\"\"\"";
            var escapedTriple = s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal);
            return $"\"\"\"{escapedTriple}\"\"\"";
        }

        if (hasBackslash && !hasNewline && !hasTab && !hasQuote)
            return $"r\"{s}\"";

        var escaped = s
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }

    private static string DecompileNumber(double d)
    {
        if (!double.IsFinite(d))
            throw new ExpressValidationError($"The number {d} has no Express notation.");

        bool negative = double.IsNegative(d);
        double abs = Math.Abs(d);

        string digits;
        int exponent;
        if (abs == 0.0)
        {
            digits = "0";
            exponent = 1;
        }
        else
        {
            var repr = abs.ToString(CultureInfo.InvariantCulture);
            var eIdx = repr.IndexOfAny(['e', 'E']);
            var mantissa = eIdx >= 0 ? repr[..eIdx] : repr;
            var expText = eIdx >= 0 ? repr[(eIdx + 1)..] : "";
            var dotIdx = mantissa.IndexOf('.');
            var intPart = dotIdx >= 0 ? mantissa[..dotIdx] : mantissa;
            var fracPart = dotIdx >= 0 ? mantissa[(dotIdx + 1)..] : "";
            var rawDigits = intPart + fracPart;
            var trimmedLeading = rawDigits.TrimStart('0');
            if (trimmedLeading.Length == 0)
            {
                digits = "0";
                exponent = 1;
            }
            else
            {
                var expVal = string.IsNullOrEmpty(expText) ? 0 : int.Parse(expText, CultureInfo.InvariantCulture);
                exponent = expVal + intPart.Length - (rawDigits.Length - trimmedLeading.Length);
                digits = trimmedLeading.TrimEnd('0');
            }
        }

        int k = digits.Length;
        int n = exponent;
        string text;
        if (k <= n && n <= 21)
        {
            text = $"{digits}{new string('0', n - k)}.0";
        }
        else if (0 < n && n <= 21)
        {
            text = $"{digits[..n]}.{digits[n..]}";
        }
        else if (-6 < n && n <= 0)
        {
            text = $"0.{new string('0', -n)}{digits}";
        }
        else
        {
            var fraction = k > 1 ? $".{digits[1..]}" : "";
            var expSign = n - 1 >= 0 ? "+" : "";
            text = $"{digits[0]}{fraction}e{expSign}{n - 1}";
        }

        return negative ? $"-{text}" : text;
    }

    private static string DecompilePath(string path) =>
        path.StartsWith('/') ? $"$/{path[1..]}" : $"${path}";
}

