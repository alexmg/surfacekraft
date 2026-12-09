using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Validates A2UI component, function, and theme payloads against catalog JSON schema definitions.
/// </summary>
public sealed class PayloadValidator
{
    /// <summary>
    /// Maximum number of arguments permitted in a single function call payload.
    /// </summary>
    public const int MaxFunctionCallArgs = 1_000;
    private const string JsonSchemaDraft202012 = "https://json-schema.org/draft/2020-12/schema";

    private static readonly Regex BracketIndexRegex = new(@"\[(\d+)\]", RegexOptions.Compiled);

    private static readonly HashSet<string> EnvelopeActionKeys = new(StringComparer.Ordinal)
    {
        "createSurface",
        "updateComponents",
        "updateDataModel",
        "deleteSurface",
        "callRendererFunction",
        "agentFunctionResponse",
        "beginRendering",
        "surfaceUpdate",
        "dataModelUpdate",
    };

    private static readonly HashSet<string> AllowedV10Directives = new(StringComparer.Ordinal)
    {
        "@path",
        "@call",
    };

    private static readonly HashSet<string> ParamSchemaKeywords = new(StringComparer.Ordinal)
    {
        "properties",
        "$ref",
        "allOf",
        "anyOf",
        "oneOf",
        "not",
        "type",
        "required",
        "additionalProperties",
        "unevaluatedProperties",
        "minProperties",
        "maxProperties",
        "dependentRequired",
        "dependentSchemas",
        "patternProperties",
        "propertyNames",
        "if",
        "const",
        "enum",
    };

    /// <summary>
    /// Initializes a new <see cref="PayloadValidator"/> for <paramref name="catalog"/> and optional validation configuration.
    /// </summary>
    public PayloadValidator(A2uiCatalog catalog, ValidationConfig? config = null)
    {
        Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        Config = config;
    }

    /// <summary>Gets the catalog against which payloads are validated.</summary>
    public A2uiCatalog Catalog { get; }

    /// <summary>Gets the optional validation configuration.</summary>
    public ValidationConfig? Config { get; }

    /// <summary>
    /// Converts a dot/bracket-notation validation path into an RFC 6901 JSON Pointer.
    /// </summary>
    public static string ToJsonPointer(string? dotPath)
    {
        if (string.IsNullOrEmpty(dotPath))
        {
            return string.Empty;
        }

        if (dotPath.StartsWith('/') && !dotPath.StartsWith("/messages/", StringComparison.Ordinal) && !dotPath.StartsWith("/messages.", StringComparison.Ordinal))
        {
            return BracketIndexRegex.Replace(dotPath, "/$1");
        }

        var normalized = BracketIndexRegex.Replace(dotPath, ".$1");
        if (normalized.StartsWith('/'))
        {
            normalized = normalized.TrimStart('/').Replace('/', '.');
        }

        var segments = normalized.Split('.', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (segments.Count > 0 && segments[0] == "messages")
        {
            segments.RemoveAt(0);
            if (segments.Count > 0 && segments[0].All(char.IsAsciiDigit))
            {
                segments.RemoveAt(0);
            }
        }

        if (segments.Count > 0 && EnvelopeActionKeys.Contains(segments[0]))
        {
            segments.RemoveAt(0);
        }

        if (segments.Count == 0)
        {
            return string.Empty;
        }

        var escaped = segments.Select(s => s.Replace("~", "~0").Replace("/", "~1"));
        return "/" + string.Join("/", escaped);
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="name"/> denotes an A2UI system function (prefixed with <c>@</c>).
    /// </summary>
    public static bool IsSystemFunctionName(string? name) =>
        !string.IsNullOrEmpty(name) && name.StartsWith('@');

    /// <summary>
    /// Validates that single-<c>@</c> directive keys in <paramref name="keys"/> are recognized for <paramref name="version"/>.
    /// </summary>
    public static void ValidateReservedDirectives(IEnumerable<string> keys, A2uiVersion version)
    {
        if (version != A2uiVersion.V10)
        {
            return;
        }

        foreach (var k in keys)
        {
            // A doubled '@' prefix escapes a literal '@' key ('@@path' is the plain key
            // '@path'), so only a single '@' names a reserved directive.
            if (k.StartsWith('@') && !k.StartsWith("@@", StringComparison.Ordinal) && !AllowedV10Directives.Contains(k))
            {
                var msg = $"Unrecognized reserved key '{k}'. The '@' prefix is reserved for A2UI system directives.";
                throw new A2uiValidationError(
                    msg,
                    details: [new A2uiErrorDetail($"/{k}", "INVALID_RESERVED_KEY", msg)],
                    code: "INVALID_RESERVED_KEY",
                    path: $"/{k}");
            }
        }
    }

    /// <summary>
    /// Verifies that the renderer is permitted to invoke function <paramref name="name"/> in <paramref name="catalog"/>.
    /// </summary>
    public static void CheckRendererMayCall(A2uiCatalog catalog, string name)
    {
        if (catalog.Version != A2uiVersion.V10)
        {
            return;
        }

        var fn = catalog.GetFunction(name);
        if (fn?.AllowedCallers != "agentOnly")
        {
            return;
        }

        var message = $"Function '{name}' cannot be called by renderer (allowedCallers is agentOnly).";
        throw new A2uiValidationError(
            message,
            details: [new A2uiErrorDetail($"functions.{name}", "invalid_function_call", message)]);
    }

    /// <summary>
    /// Determines whether a nested function call targeting <paramref name="callCatalogId"/> executes in <paramref name="catalogId"/>.
    /// </summary>
    public static bool NestedCallRunsInCatalog(
        string? callCatalogId,
        string? catalogId,
        bool catalogIsDefault)
    {
        if (callCatalogId is null)
        {
            return catalogIsDefault;
        }

        return callCatalogId == catalogId;
    }

    /// <summary>
    /// Rebases validation error detail paths from a function declaration onto a call site path.
    /// </summary>
    public static List<A2uiErrorDetail> RebaseFunctionErrorDetails(
        A2uiValidationError error,
        string fnName,
        string callPath,
        string fallbackCode = "invalid_function_call")
    {
        var fnPrefix = $"functions.{fnName}";
        var details = error.Details.Count > 0
            ? error.Details
            : [new A2uiErrorDetail(fnPrefix, fallbackCode, error.Message)];

        var rebased = new List<A2uiErrorDetail>(details.Count);
        foreach (var detail in details)
        {
            string detailPath;
            if (detail.Path == fnPrefix)
            {
                detailPath = callPath;
            }
            else if (detail.Path.StartsWith($"{fnPrefix}.", StringComparison.Ordinal))
            {
                detailPath = $"{callPath}.args{detail.Path[fnPrefix.Length..]}";
            }
            else
            {
                detailPath = $"{callPath}.{detail.Path}";
            }

            rebased.Add(new A2uiErrorDetail(detailPath, detail.Code, detail.Message, detail.SurfaceId));
        }

        return rebased;
    }

    private static readonly string[] ComponentAtMixinKeys =
    [
        "@metadata",
        "@catalogId",
        "@accessibility",
        "@checks",
    ];

    private static readonly (string BareKey, string AtKey)[] ComponentEnvelopeKeyPairs =
    [
        ("metadata", "@metadata"),
        ("catalogId", "@catalogId"),
        ("accessibility", "@accessibility"),
        ("checks", "@checks"),
    ];

    /// <summary>
    /// Validates a single component JSON object against the catalog schema and throws <see cref="A2uiValidationError"/> on failure.
    /// </summary>
    public void ValidateComponent(
        JsonObject comp,
        int? componentIndex = null,
        string? surfaceId = null)
    {
        var allowUnknown = Config?.AllowUnknownElements ?? false;
        var errors = new List<A2uiErrorDetail>();

        var compId = TryGetStringProperty(comp, "id");
        var compType = TryGetStringProperty(comp, "component");
        var atLeastV10 = Catalog.Version == A2uiVersion.V10;

        if (atLeastV10)
        {
            ValidateComponentIdentifiers(compId, compType, surfaceId, errors);
        }

        ComponentApi? targetComp = !string.IsNullOrEmpty(compType) ? Catalog.GetComponent(compType) : null;
        var customProps = atLeastV10 && !string.IsNullOrEmpty(compType)
            ? Catalog.GetCustomEnvelopeProperties(compType)
            : new HashSet<string>(StringComparer.Ordinal);

        var (protoCatKey, compCatalogIdNode) = atLeastV10
            ? ResolveEnvelopeProperty(comp, "@catalogId", "catalogId", customProps)
            : (null, null);

        if (targetComp is null)
        {
            ValidateUnknownComponent(comp, compId, compType, compCatalogIdNode, customProps, allowUnknown, componentIndex, surfaceId, errors);
            return;
        }

        var compForSchema = (JsonObject)comp.DeepClone();
        if (!atLeastV10)
        {
            StripPreV10AtKeys(comp, compForSchema, compId, compType!, allowUnknown, surfaceId, errors);
        }
        else
        {
            ValidateAndStripV10Envelope(
                comp,
                compForSchema,
                compId,
                compType!,
                customProps,
                protoCatKey,
                compCatalogIdNode,
                allowUnknown,
                surfaceId,
                errors);
        }

        ValidateDictComponent(targetComp, compForSchema, compId, allowUnknown, errors);
        ValidateNestedFunctions(
            compId ?? "unknown",
            compCatalogIdNode,
            comp,
            string.Empty,
            errors,
            customProps);

        if (errors.Count > 0)
        {
            RaiseComponentValidationErrors(errors, compId, componentIndex, surfaceId, compType);
        }
    }

    private static string? TryGetStringProperty(JsonObject obj, string key) =>
        obj[key] is JsonValue val && val.TryGetValue<string>(out var str) ? str : null;

    private static (string? Key, JsonNode? Value) ResolveEnvelopeProperty(
        JsonObject comp,
        string atKey,
        string bareKey,
        IReadOnlySet<string> customProps)
    {
        if (comp.ContainsKey(atKey))
        {
            return (atKey, comp[atKey]);
        }

        if (comp.ContainsKey(bareKey) && !customProps.Contains(bareKey))
        {
            return (bareKey, comp[bareKey]);
        }

        return (null, null);
    }

    private static void ValidateComponentIdentifiers(
        string? compId,
        string? compType,
        string? surfaceId,
        List<A2uiErrorDetail> errors)
    {
        if (!string.IsNullOrEmpty(compId) && !Uax31.IsValidIdentifier(compId))
        {
            errors.Add(new A2uiErrorDetail(
                $"components.{compId}.id",
                "invalid_identifier",
                $"Component id '{compId}' must be a valid UAX #31 identifier",
                surfaceId));
        }

        if (!string.IsNullOrEmpty(compType) && !Uax31.IsValidIdentifier(compType))
        {
            errors.Add(new A2uiErrorDetail(
                $"components.{compId ?? "unknown"}.component",
                "invalid_identifier",
                $"Component type '{compType}' must be a valid UAX #31 identifier",
                surfaceId));
        }
    }

    private void ValidateUnknownComponent(
        JsonObject comp,
        string? compId,
        string? compType,
        JsonNode? compCatalogIdNode,
        IReadOnlySet<string> customProps,
        bool allowUnknown,
        int? componentIndex,
        string? surfaceId,
        List<A2uiErrorDetail> errors)
    {
        if (!allowUnknown)
        {
            errors.Add(new A2uiErrorDetail(
                $"components.{compId ?? "unknown"}.component",
                "unrecognized_component",
                $"Unrecognized component type '{compType}'",
                surfaceId));
        }

        ValidateNestedFunctions(
            compId ?? "unknown",
            compCatalogIdNode,
            comp,
            string.Empty,
            errors,
            customProps);

        if (errors.Count > 0)
        {
            RaiseComponentValidationErrors(errors, compId, componentIndex, surfaceId);
        }
    }

    private void StripPreV10AtKeys(
        JsonObject comp,
        JsonObject compForSchema,
        string? compId,
        string compType,
        bool allowUnknown,
        string? surfaceId,
        List<A2uiErrorDetail> errors)
    {
        var declaredProps = Catalog.GetDeclaredComponentProperties(compType);
        foreach (var atKey in ComponentAtMixinKeys)
        {
            if (!comp.ContainsKey(atKey) || declaredProps.Contains(atKey))
            {
                continue;
            }

            compForSchema.Remove(atKey);
            if (!allowUnknown)
            {
                errors.Add(new A2uiErrorDetail(
                    $"components.{compId ?? "unknown"}.{atKey}",
                    "extra_field",
                    $"Additional properties are not allowed ('{atKey}' was unexpected)",
                    surfaceId));
            }
        }
    }

    private void ValidateAndStripV10Envelope(
        JsonObject comp,
        JsonObject compForSchema,
        string? compId,
        string compType,
        IReadOnlySet<string> customProps,
        string? protoCatKey,
        JsonNode? compCatalogIdNode,
        bool allowUnknown,
        string? surfaceId,
        List<A2uiErrorDetail> errors)
    {
        ValidateEnvelopeKeyConflicts(comp, compId, customProps, surfaceId, errors);

        var compCatalogIdStr = compCatalogIdNode is JsonValue cidVal && cidVal.TryGetValue<string>(out var cidS)
            ? cidS
            : null;
        if (protoCatKey is not null && compCatalogIdStr is null)
        {
            errors.Add(new A2uiErrorDetail(
                $"components.{compId ?? "unknown"}.{protoCatKey}",
                "type_mismatch",
                $"'{protoCatKey}' must be a string",
                surfaceId));
        }

        ValidateV10MetadataEnvelope(comp, compId, customProps, surfaceId, errors);
        ValidateV10ChecksEnvelope(comp, compId, compType, customProps, allowUnknown, surfaceId, errors);
        StripV10EnvelopeKeys(compForSchema, customProps);
    }

    private static void ValidateEnvelopeKeyConflicts(
        JsonObject comp,
        string? compId,
        IReadOnlySet<string> customProps,
        string? surfaceId,
        List<A2uiErrorDetail> errors)
    {
        foreach (var (bareKey, atKey) in ComponentEnvelopeKeyPairs)
        {
            if (comp.ContainsKey(atKey) && comp.ContainsKey(bareKey) && !customProps.Contains(bareKey))
            {
                errors.Add(new A2uiErrorDetail(
                    $"components.{compId ?? "unknown"}.{atKey}",
                    "conflicting_properties",
                    $"Component '{compId}' cannot specify both '{atKey}' and legacy '{bareKey}'.",
                    surfaceId));
            }
        }
    }

    private static void ValidateV10MetadataEnvelope(
        JsonObject comp,
        string? compId,
        IReadOnlySet<string> customProps,
        string? surfaceId,
        List<A2uiErrorDetail> errors)
    {
        var (protoMetaKey, protoMetaVal) = ResolveEnvelopeProperty(comp, "@metadata", "metadata", customProps);
        if (protoMetaKey is null)
        {
            return;
        }

        if (protoMetaVal is null)
        {
            errors.Add(new A2uiErrorDetail(
                $"components.{compId ?? "unknown"}.{protoMetaKey}",
                "type_mismatch",
                $"'{protoMetaKey}' must be an object",
                surfaceId));
            return;
        }

        try
        {
            Uax31.ValidateMetadata(protoMetaVal, $"component '{compId ?? "unknown"}' metadata");
        }
        catch (A2uiValidationError ex)
        {
            var metaErrPath = ex.Message.Contains(".extensions", StringComparison.Ordinal)
                ? $"components.{compId ?? "unknown"}.{protoMetaKey}.extensions"
                : $"components.{compId ?? "unknown"}.{protoMetaKey}";
            errors.Add(new A2uiErrorDetail(
                metaErrPath,
                "invalid_metadata",
                ex.Message,
                surfaceId));
        }
    }

    private void ValidateV10ChecksEnvelope(
        JsonObject comp,
        string? compId,
        string compType,
        IReadOnlySet<string> customProps,
        bool allowUnknown,
        string? surfaceId,
        List<A2uiErrorDetail> errors)
    {
        var (protoChecksKey, protoChecksVal) = ResolveEnvelopeProperty(comp, "@checks", "checks", customProps);
        if (protoChecksKey is null)
        {
            return;
        }

        if (!Catalog.IsComponentCheckable(compType))
        {
            if (!allowUnknown)
            {
                errors.Add(new A2uiErrorDetail(
                    $"components.{compId ?? "unknown"}.{protoChecksKey}",
                    "extra_field",
                    $"Additional properties are not allowed ('{protoChecksKey}' was unexpected)",
                    surfaceId));
            }

            return;
        }

        ValidateChecksProperty(protoChecksVal, compId ?? "unknown", protoChecksKey, allowUnknown, surfaceId, errors);
    }

    private static void StripV10EnvelopeKeys(JsonObject compForSchema, IReadOnlySet<string> customProps)
    {
        foreach (var (bareKey, atKey) in ComponentEnvelopeKeyPairs)
        {
            compForSchema.Remove(atKey);
            if (!customProps.Contains(bareKey))
            {
                compForSchema.Remove(bareKey);
            }
        }
    }

    private void ValidateChecksProperty(
        JsonNode? checksVal,
        string compId,
        string protoChecksKey,
        bool allowUnknown,
        string? surfaceId,
        List<A2uiErrorDetail> errors)
    {
        if (checksVal is not JsonArray checksArr)
        {
            errors.Add(new A2uiErrorDetail(
                $"components.{compId}.{protoChecksKey}",
                "type_mismatch",
                $"'{protoChecksKey}' must be an array",
                surfaceId));
            return;
        }

        for (var i = 0; i < checksArr.Count; i++)
        {
            if (checksArr[i] is not JsonObject ruleObj)
            {
                errors.Add(new A2uiErrorDetail(
                    $"components.{compId}.{protoChecksKey}.{i}",
                    "type_mismatch",
                    "CheckRule must be an object",
                    surfaceId));
                continue;
            }

            if (!ruleObj.ContainsKey("condition"))
            {
                errors.Add(new A2uiErrorDetail(
                    $"components.{compId}.{protoChecksKey}.{i}",
                    "missing_field",
                    "'condition' is a required property",
                    surfaceId));
            }

            if (!ruleObj.ContainsKey("message"))
            {
                errors.Add(new A2uiErrorDetail(
                    $"components.{compId}.{protoChecksKey}.{i}",
                    "missing_field",
                    "'message' is a required property",
                    surfaceId));
            }
            else if (ruleObj["message"] is not JsonValue mv || !mv.TryGetValue<string>(out _))
            {
                errors.Add(new A2uiErrorDetail(
                    $"components.{compId}.{protoChecksKey}.{i}.message",
                    "type_mismatch",
                    "'message' must be a string",
                    surfaceId));
            }

            if (!allowUnknown)
            {
                foreach (var kv in ruleObj)
                {
                    if (kv.Key is not ("condition" or "message"))
                    {
                        errors.Add(new A2uiErrorDetail(
                            $"components.{compId}.{protoChecksKey}.{i}",
                            "extra_field",
                            $"Additional properties are not allowed ('{kv.Key}' was unexpected)",
                            surfaceId));
                    }
                }
            }
        }
    }

    private void ValidateDictComponent(
        ComponentApi targetComp,
        JsonObject compForSchema,
        string? compId,
        bool allowUnknown,
        List<A2uiErrorDetail> errors)
    {
        var baseSchema = Catalog.ValidationSchema;
        var rawCompSchema = Catalog.ResolvedComponentSchema(targetComp.Name)
            ?? targetComp.Schema;
        var compSchema = (JsonObject)rawCompSchema.DeepClone();
        if (Catalog.Version >= A2uiVersion.V10 && Config?.StrictIntegrity == true)
        {
            compSchema["additionalProperties"] = false;
        }

        var defs = baseSchema["$defs"] is JsonObject bd ? (JsonObject)bd.DeepClone() : new JsonObject();
        var mixinVersion = Catalog.Version == A2uiVersion.V08 ? A2uiVersion.V09 : Catalog.Version;
        if (mixinVersion.CommonTypesSchemaFile() is { } ctFile)
        {
            var rawCommon = SchemaResourceLoader.LoadFromBundledResource(mixinVersion.Value(), ctFile);
            if (rawCommon["$defs"] is JsonObject ctDefs)
            {
                foreach (var mixinName in new[] { "ComponentCommon", "Checkable" })
                {
                    if (!defs.ContainsKey(mixinName) && ctDefs[mixinName] is { } mixinNode)
                    {
                        defs[mixinName] = A2uiCatalog.NormalizeExternalSchemaRefs(mixinNode.DeepClone());
                    }
                }
            }
        }

        if (Catalog.Version == A2uiVersion.V10)
        {
            defs["FunctionCall"] = BuildV10FunctionCallEnvelopeSchema();
        }
        else if (Catalog.Version is A2uiVersion.V09 or A2uiVersion.V091)
        {
            defs["FunctionCall"] = BuildV09FunctionCallEnvelopeSchema();
        }

        if (compSchema["$defs"] is JsonObject localCompDefs)
        {
            foreach (var kv in localCompDefs)
            {
                if (!defs.ContainsKey(kv.Key))
                {
                    defs[kv.Key] = kv.Value?.DeepClone();
                }
            }
        }

        var rootSchema = new JsonObject
        {
            ["$schema"] = JsonSchemaDraft202012,
            ["$defs"] = defs,
        };
        if (baseSchema["components"] is JsonObject bc)
        {
            rootSchema["components"] = bc.DeepClone();
        }

        if (baseSchema["functions"] is JsonObject bf)
        {
            rootSchema["functions"] = bf.DeepClone();
        }

        var props = (JsonObject)compForSchema.DeepClone();
        var envelopeKeys = Catalog.Version == A2uiVersion.V10
            ? new[] { "id", "component", "catalogId", "metadata" }
            : new[] { "id", "component" };

        var reqFields = compSchema["required"] is JsonArray reqArr
            ? reqArr.OfType<JsonValue>().Select(v => v.TryGetValue<string>(out var s) ? s : "").ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);

        foreach (var key in envelopeKeys)
        {
            if (!props.ContainsKey(key) || SchemaHasProperty(compSchema, key, rootSchema) || reqFields.Contains(key))
            {
                continue;
            }

            var val = props[key];
            props.Remove(key);
            if (key == "catalogId" && (val is not JsonValue cv || !cv.TryGetValue<string>(out _)))
            {
                errors.Add(new A2uiErrorDetail(
                    $"components.{compId ?? "unknown"}.catalogId",
                    "type_mismatch",
                    "'catalogId' must be a string"));
            }
        }

        var schemaErrors = JsonSchemaEvaluator.Validate(
            props,
            compSchema,
            rootSchema,
            $"components.{compId ?? "unknown"}",
            allowUnknown);
        errors.AddRange(schemaErrors);
    }

    private void ValidateNestedFunctions(
        string compId,
        JsonNode? compCatalogIdNode,
        JsonNode? val,
        string path,
        List<A2uiErrorDetail> errors,
        IReadOnlySet<string> customProps)
    {
        if (val is JsonObject obj)
        {
            ValidateNestedObjectFunctions(compId, compCatalogIdNode, obj, path, errors, customProps);
        }
        else if (val is JsonArray arr)
        {
            for (var idx = 0; idx < arr.Count; idx++)
            {
                var childPath = string.IsNullOrEmpty(path) ? idx.ToString() : $"{path}.{idx}";
                ValidateNestedFunctions(compId, compCatalogIdNode, arr[idx], childPath, errors, customProps);
            }
        }
    }

    private void ValidateNestedObjectFunctions(
        string compId,
        JsonNode? compCatalogIdNode,
        JsonObject obj,
        string path,
        List<A2uiErrorDetail> errors,
        IReadOnlySet<string> customProps)
    {
        var atLeastV10 = Catalog.Version == A2uiVersion.V10;
        var callPath = string.IsNullOrEmpty(path)
            ? $"components.{compId}"
            : $"components.{compId}.{path}";

        if (atLeastV10)
        {
            ValidateNestedReservedDirectives(obj, path, callPath, errors);
        }

        var fnName = TryExtractNestedFunctionName(obj, atLeastV10);
        if (fnName is not null && (atLeastV10 || fnName.Length > 0))
        {
            ValidateNestedCall(fnName, obj, callPath, compCatalogIdNode, atLeastV10, errors);
        }

        foreach (var kv in obj)
        {
            if (ShouldSkipNestedTraversalKey(kv.Key, path, atLeastV10, customProps))
            {
                continue;
            }

            var childPath = string.IsNullOrEmpty(path) ? kv.Key : $"{path}.{kv.Key}";
            ValidateNestedFunctions(compId, compCatalogIdNode, kv.Value, childPath, errors, customProps);
        }
    }

    private void ValidateNestedReservedDirectives(
        JsonObject obj,
        string path,
        string callPath,
        List<A2uiErrorDetail> errors)
    {
        var keysToCheck = string.IsNullOrEmpty(path)
            ? obj.Select(kv => kv.Key).Where(k => k is not ("@metadata" or "@catalogId" or "@accessibility" or "@checks"))
            : obj.Select(kv => kv.Key);
        try
        {
            ValidateReservedDirectives(keysToCheck, Catalog.Version);
        }
        catch (A2uiValidationError ex)
        {
            errors.Add(new A2uiErrorDetail(
                callPath,
                ex.Code ?? "INVALID_RESERVED_KEY",
                ex.Message));
        }
    }

    private static string? TryExtractNestedFunctionName(JsonObject obj, bool atLeastV10)
    {
        if (atLeastV10)
        {
            return obj.TryGetPropertyValue("@call", out var callNode) &&
                   callNode is JsonValue cv &&
                   cv.TryGetValue<string>(out var cs)
                ? cs
                : null;
        }

        if (TryGetNonEmptyStringProperty(obj, "call", out var legacyCall))
        {
            return legacyCall;
        }

        return TryGetNonEmptyStringProperty(obj, "function", out var legacyFn)
            ? legacyFn
            : null;
    }

    private static bool TryGetNonEmptyStringProperty(JsonObject obj, string key, out string value)
    {
        if (obj.TryGetPropertyValue(key, out var node) &&
            node is JsonValue jv &&
            jv.TryGetValue<string>(out var str) &&
            !string.IsNullOrEmpty(str))
        {
            value = str;
            return true;
        }

        value = null!;
        return false;
    }

    private static bool ShouldSkipNestedTraversalKey(
        string key,
        string path,
        bool atLeastV10,
        IReadOnlySet<string> customProps)
    {
        if (key is "id" or "component")
        {
            return true;
        }

        if (!string.IsNullOrEmpty(path) || !atLeastV10)
        {
            return false;
        }

        return key is "@catalogId" or "@metadata" ||
               (key == "catalogId" && !customProps.Contains("catalogId")) ||
               (key == "metadata" && !customProps.Contains("metadata"));
    }

    private void ValidateNestedCall(
        string fnName,
        JsonObject call,
        string callPath,
        JsonNode? compCatalogIdNode,
        bool atLeastV10,
        List<A2uiErrorDetail> errors)
    {
        call.TryGetPropertyValue("args", out var fnArgs);
        if (atLeastV10 && IsSystemFunctionName(fnName))
        {
            if (call.ContainsKey("catalogId"))
            {
                errors.Add(new A2uiErrorDetail(
                    $"{callPath}.catalogId",
                    "extra_field",
                    $"System function '{fnName}' belongs to no catalog and must not name a catalogId"));
            }

            try
            {
                ValidateSystemFunction(fnName, fnArgs, Catalog.Version, Config);
            }
            catch (A2uiValidationError ex)
            {
                errors.AddRange(RebaseFunctionErrorDetails(ex, fnName, callPath, "invalid_function_call"));
            }

            return;
        }

        bool fullCheck;
        if (atLeastV10)
        {
            if (call.TryGetPropertyValue("catalogId", out var catIdNode) && catIdNode is not null)
            {
                if (catIdNode is not JsonValue cv || !cv.TryGetValue<string>(out var callCatId))
                {
                    errors.Add(new A2uiErrorDetail(
                        $"{callPath}.catalogId",
                        "type_mismatch",
                        "'catalogId' must be a string"));
                    fullCheck = false;
                }
                else
                {
                    fullCheck = NestedCallRunsInCatalog(
                        callCatId,
                        Catalog.CatalogId,
                        catalogIsDefault: compCatalogIdNode is null);
                }
            }
            else
            {
                fullCheck = NestedCallRunsInCatalog(
                    null,
                    Catalog.CatalogId,
                    catalogIsDefault: compCatalogIdNode is null);
            }
        }
        else
        {
            fullCheck = true;
        }

        try
        {
            if (fullCheck)
            {
                CheckRendererMayCall(Catalog, fnName);
                ValidateFunction(fnName, fnArgs);
            }
            else
            {
                ValidateFunctionIdentifiers(fnName, fnArgs);
            }
        }
        catch (A2uiValidationError ex)
        {
            errors.AddRange(RebaseFunctionErrorDetails(
                ex,
                fnName,
                callPath,
                fullCheck ? "invalid_function_call" : "invalid_identifier"));
        }

        CheckPreV10ReturnType(fnName, call, callPath, atLeastV10, fullCheck, errors);
    }

    private void CheckPreV10ReturnType(
        string fnName,
        JsonObject call,
        string callPath,
        bool atLeastV10,
        bool fullCheck,
        List<A2uiErrorDetail> errors)
    {
        if (atLeastV10 || !fullCheck || !call.TryGetPropertyValue("returnType", out var rtNode) || rtNode is null)
        {
            return;
        }

        var fnDef = Catalog.GetFunction(fnName);
        var expectedRt = fnDef?.ReturnType;
        var actualRt = rtNode is JsonValue rv && rv.TryGetValue<string>(out var rts) ? rts : rtNode.ToJsonString();
        if (!string.IsNullOrEmpty(expectedRt) && expectedRt != "any" && actualRt != expectedRt)
        {
            errors.Add(new A2uiErrorDetail(
                $"{callPath}.returnType",
                "invalid_function_call",
                $"Function '{fnName}' expects returnType '{expectedRt}', got '{actualRt}'"));
        }
    }

    /// <summary>
    /// Validates UAX #31 identifier compliance for function name <paramref name="name"/> and argument keys in <paramref name="args"/>.
    /// </summary>
    public void ValidateFunctionIdentifiers(string name, JsonNode? args)
    {
        if (Catalog.Version != A2uiVersion.V10)
        {
            return;
        }

        if (!Uax31.IsValidIdentifier(name, allowLeadingAt: true))
        {
            var msg = $"Function name '{name}' must be a valid UAX #31 identifier";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail($"functions.{name}", "invalid_identifier", msg)]);
        }

        if (args is not null && args is not JsonObject)
        {
            throw NonObjectArgsError(name);
        }

        if (args is JsonObject argsObj)
        {
            foreach (var kv in argsObj)
            {
                if (!Uax31.IsValidIdentifier(kv.Key))
                {
                    var msg = $"Function argument '{kv.Key}' in function '{name}' must be a valid UAX #31 identifier";
                    throw new A2uiValidationError(
                        msg,
                        details: [new A2uiErrorDetail($"functions.{name}.{kv.Key}", "invalid_identifier", msg)]);
                }
            }
        }
    }

    /// <summary>
    /// Validates a function call arguments payload against its catalog or system function schema and returns normalized arguments.
    /// </summary>
    public JsonObject ValidateFunction(string name, JsonNode? args = null)
    {
        var allowUnknown = Config?.AllowUnknownElements ?? false;

        JsonObject normArgs;
        if (args is null)
        {
            normArgs = new JsonObject();
        }
        else if (args is JsonObject obj)
        {
            normArgs = (JsonObject)obj.DeepClone();
        }
        else
        {
            throw NonObjectArgsError(name);
        }

        if (normArgs.Count > MaxFunctionCallArgs)
        {
            var msg = $"Function call '{name}' exceeds maximum allowed arguments count ({MaxFunctionCallArgs})";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail($"functions.{name}", "too_many_arguments", msg)]);
        }

        ValidateFunctionIdentifiers(name, normArgs);

        var fnDef = Catalog.GetFunction(name);
        var baseSchema = Catalog.ValidationSchema;
        var fnSchema = Catalog.ResolvedFunctionSchema(name);

        if (fnDef is null && fnSchema is null && name.StartsWith('@'))
        {
            return ValidateSystemFunction(name, normArgs, Catalog.Version, Config);
        }

        if (fnDef is null && fnSchema is null)
        {
            if (!allowUnknown)
            {
                var msg = $"Unrecognized function '{name}'";
                throw new A2uiValidationError(
                    msg,
                    details: [new A2uiErrorDetail($"functions.{name}", "unrecognized_function", msg)]);
            }

            return normArgs;
        }

        if (fnSchema is not null)
        {
            return ValidateDictFunction(fnSchema, baseSchema, name, normArgs, allowUnknown);
        }

        return normArgs;
    }

    /// <summary>
    /// Validates arguments for a built-in A2UI system function (such as <c>@index</c>) and returns normalized arguments.
    /// </summary>
    public static JsonObject ValidateSystemFunction(
        string name,
        JsonNode? args,
        A2uiVersion version,
        ValidationConfig? config = null)
    {
        var allowUnknown = config?.AllowUnknownElements ?? false;
        if (args is not null && args is not JsonObject)
        {
            throw NonObjectArgsError(name);
        }

        var normArgs = args is JsonObject obj ? (JsonObject)obj.DeepClone() : new JsonObject();
        if (version == A2uiVersion.V10 && name == "@index")
        {
            var schema = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["offset"] = new JsonObject { ["type"] = "integer", ["default"] = 0 },
                },
                ["additionalProperties"] = false,
            };
            var errs = JsonSchemaEvaluator.Validate(normArgs, schema, schema, $"functions.{name}", allowUnknown);
            if (errs.Count > 0)
            {
                var summary = string.Join("\n", errs.Select(d => $"{d.Path}: {d.Message}"));
                throw new A2uiValidationError(summary, details: errs);
            }

            if (!normArgs.ContainsKey("offset"))
            {
                normArgs["offset"] = 0;
            }

            return normArgs;
        }

        if (!allowUnknown)
        {
            var msg = $"Unrecognized function '{name}'";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail($"functions.{name}", "unrecognized_function", msg)]);
        }

        return normArgs;
    }

    private JsonObject ValidateDictFunction(
        JsonObject fnSchema,
        JsonObject baseSchema,
        string name,
        JsonObject args,
        bool allowUnknown)
    {
        var defs = new JsonObject();
        if (baseSchema["$defs"] is JsonObject baseDefs)
        {
            foreach (var kv in baseDefs)
            {
                defs[kv.Key] = kv.Value?.DeepClone();
            }
        }

        if (fnSchema["$defs"] is JsonObject fnDefs)
        {
            foreach (var kv in fnDefs)
            {
                defs[kv.Key] = kv.Value?.DeepClone();
            }
        }

        if (Catalog.Version == A2uiVersion.V10)
        {
            defs["FunctionCall"] = BuildV10FunctionCallEnvelopeSchema();
        }
        else if (Catalog.Version is A2uiVersion.V09 or A2uiVersion.V091)
        {
            defs["FunctionCall"] = BuildV09FunctionCallEnvelopeSchema();
        }

        var paramSchema = ExtractRawParamSchema(fnSchema, defs);
        if (paramSchema is null)
        {
            return args;
        }

        if (baseSchema["functions"] is JsonObject bf && !paramSchema.ContainsKey("functions"))
        {
            paramSchema["functions"] = bf.DeepClone();
        }

        if (baseSchema["components"] is JsonObject bc && !paramSchema.ContainsKey("components"))
        {
            paramSchema["components"] = bc.DeepClone();
        }

        var errs = JsonSchemaEvaluator.Validate(args, paramSchema, paramSchema, $"functions.{name}", allowUnknown);
        if (errs.Count > 0)
        {
            var summary = string.Join("\n", errs.Select(d => $"{d.Path}: {d.Message}"));
            throw new A2uiValidationError(summary, details: errs);
        }

        return args;
    }

    private static JsonObject? ExtractRawParamSchema(JsonObject fnSchema, JsonObject defs)
    {
        if (fnSchema["parameters"] is JsonObject parametersObj)
        {
            var schema = new JsonObject
            {
                ["$schema"] = JsonSchemaDraft202012,
                ["$defs"] = defs.DeepClone(),
                ["type"] = "object",
                ["properties"] = parametersObj.DeepClone(),
            };
            if (fnSchema["required"] is JsonArray reqArr)
            {
                schema["required"] = reqArr.DeepClone();
            }

            if (fnSchema.TryGetPropertyValue("additionalProperties", out var addProps))
            {
                schema["additionalProperties"] = addProps?.DeepClone();
            }

            return schema;
        }

        if (fnSchema["properties"] is JsonObject props &&
            (props.ContainsKey("@call") || props.ContainsKey("call")))
        {
            if (props["args"] is JsonObject argsSchema)
            {
                var merged = (JsonObject)argsSchema.DeepClone();
                var mergedDefs = (JsonObject)defs.DeepClone();
                if (argsSchema["$defs"] is JsonObject argsDefs)
                {
                    foreach (var kv in argsDefs)
                    {
                        mergedDefs[kv.Key] = kv.Value?.DeepClone();
                    }
                }

                merged["$schema"] = JsonSchemaDraft202012;
                merged["$defs"] = mergedDefs;
                return merged;
            }

            return null;
        }

        if (fnSchema["args"] is JsonObject directArgs && fnSchema["properties"] is not JsonObject)
        {
            var merged = (JsonObject)directArgs.DeepClone();
            var mergedDefs = (JsonObject)defs.DeepClone();
            if (directArgs["$defs"] is JsonObject argsDefs)
            {
                foreach (var kv in argsDefs)
                {
                    mergedDefs[kv.Key] = kv.Value?.DeepClone();
                }
            }

            merged["$schema"] = JsonSchemaDraft202012;
            merged["$defs"] = mergedDefs;
            return merged;
        }

        if (fnSchema.Any(kv => ParamSchemaKeywords.Contains(kv.Key)))
        {
            var merged = (JsonObject)fnSchema.DeepClone();
            if (!merged.ContainsKey("type") &&
                !merged.ContainsKey("$ref") &&
                !merged.ContainsKey("allOf") &&
                !merged.ContainsKey("anyOf") &&
                !merged.ContainsKey("oneOf") &&
                !merged.ContainsKey("not"))
            {
                merged["type"] = "object";
            }

            merged["$schema"] = JsonSchemaDraft202012;
            merged["$defs"] = defs.DeepClone();
            return merged;
        }

        return null;
    }

    /// <summary>
    /// Validates a surface theme payload against the catalog theme schema.
    /// </summary>
    public void ValidateTheme(JsonNode? themeNode, string? surfaceId = null)
    {
        if (themeNode is not JsonObject theme)
        {
            const string msg = "Theme payload must be an object";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail("/theme", "type_mismatch", msg, surfaceId)],
                path: "/theme",
                surfaceId: surfaceId);
        }

        var baseSchema = Catalog.ValidationSchema;
        var defs = baseSchema["$defs"] is JsonObject bd ? (JsonObject)bd.DeepClone() : new JsonObject();
        var themeSchema = defs["theme"] as JsonObject ?? ( Catalog.ThemeSchema.Count > 0 ? Catalog.ThemeSchema : null);
        if (themeSchema is null || themeSchema.Count == 0)
        {
            return;
        }

        var fullThemeSchema = (JsonObject)themeSchema.DeepClone();
        fullThemeSchema["$schema"] = JsonSchemaDraft202012;
        fullThemeSchema["$defs"] = defs;
        if (baseSchema["functions"] is JsonObject bf && !fullThemeSchema.ContainsKey("functions"))
        {
            fullThemeSchema["functions"] = bf.DeepClone();
        }

        if (baseSchema["components"] is JsonObject bc && !fullThemeSchema.ContainsKey("components"))
        {
            fullThemeSchema["components"] = bc.DeepClone();
        }

        var errs = JsonSchemaEvaluator.Validate(theme, fullThemeSchema, fullThemeSchema, string.Empty);
        if (errs.Count > 0)
        {
            var firstProp = errs[0].Path;
            var errPtr = string.IsNullOrEmpty(firstProp) || firstProp == "theme"
                ? "/theme"
                : $"/theme/{ToJsonPointer(firstProp).TrimStart('/')}";
            var details = errs.Select(e =>
            {
                var p = string.IsNullOrEmpty(e.Path) || e.Path == "theme"
                    ? "/theme"
                    : $"/theme/{ToJsonPointer(e.Path).TrimStart('/')}";
                return new A2uiErrorDetail(p, e.Code, e.Message, surfaceId);
            }).ToList();
            var summary = string.Join("\n", details.Select(d => $"{d.Path}: {d.Message}"));
            throw new A2uiValidationError(summary, details: details, path: errPtr, surfaceId: surfaceId);
        }
    }

    private static void RaiseComponentValidationErrors(
        List<A2uiErrorDetail> errors,
        string? compId,
        int? componentIndex,
        string? surfaceId,
        string? compType = null)
    {
        errors = errors
            .Select(d => new A2uiErrorDetail(
                ResolveComponentErrorPath(d, compId, componentIndex),
                d.Code,
                d.Message,
                d.SurfaceId ?? surfaceId,
                d.Category,
                d.Line,
                d.Column))
            .ToList();

        var summary = string.Join("\n", errors.Select(d => $"{d.Path}: {d.Message}"));
        if (!string.IsNullOrEmpty(compType) && !summary.Contains(compType, StringComparison.Ordinal))
        {
            summary = $"Component '{compId ?? "unknown"}' ({compType}) validation failed:\n{summary}";
        }

        var path = errors[0].Path;
        throw new A2uiValidationError(
            summary,
            details: errors,
            path: path,
            surfaceId: surfaceId);
    }

    private static string ExtractDetailErrorPath(A2uiErrorDetail detail)
    {
        var detailPath = detail.Path;
        var pattern = detail.Code == "missing_field"
            ? @"^'([^']+)' is a required property"
            : detail.Code == "extra_field"
                ? @"\('([^']+)' was unexpected\)"
                : null;
        if (pattern is not null)
        {
            var match = Regex.Match(detail.Message, pattern);
            if (match.Success)
            {
                var prop = match.Groups[1].Value;
                return string.IsNullOrEmpty(detailPath) ? prop : $"{detailPath}.{prop}";
            }
        }

        return detailPath;
    }

    private static string ResolveComponentErrorPath(
        A2uiErrorDetail detail,
        string? compId,
        int? componentIndex)
    {
        var detailPath = ExtractDetailErrorPath(detail);
        var compKey = !string.IsNullOrEmpty(compId) ? compId : "unknown";
        var prefix = $"components.{compKey}";
        if (componentIndex is not null)
        {
            if (detailPath == prefix)
            {
                return $"/components/{componentIndex}";
            }

            if (detailPath.StartsWith($"{prefix}.", StringComparison.Ordinal))
            {
                var rest = detailPath[(prefix.Length + 1)..];
                return ToJsonPointer($"components.{componentIndex}.{rest}");
            }
        }

        return ToJsonPointer(detailPath);
    }

    private static bool SchemaHasProperty(JsonObject schema, string propName, JsonObject? rootSchema = null, HashSet<string>? visited = null)
    {
        if (schema.TryGetPropertyValue("$ref", out var refNode) && refNode is JsonValue rv && rv.TryGetValue<string>(out var refStr))
        {
            if (rootSchema is not null)
            {
                visited ??= new HashSet<string>(StringComparer.Ordinal);
                if (visited.Add(refStr))
                {
                    var resolved = JsonSchemaEvaluator.ResolveRef(rootSchema, refStr);
                    if (resolved is not null)
                    {
                        var res = SchemaHasProperty(resolved, propName, rootSchema, visited);
                        visited.Remove(refStr);
                        return res;
                    }
                }
            }

            return false;
        }

        if (schema["properties"] is JsonObject props && props.ContainsKey(propName))
        {
            return true;
        }

        foreach (var combiner in new[] { "allOf", "anyOf", "oneOf" })
        {
            if (schema[combiner] is JsonArray arr)
            {
                if (arr.OfType<JsonObject>().Any(sub => SchemaHasProperty(sub, propName, rootSchema, visited)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static JsonObject BuildV10FunctionCallEnvelopeSchema() =>
        new()
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["@call"] = new JsonObject { ["type"] = "string" },
                ["args"] = new JsonObject { ["type"] = "object" },
                ["catalogId"] = new JsonObject { ["type"] = "string" },
            },
            ["required"] = new JsonArray("@call"),
            ["additionalProperties"] = false,
        };

    private static JsonObject BuildV09FunctionCallEnvelopeSchema() =>
        new()
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["call"] = new JsonObject { ["type"] = "string" },
                ["args"] = new JsonObject { ["type"] = "object" },
                ["returnType"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("string", "number", "boolean", "array", "object", "any", "void"),
                },
            },
            ["required"] = new JsonArray("call"),
            ["additionalProperties"] = false,
        };

    private static A2uiValidationError NonObjectArgsError(string name)
    {
        var message = $"Function arguments for '{name}' must be an object/dictionary";
        return new A2uiValidationError(
            message,
            details: [new A2uiErrorDetail($"functions.{name}", "type_mismatch", message)]);
    }
}
