using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Represents a parsed and validated A2UI component and function catalog for a specific protocol version.
/// </summary>
public sealed class A2uiCatalog
{
    private const string JsonSchemaDialect = "https://json-schema.org/draft/2020-12/schema";
    private const string DefaultProtocolVersion = "0.9";
    private const string CommonTypesDocument = "common_types.json";
    private const string CatalogDefMarker = "x-a2ui-catalog-def";

    private static readonly HashSet<string> UnionDefs = new(StringComparer.Ordinal)
    {
        "anyComponent",
        "anyFunction",
    };

    private static readonly HashSet<string> MetadataKeys = new(StringComparer.Ordinal)
    {
        "$schema",
        "$id",
        "title",
        "description",
    };

    private static readonly HashSet<string> ModeledDocumentKeys = new(StringComparer.Ordinal)
    {
        "$schema",
        "$id",
        "title",
        "description",
        "catalogId",
        "protocolVersion",
        "instructions",
        "components",
        "functions",
        "theme",
        "$defs",
    };

    private static readonly HashSet<string> ComponentAtMixinKeys = new(StringComparer.Ordinal)
    {
        "@metadata",
        "@catalogId",
        "@accessibility",
        "@checks",
    };

    private static readonly HashSet<string> ComponentEnvelopeKeys = new(StringComparer.Ordinal)
    {
        "id",
        "component",
        "catalogId",
        "@catalogId",
    };

    private static readonly HashSet<string> BaseComponentEnvelopeKeys = new(StringComparer.Ordinal)
    {
        "id",
        "component",
    };

    private static readonly HashSet<string> StandardMixinDefs = new(StringComparer.Ordinal)
    {
        "ComponentCommon",
        "Checkable",
    };

    private static readonly HashSet<string> MergedComponentKeys = new(StringComparer.Ordinal)
    {
        "type",
        "description",
        "allOf",
        "properties",
        "required",
        "unevaluatedProperties",
        "additionalProperties",
        "allowedParents",
        "allowedChildren",
    };

    private static readonly HashSet<string> PreservedTypeRefs = new(StringComparer.Ordinal)
    {
        "AccessibilityAttributes",
        "Action",
        "CallId",
        "CheckRule",
        "Checkable",
        "Child",
        "ChildList",
        "ComponentCommon",
        "ComponentId",
        "DataBinding",
        "DynamicBoolean",
        "DynamicNumber",
        "DynamicString",
        "DynamicStringList",
        "DynamicValue",
        "Extensions",
        "FunctionCall",
        "FunctionCommon",
        "FunctionResponse",
        "IndexSystemFunction",
        "Surface",
    };

    private readonly Dictionary<string, ComponentApi> _components = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FunctionApi> _functions = new(StringComparer.Ordinal);
    private readonly string _catalogId;
    private readonly string _protocolVersion;
    private readonly string? _declaredProtocolVersion;
    private readonly bool _declaresCatalogId;
    private readonly bool _declaresComponents;
    private readonly bool _declaresDefs;
    private readonly string? _schemaDialect;
    private readonly string? _schemaId;
    private readonly string? _title;
    private readonly string? _description;
    private readonly string? _instructions;
    private readonly string? _themeLocation;
    private readonly string? _functionsForm;
    private readonly string _commonTypesUri;
    private readonly JsonObject _defs;
    private readonly JsonObject _themeSchema;
    private readonly JsonObject _extras;
    private readonly Dictionary<string, JsonNode?>? _unionDefs;
    private readonly HashSet<string> _nullUnions;
    private JsonObject? _cachedDocument;
    private JsonObject? _cachedValidationSchema;
    private Dictionary<string, ComponentRefSpec>? _componentRefMap;

    /// <summary>
    /// Initializes a new <see cref="A2uiCatalog"/> from protocol and catalog JSON schema documents.
    /// </summary>
    public A2uiCatalog(
        A2uiVersion version,
        string name,
        JsonObject serverToClientSchema,
        JsonObject commonTypesSchema,
        JsonObject catalogSchema,
        IReadOnlyList<string>? customCuttableKeys = null)
    {
        Version = version;
        Name = name;
        ServerToClientSchema = (JsonObject)serverToClientSchema.DeepClone();
        CommonTypesSchema = (JsonObject)commonTypesSchema.DeepClone();
        CatalogSchema = (JsonObject)catalogSchema.DeepClone();
        CustomCuttableKeys = customCuttableKeys is null ? [] : customCuttableKeys.ToArray();

        _catalogId = CatalogSchema[A2uiConstants.CatalogIdKey]?.GetValue<string>()
            ?? name;
        _protocolVersion = version.CanonicalValue();
        _declaredProtocolVersion = CatalogSchema["protocolVersion"] is JsonValue pv && pv.TryGetValue<string>(out var dv)
            ? dv
            : null;
        _declaresCatalogId = CatalogSchema.ContainsKey(A2uiConstants.CatalogIdKey);
        _declaresComponents = CatalogSchema.ContainsKey(A2uiConstants.CatalogComponentsKey);
        _declaresDefs = CatalogSchema["$defs"] is JsonObject;
        _schemaDialect = GetStringOrNull(CatalogSchema, "$schema");
        _schemaId = GetStringOrNull(CatalogSchema, "$id");
        _title = GetStringOrNull(CatalogSchema, "title");
        _description = GetStringOrNull(CatalogSchema, "description");
        _instructions = GetStringOrNull(CatalogSchema, "instructions");
        _commonTypesUri = CommonTypesDocument;
        _defs = CatalogSchema["$defs"] is JsonObject defsObj ? (JsonObject)defsObj.DeepClone() : new JsonObject();
        _themeSchema = new JsonObject();
        _extras = new JsonObject();
        _nullUnions = new HashSet<string>(StringComparer.Ordinal);

        PopulateComponentsAndFunctionsFromCatalogSchema(CatalogSchema, validateIdentifiers: false);
    }

    private A2uiCatalog(
        string catalogId,
        A2uiVersion version,
        string protocolVersion,
        IReadOnlyList<ComponentApi> components,
        IReadOnlyList<FunctionApi> functions,
        JsonObject themeSchema,
        string? instructions,
        JsonObject defs,
        string? schemaDialect,
        string? schemaId,
        string? title,
        string? description,
        string? declaredProtocolVersion,
        bool declaresCatalogId,
        bool declaresComponents,
        bool declaresDefs,
        string? themeLocation,
        string? functionsForm,
        string commonTypesUri,
        Dictionary<string, JsonNode?>? unionDefs,
        HashSet<string> nullUnions,
        JsonObject extras)
    {
        _catalogId = catalogId;
        Version = version;
        _protocolVersion = protocolVersion;
        Name = catalogId;
        _instructions = instructions;
        _schemaDialect = schemaDialect;
        _schemaId = schemaId;
        _title = title;
        _description = description;
        _declaredProtocolVersion = declaredProtocolVersion;
        _declaresCatalogId = declaresCatalogId;
        _declaresComponents = declaresComponents;
        _declaresDefs = declaresDefs;
        _themeLocation = themeLocation;
        _functionsForm = functionsForm;
        _commonTypesUri = commonTypesUri;
        _defs = (JsonObject)defs.DeepClone();
        _themeSchema = (JsonObject)themeSchema.DeepClone();
        _extras = (JsonObject)extras.DeepClone();
        _unionDefs = unionDefs is null
            ? null
            : unionDefs.ToDictionary(kv => kv.Key, kv => kv.Value?.DeepClone(), StringComparer.Ordinal);
        _nullUnions = new HashSet<string>(nullUnions, StringComparer.Ordinal);
        CustomCuttableKeys = [];

        var validateIdentifiers = version == A2uiVersion.V10;
        foreach (var comp in components)
        {
            if (validateIdentifiers)
            {
                if (!Uax31.IsValidIdentifier(comp.Name))
                {
                    throw new A2uiCatalogError($"Invalid UAX #31 component identifier: '{comp.Name}'");
                }

                if (comp.Metadata is not null)
                {
                    Uax31.ValidateMetadata(comp.Metadata, $"component '{comp.Name}' metadata");
                }
            }

            _components[comp.Name] = comp;
        }

        var agentLocalDefs = new Dictionary<string, (string FnName, JsonNode DefSchema)>(StringComparer.Ordinal);
        foreach (var fn in functions)
        {
            if (validateIdentifiers && !Uax31.IsValidIdentifier(fn.Name))
            {
                throw new A2uiCatalogError($"Invalid UAX #31 function identifier: '{fn.Name}'");
            }

            if (validateIdentifiers && fn is AgentFunction agentFn)
            {
                var outerDefs = agentFn.Schema?["$defs"] as JsonObject;
                foreach (var argName in ExtractParameterNames(GetAgentFunctionArgsSchema(agentFn), _defs, outerDefs))
                {
                    if (!Uax31.IsValidIdentifier(argName))
                    {
                        throw new A2uiCatalogError(
                            $"Invalid UAX #31 argument identifier: '{argName}' in agent function '{agentFn.Name}'");
                    }
                }
            }

            if (_functions.TryGetValue(fn.Name, out var existing))
            {
                if (fn is AgentFunction && existing is AgentFunction)
                {
                    throw DuplicateAgentFunctionError(_catalogId, fn.Name);
                }

                if (fn is AgentFunction || existing is AgentFunction)
                {
                    throw AgentFunctionNameTakenError(_catalogId, fn.Name);
                }
            }

            if (fn is AgentFunction af)
            {
                CheckAgentFunctionLocalDefs(af, _defs, agentLocalDefs);
            }

            _functions[fn.Name] = fn;
        }

        if (version != A2uiVersion.V10 && _functions.Values.Any(f => f is AgentFunction))
        {
            throw new A2uiCatalogError(
                $"Catalog '{_catalogId}' targets protocol version {_protocolVersion}, but agent functions need v1.0 or later.");
        }

        ServerToClientSchema = SchemaResourceLoader.LoadFromBundledResource(version.Value(), version.ServerToClientSchemaFile());
        CommonTypesSchema = version.CommonTypesSchemaFile() is { } commonFile
            ? SchemaResourceLoader.LoadFromBundledResource(version.Value(), commonFile)
            : new JsonObject();
        CatalogSchema = BuildDocument();
    }

    /// <summary>
    /// Gets the parsed A2UI protocol version for this catalog.
    /// </summary>
    public A2uiVersion Version { get; }

    /// <summary>
    /// Gets the catalog display name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the server-to-client protocol JSON schema associated with this catalog.
    /// </summary>
    public JsonObject ServerToClientSchema { get; }

    /// <summary>
    /// Gets the common-types JSON schema associated with this catalog.
    /// </summary>
    public JsonObject CommonTypesSchema { get; }

    /// <summary>
    /// Gets the raw catalog JSON schema document.
    /// </summary>
    public JsonObject CatalogSchema { get; }

    /// <summary>
    /// Gets additional schema keys eligible for pruning.
    /// </summary>
    public IReadOnlyList<string> CustomCuttableKeys { get; }

    /// <summary>
    /// Gets the canonical catalog identifier.
    /// </summary>
    public string CatalogId => _catalogId;

    /// <summary>
    /// Gets the catalog identifier (alias for <see cref="CatalogId"/>).
    /// </summary>
    public string Id => _catalogId;

    /// <summary>
    /// Gets the canonical protocol version string.
    /// </summary>
    public string ProtocolVersion => _protocolVersion;

    /// <summary>
    /// Gets optional catalog-level instructions intended for LLM prompts.
    /// </summary>
    public string? Instructions => _instructions;

    /// <summary>
    /// Gets the declared JSON Schema dialect URI (<c>$schema</c>), if any.
    /// </summary>
    public string? SchemaDialect => _schemaDialect;

    /// <summary>
    /// Gets the declared JSON Schema identifier (<c>$id</c>), if any.
    /// </summary>
    public string? SchemaId => _schemaId;

    /// <summary>
    /// Gets the catalog title, if specified.
    /// </summary>
    public string? Title => _title;

    /// <summary>
    /// Gets the catalog description, if specified.
    /// </summary>
    public string? Description => _description;

    /// <summary>
    /// Gets the <c>protocolVersion</c> string explicitly declared in the catalog document, if any.
    /// </summary>
    public string? DeclaredProtocolVersion => _declaredProtocolVersion;

    /// <summary>
    /// Gets a value indicating whether the source document explicitly declared <c>catalogId</c>.
    /// </summary>
    public bool DeclaresCatalogId => _declaresCatalogId;

    /// <summary>
    /// Gets a value indicating whether the source document explicitly declared <c>components</c>.
    /// </summary>
    public bool DeclaresComponents => _declaresComponents;

    /// <summary>
    /// Gets the source location key where the theme schema was declared (<c>"theme"</c>, <c>"styles"</c>, or <c>"$defs"</c>).
    /// </summary>
    public string? ThemeLocation => _themeLocation;

    /// <summary>
    /// Gets the structural form used for <c>functions</c> in the source document (<c>"list"</c> or <c>"map"</c>).
    /// </summary>
    public string? FunctionsForm => _functionsForm;

    /// <summary>
    /// Gets a cloned copy of the catalog's <c>$defs</c> schema definitions.
    /// </summary>
    public JsonObject Defs => (JsonObject)_defs.DeepClone();

    /// <summary>
    /// Gets a cloned copy of the catalog's theme schema definition.
    /// </summary>
    public JsonObject ThemeSchema => (JsonObject)_themeSchema.DeepClone();

    /// <summary>
    /// Gets the map of component definitions keyed by component name.
    /// </summary>
    public IReadOnlyDictionary<string, ComponentApi> Components => _components;

    /// <summary>
    /// Gets the map of all function definitions (both renderer and agent functions) keyed by function name.
    /// </summary>
    public IReadOnlyDictionary<string, FunctionApi> Functions => _functions;

    /// <summary>
    /// Gets the subset of <see cref="Functions"/> that are bound <see cref="AgentFunction"/> instances.
    /// </summary>
    public IReadOnlyDictionary<string, AgentFunction> AgentFunctions =>
        _functions
            .Where(kv => kv.Value is AgentFunction)
            .ToDictionary(kv => kv.Key, kv => (AgentFunction)kv.Value, StringComparer.Ordinal);

    /// <summary>
    /// Gets the subset of <see cref="Functions"/> that are renderer-side functions.
    /// </summary>
    public IReadOnlyDictionary<string, FunctionApi> RendererFunctions =>
        _functions
            .Where(kv => kv.Value is not AgentFunction)
            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);

    /// <summary>
    /// Gets a cloned self-contained JSON schema suitable for validating payloads against this catalog.
    /// </summary>
    public JsonObject ValidationSchema
    {
        get
        {
            _cachedValidationSchema ??= BuildValidationSchema();
            return (JsonObject)_cachedValidationSchema.DeepClone();
        }
    }

    /// <summary>
    /// Creates a new <see cref="A2uiValidator"/> configured for this catalog.
    /// </summary>
    public A2uiValidator Validator => new(this);

    /// <summary>
    /// Gets the <see cref="ComponentApi"/> for <paramref name="name"/>, or <c>null</c> if not found.
    /// </summary>
    public ComponentApi? GetComponent(string name) =>
        _components.TryGetValue(name, out var comp) ? comp : null;

    /// <summary>
    /// Gets the cached map of component names to pre-analyzed child reference specifications.
    /// </summary>
    public IReadOnlyDictionary<string, ComponentRefSpec> ComponentRefMap =>
        _componentRefMap ??= ComponentRefSpec.BuildComponentRefMap(this);

    /// <summary>
    /// Gets the <see cref="ComponentRefSpec"/> for component <paramref name="name"/>, or <c>null</c> if not found.
    /// </summary>
    public ComponentRefSpec? GetComponentRefSpec(string name) =>
        ComponentRefMap.TryGetValue(name, out var spec) ? spec : null;

    /// <summary>
    /// Looks up a <see cref="FunctionApi"/> by name, falling back to camelCase/PascalCase variants of the first character.
    /// </summary>
    public FunctionApi? GetFunction(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        if (_functions.TryGetValue(name, out var fn))
        {
            return fn;
        }

        var lowerFirst = char.ToLowerInvariant(name[0]) + name[1..];
        if (_functions.TryGetValue(lowerFirst, out fn))
        {
            return fn;
        }

        var upperFirst = char.ToUpperInvariant(name[0]) + name[1..];
        return _functions.TryGetValue(upperFirst, out fn) ? fn : null;
    }

    /// <summary>
    /// Returns the component schema for <paramref name="name"/> with local <c>$defs</c> references resolved and inlined, or <c>null</c> if unknown.
    /// </summary>
    public JsonObject? ResolvedComponentSchema(string name)
    {
        if (!_components.TryGetValue(name, out var comp))
        {
            return null;
        }

        var ownDefs = new JsonObject();
        foreach (var kv in _defs)
        {
            if (!UnionDefs.Contains(kv.Key))
            {
                ownDefs[kv.Key] = NormalizeExternalSchemaRefs(kv.Value?.DeepClone());
            }
        }

        var compsMap = new JsonObject();
        foreach (var (compName, compApi) in _components)
        {
            compsMap[compName] = NormalizeExternalSchemaRefs(compApi.Schema.DeepClone());
        }

        var fnsMap = new JsonObject();
        foreach (var (fnName, fnApi) in _functions)
        {
            if (fnApi.Schema is not null)
            {
                fnsMap[fnName] = NormalizeExternalSchemaRefs(fnApi.Schema.DeepClone());
            }
        }

        var normalizedNode = NormalizeExternalSchemaRefs(comp.Schema.DeepClone()) as JsonObject ?? new JsonObject();
        var effectiveDefs = (JsonObject)ownDefs.DeepClone();
        if (normalizedNode["$defs"] is JsonObject localCompDefs)
        {
            foreach (var kv in localCompDefs)
            {
                effectiveDefs[kv.Key] = NormalizeExternalSchemaRefs(kv.Value?.DeepClone());
            }
        }

        var root = new JsonObject
        {
            ["$defs"] = effectiveDefs,
            ["components"] = compsMap,
            ["functions"] = fnsMap,
        };

        return InlineLocalRefs(normalizedNode, root, inlineLocalDefs: true) as JsonObject ?? normalizedNode;
    }

    /// <summary>
    /// Returns the resolved JSON schema for function <paramref name="name"/>, or <c>null</c> if not available.
    /// </summary>
    public JsonObject? ResolvedFunctionSchema(string name)
    {
        if (ValidationSchema["functions"] is JsonObject valFns &&
            valFns[name] is JsonObject fnSchema)
        {
            return (JsonObject)fnSchema.DeepClone();
        }

        var fn = GetFunction(name);
        return fn?.Schema is not null ? (JsonObject)fn.Schema.DeepClone() : null;
    }

    /// <summary>
    /// Returns envelope property names (<c>metadata</c>, <c>catalogId</c>, <c>accessibility</c>, <c>checks</c>) explicitly customized by <paramref name="compType"/>.
    /// </summary>
    public IReadOnlySet<string> GetCustomEnvelopeProperties(string? compType)
    {
        if (string.IsNullOrEmpty(compType) || !_components.TryGetValue(compType, out var comp))
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var candidateKeys = new[] { "metadata", "catalogId", "accessibility", "checks" };
        var customProps = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pieceProps in EnumerateDeclaredPropertyBlocks(comp.Schema, _defs, new HashSet<string>(StringComparer.Ordinal)))
        {
            var hasInlineId = pieceProps.ContainsKey("id");
            foreach (var key in candidateKeys)
            {
                if (pieceProps.TryGetPropertyValue(key, out var propVal) &&
                    !IsStandardMixinPropertySchema(key, propVal, hasInlineId))
                {
                    customProps.Add(key);
                }
            }
        }

        return customProps;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="compType"/> includes the <c>Checkable</c> mixin or declares a checks property.
    /// </summary>
    public bool IsComponentCheckable(string? compType)
    {
        if (string.IsNullOrEmpty(compType) || !_components.TryGetValue(compType, out var comp))
        {
            return false;
        }

        return SchemaReferencesCheckable(comp.Schema, _defs, new HashSet<string>(StringComparer.Ordinal));
    }

    /// <summary>
    /// Returns the set of property names declared by component <paramref name="compType"/>.
    /// </summary>
    public IReadOnlySet<string> GetDeclaredComponentProperties(string? compType)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(compType))
        {
            return declared;
        }

        if (ValidationSchema["components"] is JsonObject valComps &&
            valComps[compType] is JsonObject valComp &&
            valComp["properties"] is JsonObject valProps)
        {
            foreach (var kv in valProps)
            {
                declared.Add(kv.Key);
            }
        }

        if (_components.TryGetValue(compType, out var comp) &&
            comp.Schema["properties"] is JsonObject rawProps)
        {
            foreach (var kv in rawProps)
            {
                declared.Add(kv.Key);
            }
        }

        return declared;
    }

    private static IEnumerable<JsonObject> EnumerateDeclaredPropertyBlocks(
        JsonNode? schema,
        JsonObject localDefs,
        HashSet<string> visited)
    {
        if (schema is not JsonObject obj)
        {
            yield break;
        }

        if (obj["properties"] is JsonObject props)
        {
            yield return props;
        }

        if (GetStringOrNull(obj, "$ref") is { } refStr)
        {
            var defName = GetLocalDefName(refStr);
            if (defName is null && refStr.Contains("#/$defs/", StringComparison.Ordinal))
            {
                defName = refStr.Split("#/$defs/").Last().Split('/')[0];
            }

            if (defName is not null &&
                !StandardMixinDefs.Contains(defName) &&
                localDefs[defName] is JsonObject defObj &&
                visited.Add(defName))
            {
                foreach (var sub in EnumerateDeclaredPropertyBlocks(defObj, localDefs, visited))
                {
                    yield return sub;
                }
            }
        }

        foreach (var combiner in new[] { "allOf", "anyOf", "oneOf" })
        {
            if (obj[combiner] is JsonArray branches)
            {
                foreach (var branch in branches)
                {
                    foreach (var sub in EnumerateDeclaredPropertyBlocks(branch, localDefs, visited))
                    {
                        yield return sub;
                    }
                }
            }
        }
    }

    private static bool SchemaReferencesCheckable(
        JsonNode? schema,
        JsonObject localDefs,
        HashSet<string> visited)
    {
        if (schema is not JsonObject obj)
        {
            return false;
        }

        if (GetStringOrNull(obj, "$ref") is { } refStr)
        {
            if (refStr.EndsWith("/Checkable", StringComparison.Ordinal) ||
                refStr == "common_types.json#/$defs/Checkable")
            {
                return true;
            }

            var defName = GetLocalDefName(refStr);
            if (defName is not null &&
                localDefs[defName] is JsonObject defObj &&
                visited.Add(defName) &&
                SchemaReferencesCheckable(defObj, localDefs, visited))
            {
                return true;
            }
        }

        if (obj["properties"] is JsonObject props)
        {
            if (props.ContainsKey("@checks"))
            {
                return true;
            }

            if (props.TryGetPropertyValue("checks", out var checksVal) &&
                IsStandardMixinPropertySchema("checks", checksVal, hasInlineId: props.ContainsKey("id")))
            {
                return true;
            }
        }

        if (obj["allOf"] is JsonArray allOf)
        {
            return allOf.Any(sub => SchemaReferencesCheckable(sub, localDefs, visited));
        }

        return false;
    }

    /// <summary>
    /// Parses and validates an <see cref="A2uiCatalog"/> from a JSON catalog document.
    /// </summary>
    public static A2uiCatalog FromJson(
        JsonObject catalogSchema,
        string? protocolVersion = null,
        string? catalogId = null,
        IReadOnlyList<AgentFunction>? agentFunctions = null)
    {
        ArgumentNullException.ThrowIfNull(catalogSchema);

        var settledId = !string.IsNullOrEmpty(catalogId)
            ? catalogId
            : GetStringOrNull(catalogSchema, "catalogId");
        if (string.IsNullOrEmpty(settledId))
        {
            throw new A2uiCatalogError("catalog_id must be provided or exist in catalog schema.");
        }

        var document = (JsonObject)catalogSchema.DeepClone();
        var declaredVersion = GetStringOrNull(document, "protocolVersion");
        var (version, canonicalVersion) = ResolveCatalogVersion(protocolVersion, declaredVersion);
        var validateIdentifiers = version == A2uiVersion.V10;
        if (validateIdentifiers)
        {
            CheckV10ExternalRefs(document);
        }

        var componentsMap = ExtractComponentsMap(document);
        var rawDefs = document["$defs"];
        var defsMap = rawDefs is JsonObject rd ? (JsonObject)rd.DeepClone() : new JsonObject();
        var permittedNames = GetUnionMemberNames(defsMap["anyComponent"], "#/components/");
        var permittedFuncNames = GetUnionMemberNames(defsMap["anyFunction"], "#/functions/");

        var components = ParseCatalogComponents(componentsMap, defsMap, permittedNames, validateIdentifiers);
        var functions = ParseCatalogFunctions(document["functions"], settledId, defsMap, permittedFuncNames, validateIdentifiers);
        var (themeLocation, themeSchema) = ExtractThemeSchema(document, defsMap);
        var (unionDefs, nullUnions) = ExtractUnionDefs(defsMap, components, functions);
        var extras = ExtractDocumentExtras(document, declaredVersion, themeLocation, rawDefs);

        var functionsForm = !document.ContainsKey("functions")
            ? null
            : document["functions"] is JsonArray
                ? "list"
                : "map";

        var catalog = new A2uiCatalog(
            catalogId: settledId,
            version: version,
            protocolVersion: canonicalVersion,
            components: components,
            functions: functions,
            themeSchema: themeSchema,
            instructions: GetStringOrNull(document, "instructions"),
            defs: defsMap,
            schemaDialect: GetStringOrNull(document, "$schema"),
            schemaId: GetStringOrNull(document, "$id"),
            title: GetStringOrNull(document, "title"),
            description: GetStringOrNull(document, "description"),
            declaredProtocolVersion: declaredVersion,
            declaresCatalogId: document.ContainsKey("catalogId"),
            declaresComponents: document.ContainsKey("components"),
            declaresDefs: rawDefs is JsonObject,
            themeLocation: themeLocation,
            functionsForm: functionsForm,
            commonTypesUri: CommonTypesDocument,
            unionDefs: unionDefs,
            nullUnions: nullUnions,
            extras: extras);

        return agentFunctions is { Count: > 0 }
            ? catalog.CopyWith(agentFunctions: agentFunctions)
            : catalog;
    }

    private static (A2uiVersion Version, string CanonicalVersion) ResolveCatalogVersion(
        string? protocolVersion,
        string? declaredVersion)
    {
        var rawVersion = !string.IsNullOrEmpty(protocolVersion)
            ? protocolVersion
            : declaredVersion ?? DefaultProtocolVersion;

        try
        {
            var version = A2uiVersionExtensions.ToProtocolVersion(rawVersion);
            return (version, version.CanonicalValue());
        }
        catch (ArgumentException ex)
        {
            throw new A2uiCatalogError(ex.Message, innerException: ex);
        }
    }

    private static JsonObject ExtractComponentsMap(JsonObject document)
    {
        if (!document.TryGetPropertyValue("components", out var compsNode) || compsNode is null)
        {
            return new JsonObject();
        }

        if (compsNode is JsonObject compsObj)
        {
            return compsObj;
        }

        throw new A2uiCatalogError("Catalog 'components' must be an object mapping names to schemas.");
    }

    private static List<ComponentApi> ParseCatalogComponents(
        JsonObject componentsMap,
        JsonObject defsMap,
        HashSet<string> permittedNames,
        bool validateIdentifiers)
    {
        var components = new List<ComponentApi>();
        foreach (var kv in componentsMap)
        {
            var name = kv.Key;
            if (kv.Value is not JsonObject compSchema)
            {
                throw new A2uiCatalogError(
                    $"Component '{name}' schema must be a JSON schema object.");
            }

            var compMetadata = compSchema["metadata"];
            if (validateIdentifiers)
            {
                ValidateComponentSchemaIdentifiers(name, compSchema, compMetadata);
            }

            if (permittedNames.Count == 0 || permittedNames.Contains(name))
            {
                var inlinedSchema = InlineLeafCatalogDefs(compSchema, defsMap) as JsonObject
                    ?? (JsonObject)compSchema.DeepClone();
                components.Add(new ComponentApi(
                    name: name,
                    schema: inlinedSchema,
                    allowedParents: ReadStringList(compSchema["allowedParents"]),
                    allowedChildren: ReadStringList(compSchema["allowedChildren"]),
                    fromDocument: true,
                    metadata: compMetadata as JsonObject));
            }
        }

        return components;
    }

    private static void ValidateComponentSchemaIdentifiers(
        string name,
        JsonObject compSchema,
        JsonNode? compMetadata)
    {
        if (!Uax31.IsValidIdentifier(name))
        {
            throw new A2uiCatalogError($"Invalid UAX #31 component identifier: '{name}'");
        }

        if (compSchema["properties"] is JsonObject propsObj)
        {
            foreach (var propKv in propsObj)
            {
                if (!ComponentAtMixinKeys.Contains(propKv.Key) && !Uax31.IsValidIdentifier(propKv.Key))
                {
                    throw new A2uiCatalogError(
                        $"Invalid UAX #31 property identifier: '{propKv.Key}' in component '{name}'");
                }
            }
        }

        if (compMetadata is not null)
        {
            Uax31.ValidateMetadata(compMetadata, $"component '{name}' metadata");
        }
    }

    private static List<FunctionApi> ParseCatalogFunctions(
        JsonNode? functionsNode,
        string settledId,
        JsonObject defsMap,
        HashSet<string> permittedFuncNames,
        bool validateIdentifiers)
    {
        var functions = new List<FunctionApi>();
        foreach (var (name, spec) in GetFunctionEntries(functionsNode, settledId))
        {
            var allowedCallers = GetStringOrNull(spec, "allowedCallers");
            var requiresUserActivation = spec["requiresUserActivation"] is JsonValue ruv &&
                ruv.TryGetValue<bool>(out var rub) && rub;

            if (validateIdentifiers)
            {
                ValidateFunctionSchemaDeclaration(name, spec, defsMap, allowedCallers, requiresUserActivation);
            }

            if (permittedFuncNames.Count == 0 || permittedFuncNames.Contains(name))
            {
                functions.Add(new FunctionApi(
                    name: name,
                    returnType: GetDeclaredReturnType(spec),
                    schema: spec,
                    allowedCallers: allowedCallers,
                    requiresUserActivation: requiresUserActivation,
                    description: GetStringOrNull(spec, "description"),
                    isDefinition: true,
                    fromDocument: true));
            }
        }

        return functions;
    }

    private static void ValidateFunctionSchemaDeclaration(
        string name,
        JsonObject spec,
        JsonObject defsMap,
        string? allowedCallers,
        bool requiresUserActivation)
    {
        if (!Uax31.IsValidIdentifier(name))
        {
            throw new A2uiCatalogError($"Invalid UAX #31 function identifier: '{name}'");
        }

        foreach (var argName in ResolveFunctionParameterNames(spec, defsMap))
        {
            if (!Uax31.IsValidIdentifier(argName))
            {
                throw new A2uiCatalogError(
                    $"Invalid UAX #31 argument identifier: '{argName}' in function '{name}'");
            }
        }

        if (requiresUserActivation &&
            allowedCallers is not null &&
            allowedCallers != "rendererOnly")
        {
            throw new A2uiCatalogError(
                $"Function '{name}' declares requiresUserActivation=true with allowedCallers='{allowedCallers}'; requiresUserActivation=true requires allowedCallers='rendererOnly'.");
        }
    }

    private static IReadOnlyList<string> ResolveFunctionParameterNames(JsonObject spec, JsonObject defsMap)
    {
        var rawProps = spec["properties"] as JsonObject;
        var argsSchema = rawProps?["args"] as JsonObject
            ?? spec["args"] as JsonObject
            ?? spec["parameters"] as JsonObject;

        if (argsSchema is not null)
        {
            return ExtractParameterNames(argsSchema, defsMap, spec["$defs"] as JsonObject);
        }

        if (rawProps is not null &&
            !rawProps.ContainsKey("call") &&
            !rawProps.ContainsKey("@call") &&
            !rawProps.ContainsKey("function"))
        {
            return ExtractParameterNames(spec, defsMap);
        }

        return [];
    }

    private static (string? ThemeLocation, JsonObject ThemeSchema) ExtractThemeSchema(
        JsonObject document,
        JsonObject defsMap)
    {
        if (document["theme"] is JsonObject docTheme)
        {
            return ("theme", (JsonObject)docTheme.DeepClone());
        }

        var styles = document["styles"] as JsonObject;
        if (styles is not null && styles.Count > 0 && !IsObjectSchema(styles))
        {
            return ("styles", new JsonObject
            {
                ["type"] = "object",
                ["properties"] = styles.DeepClone(),
            });
        }

        if (defsMap["theme"] is JsonObject defsTheme)
        {
            var themeSchema = (JsonObject)defsTheme.DeepClone();
            defsMap.Remove("theme");
            return ("$defs", themeSchema);
        }

        return (null, new JsonObject());
    }

    private static (Dictionary<string, JsonNode?> UnionDefs, HashSet<string> NullUnions) ExtractUnionDefs(
        JsonObject defsMap,
        IReadOnlyList<ComponentApi> components,
        IReadOnlyList<FunctionApi> functions)
    {
        var unionDefs = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        var nullUnions = new HashSet<string>(StringComparer.Ordinal);
        var compUnion = BuildComponentUnion(components.Select(c => c.Name).ToList());
        var fnUnion = BuildFunctionUnion(functions.Select(f => f.Name).ToList());

        foreach (var (unionName, derivedUnion) in new[] { ("anyComponent", compUnion), ("anyFunction", fnUnion) })
        {
            if (!defsMap.ContainsKey(unionName))
            {
                continue;
            }

            var authored = defsMap[unionName]?.DeepClone();
            defsMap.Remove(unionName);
            if (authored is null)
            {
                unionDefs[unionName] = null;
                nullUnions.Add(unionName);
            }
            else if (JsonNode.DeepEquals(authored, derivedUnion))
            {
                unionDefs[unionName] = null;
            }
            else
            {
                unionDefs[unionName] = authored;
            }
        }

        return (unionDefs, nullUnions);
    }

    private static JsonObject ExtractDocumentExtras(
        JsonObject document,
        string? declaredVersion,
        string? themeLocation,
        JsonNode? rawDefs)
    {
        var extras = new JsonObject();
        foreach (var kv in document)
        {
            var keepInExtras = !ModeledDocumentKeys.Contains(kv.Key) ||
                (MetadataKeys.Contains(kv.Key) && GetStringOrNull(document, kv.Key) is null) ||
                (kv.Key == "instructions" && GetStringOrNull(document, kv.Key) is null) ||
                (kv.Key == "protocolVersion" && declaredVersion is null) ||
                (kv.Key == "theme" && themeLocation != "theme") ||
                (kv.Key == "$defs" && rawDefs is not JsonObject);
            if (keepInExtras)
            {
                extras[kv.Key] = kv.Value?.DeepClone();
            }
        }

        if (themeLocation == "styles")
        {
            extras.Remove("styles");
        }

        return extras;
    }

    /// <summary>
    /// Serializes this catalog back to its JSON schema document representation.
    /// </summary>
    public JsonObject ToJson()
    {
        _cachedDocument ??= BuildDocument();
        return (JsonObject)_cachedDocument.DeepClone();
    }

    /// <summary>
    /// Returns a modified copy of this catalog with optionally replaced components, functions, <c>$defs</c>, or bound agent functions.
    /// </summary>
    public A2uiCatalog CopyWith(
        IReadOnlyList<ComponentApi>? components = null,
        IReadOnlyList<FunctionApi>? functions = null,
        JsonObject? defs = null,
        IReadOnlyList<AgentFunction>? agentFunctions = null)
    {
        List<FunctionApi> newFunctions;
        if (functions is not null)
        {
            newFunctions = functions.ToList();
        }
        else if (agentFunctions is not null)
        {
            newFunctions = _functions.Values
                .Where(fn => fn is not AgentFunction af || af.Declaration is not null)
                .Select(fn => fn is AgentFunction af ? af.Declaration! : fn)
                .ToList();
        }
        else
        {
            newFunctions = _functions.Values.ToList();
        }

        if (agentFunctions is not null)
        {
            newFunctions = WithAgentFunctions(_catalogId, newFunctions, agentFunctions);
        }

        var newComponents = components is not null ? components.ToList() : _components.Values.ToList();
        return Rebuild(
            newComponents: newComponents,
            newFunctions: newFunctions,
            defs: defs,
            catalogId: _catalogId,
            schemaId: _schemaId,
            title: _title,
            description: _description,
            instructions: _instructions);
    }

    /// <summary>
    /// Derives a new catalog identified by <paramref name="catalogId"/> containing the specified subset or customized components and functions.
    /// </summary>
    public A2uiCatalog Derive(
        string catalogId,
        IReadOnlyList<object>? components = null,
        IReadOnlyList<object>? functions = null,
        string? instructions = null)
    {
        var pickedComponents = PickDerivedEntries(
            kind: "component",
            targetCatalogId: catalogId,
            own: _components,
            wanted: components,
            factory: (name, schema) => new ComponentApi(
                name,
                schema,
                ReadStringList(schema["allowedParents"]),
                ReadStringList(schema["allowedChildren"]),
                fromDocument: true,
                metadata: schema["metadata"] as JsonObject));

        var pickedFunctions = PickDerivedEntries(
            kind: "function",
            targetCatalogId: catalogId,
            own: _functions,
            wanted: functions,
            factory: (name, schema) => new FunctionApi(
                name,
                GetDeclaredReturnType(schema),
                schema,
                GetStringOrNull(schema, "allowedCallers"),
                schema["requiresUserActivation"] is JsonValue ruv && ruv.TryGetValue<bool>(out var rub) && rub,
                GetStringOrNull(schema, "description"),
                isDefinition: true,
                fromDocument: true));

        return Rebuild(
            newComponents: pickedComponents,
            newFunctions: pickedFunctions,
            defs: null,
            catalogId: catalogId,
            schemaId: null,
            title: null,
            description: null,
            instructions: instructions);
    }

    private List<TEntry> PickDerivedEntries<TEntry>(
        string kind,
        string targetCatalogId,
        IReadOnlyDictionary<string, TEntry> own,
        IReadOnlyList<object>? wanted,
        Func<string, JsonObject, TEntry> factory)
    {
        if (wanted is null)
        {
            return own.Values.ToList();
        }

        var pickedOrder = new List<string>();
        var picked = new Dictionary<string, TEntry>(StringComparer.Ordinal);
        foreach (var item in wanted)
        {
            switch (item)
            {
                case string name:
                    if (!own.TryGetValue(name, out var existing))
                    {
                        throw new A2uiCatalogError(
                            $"Catalog '{_catalogId}' has no {kind} '{name}' to derive catalog '{targetCatalogId}' from.");
                    }

                    if (!picked.ContainsKey(name))
                    {
                        pickedOrder.Add(name);
                    }

                    picked[name] = existing;
                    break;

                case ComponentApi comp when comp is TEntry compEntry:
                    if (!picked.ContainsKey(comp.Name))
                    {
                        pickedOrder.Add(comp.Name);
                    }

                    picked[comp.Name] = compEntry;
                    break;

                case FunctionApi fn when fn is TEntry fnEntry:
                    if (!picked.ContainsKey(fn.Name))
                    {
                        pickedOrder.Add(fn.Name);
                    }

                    picked[fn.Name] = fnEntry;
                    break;

                case JsonObject singleEntryObj when singleEntryObj.Count == 1:
                    var kv = singleEntryObj.First();
                    var entrySchema = kv.Value as JsonObject
                        ?? throw new A2uiCatalogError($"Derived {kind} '{kv.Key}' must be a JSON object.");
                    if (!picked.ContainsKey(kv.Key))
                    {
                        pickedOrder.Add(kv.Key);
                    }

                    picked[kv.Key] = factory(kv.Key, entrySchema);
                    break;

                default:
                    throw new A2uiCatalogError($"Unsupported derived {kind} specification: {item}.");
            }
        }

        return pickedOrder.Select(k => picked[k]).ToList();
    }

    private A2uiCatalog Rebuild(
        List<ComponentApi> newComponents,
        List<FunctionApi> newFunctions,
        JsonObject? defs,
        string catalogId,
        string? schemaId,
        string? title,
        string? description,
        string? instructions)
    {
        Dictionary<string, JsonNode?>? unionDefs = _unionDefs is null
            ? null
            : _unionDefs.ToDictionary(kv => kv.Key, kv => kv.Value?.DeepClone(), StringComparer.Ordinal);
        var nullUnions = new HashSet<string>(_nullUnions, StringComparer.Ordinal);
        if (unionDefs is not null)
        {
            var compsChanged = !newComponents.Select(c => c.Name).SequenceEqual(_components.Keys, StringComparer.Ordinal);
            var fnsChanged = !newFunctions.Select(f => f.Name).SequenceEqual(_functions.Keys, StringComparer.Ordinal);
            if (compsChanged && unionDefs.ContainsKey("anyComponent"))
            {
                unionDefs["anyComponent"] = null;
                nullUnions.Remove("anyComponent");
            }

            if (fnsChanged && unionDefs.ContainsKey("anyFunction"))
            {
                unionDefs["anyFunction"] = null;
                nullUnions.Remove("anyFunction");
            }
        }

        JsonObject newDefs;
        if (defs is null)
        {
            var oldRoots = GetDocumentRoots();
            var oldReachable = GetReachableDefs(oldRoots, _defs);
            var orphans = _defs
                .Where(kv => !oldReachable.Contains(kv.Key))
                .Select(kv => kv.Value)
                .ToList();
            var newRoots = new List<JsonNode?>();
            newRoots.AddRange(newComponents.Select(c => (JsonNode?)c.Schema));
            newRoots.AddRange(newFunctions.Select(f => (JsonNode?)f.Schema));
            newRoots.Add(_themeSchema);
            foreach (var kv in _extras)
            {
                newRoots.Add(kv.Value);
            }

            if (unionDefs is not null)
            {
                newRoots.AddRange(unionDefs.Values.Where(v => v is not null));
            }

            newRoots.AddRange(orphans);
            var newReachable = GetReachableDefs(newRoots, _defs);
            newDefs = new JsonObject();
            foreach (var kv in _defs)
            {
                if (!oldReachable.Contains(kv.Key) || newReachable.Contains(kv.Key))
                {
                    newDefs[kv.Key] = kv.Value?.DeepClone();
                }
            }
        }
        else
        {
            newDefs = (JsonObject)defs.DeepClone();
        }

        return new A2uiCatalog(
            catalogId: catalogId,
            version: Version,
            protocolVersion: _protocolVersion,
            components: newComponents,
            functions: newFunctions,
            themeSchema: _themeSchema,
            instructions: instructions,
            defs: newDefs,
            schemaDialect: _schemaDialect,
            schemaId: schemaId,
            title: title,
            description: description,
            declaredProtocolVersion: _declaredProtocolVersion,
            declaresCatalogId: _declaresCatalogId,
            declaresComponents: _declaresComponents,
            declaresDefs: _declaresDefs,
            themeLocation: _themeLocation,
            functionsForm: _functionsForm,
            commonTypesUri: _commonTypesUri,
            unionDefs: unionDefs,
            nullUnions: nullUnions,
            extras: _extras);
    }

    private List<JsonNode?> GetDocumentRoots()
    {
        var roots = new List<JsonNode?>();
        roots.AddRange(_components.Values.Select(c => (JsonNode?)c.Schema));
        roots.AddRange(_functions.Values.Select(f => (JsonNode?)f.Schema));
        roots.Add(_themeSchema);
        foreach (var kv in _extras)
        {
            roots.Add(kv.Value);
        }

        if (_unionDefs is not null)
        {
            roots.AddRange(_unionDefs.Values.Where(v => v is not null));
        }

        return roots;
    }

    private JsonObject BuildDocument()
    {
        var doc = new JsonObject();
        PopulateDocumentHeader(doc);

        var componentsObj = BuildComponentsDocument();
        if (componentsObj.Count > 0 || _declaresComponents)
        {
            doc["components"] = componentsObj;
        }

        var functionDocs = BuildFunctionsDocuments(out var hoistedFunctionDefs);
        if (functionDocs.Count > 0 || _functionsForm is not null)
        {
            doc["functions"] = BuildFunctionsSection(functionDocs);
        }

        ApplyTopLevelTheme(doc);

        var defsObj = BuildDefsDocument(hoistedFunctionDefs, componentsObj, functionDocs);
        if (defsObj.Count > 0 || _declaresDefs)
        {
            doc["$defs"] = defsObj;
        }

        return doc;
    }

    private void PopulateDocumentHeader(JsonObject doc)
    {
        SetIfNotNull(doc, "$schema", _schemaDialect);
        SetIfNotNull(doc, "$id", _schemaId);
        SetIfNotNull(doc, "protocolVersion", _declaredProtocolVersion);
        SetIfNotNull(doc, "title", _title);
        SetIfNotNull(doc, "description", _description);
        if (_declaresCatalogId)
        {
            doc["catalogId"] = _catalogId;
        }

        SetIfNotNull(doc, "instructions", _instructions);

        foreach (var kv in _extras)
        {
            doc[kv.Key] = kv.Value?.DeepClone();
        }
    }

    private static void SetIfNotNull(JsonObject doc, string key, string? value)
    {
        if (value is not null)
        {
            doc[key] = value;
        }
    }

    private JsonObject BuildComponentsDocument()
    {
        var componentsObj = new JsonObject();
        foreach (var (name, comp) in _components)
        {
            var restored = RestoreCatalogDefRefs(comp.Schema, _defs) as JsonObject ?? (JsonObject)comp.Schema.DeepClone();
            if (comp.AllowedParents is not null)
            {
                restored["allowedParents"] = new JsonArray(comp.AllowedParents.Select(p => (JsonNode)JsonValue.Create(p)!).ToArray());
            }

            if (comp.AllowedChildren is not null)
            {
                restored["allowedChildren"] = new JsonArray(comp.AllowedChildren.Select(c => (JsonNode)JsonValue.Create(c)!).ToArray());
            }

            if (comp.Metadata is not null)
            {
                restored["metadata"] = comp.Metadata.DeepClone();
            }

            componentsObj[name] = restored;
        }

        return componentsObj;
    }

    private Dictionary<string, JsonObject> BuildFunctionsDocuments(out JsonObject hoistedFunctionDefs)
    {
        hoistedFunctionDefs = new JsonObject();
        var functionDocs = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var (name, fn) in _functions)
        {
            functionDocs[name] = IsAuthoredFunction(fn)
                ? BuildAuthoredFunctionEntry(fn)
                : BuildCodeFunctionEntry(fn, Version == A2uiVersion.V10, hoistedFunctionDefs);
        }

        return functionDocs;
    }

    private JsonNode BuildFunctionsSection(Dictionary<string, JsonObject> functionDocs)
    {
        if (_functionsForm == "list")
        {
            var arr = new JsonArray();
            foreach (var (name, fn) in _functions)
            {
                arr.Add((JsonNode)BuildFunctionListItem(name, fn, functionDocs[name]));
            }

            return arr;
        }

        var fnsObj = new JsonObject();
        foreach (var (name, fnDoc) in functionDocs)
        {
            fnsObj[name] = fnDoc;
        }

        return fnsObj;
    }

    private static JsonObject BuildFunctionListItem(string name, FunctionApi fn, JsonObject fnDoc)
    {
        var item = new JsonObject { ["name"] = name };
        if (IsAuthoredFunction(fn))
        {
            foreach (var kv in fnDoc)
            {
                item[kv.Key] = kv.Value?.DeepClone();
            }

            return item;
        }

        if (!string.IsNullOrEmpty(fn.Description))
        {
            item["description"] = fn.Description;
        }

        item["returnType"] = fn.ReturnType;
        var argsNode = (fnDoc["properties"] as JsonObject)?["args"] as JsonObject;
        item["parameters"] = argsNode is not null
            ? argsNode.DeepClone()
            : new JsonObject { ["type"] = "object" };
        return item;
    }

    private void ApplyTopLevelTheme(JsonObject doc)
    {
        if (_themeSchema.Count == 0)
        {
            return;
        }

        if (_themeLocation == "theme")
        {
            doc["theme"] = _themeSchema.DeepClone();
        }
        else if (_themeLocation == "styles")
        {
            var props = _themeSchema["properties"] as JsonObject;
            doc["styles"] = (props ?? _themeSchema).DeepClone();
        }
    }

    private JsonObject BuildDefsDocument(
        JsonObject hoistedFunctionDefs,
        JsonObject componentsObj,
        Dictionary<string, JsonObject> functionDocs)
    {
        var defsObj = new JsonObject();
        foreach (var kv in _defs)
        {
            if (!UnionDefs.Contains(kv.Key))
            {
                defsObj[kv.Key] = kv.Value?.DeepClone();
            }
        }

        foreach (var kv in hoistedFunctionDefs)
        {
            if (!defsObj.ContainsKey(kv.Key))
            {
                defsObj[kv.Key] = kv.Value?.DeepClone();
            }
        }

        if (_themeLocation == "$defs" && _themeSchema.Count > 0)
        {
            defsObj["theme"] = _themeSchema.DeepClone();
        }

        foreach (var (unionName, unionNode) in BuildUnionDocuments(
                     componentsObj.Select(kv => kv.Key).ToList(),
                     functionDocs.Keys.ToList()))
        {
            defsObj[unionName] = unionNode?.DeepClone();
        }

        return defsObj;
    }

    private Dictionary<string, JsonNode?> BuildUnionDocuments(
        IReadOnlyList<string> componentNames,
        IReadOnlyList<string> functionNames)
    {
        var result = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        if (_unionDefs is null)
        {
            var v1 = Version == A2uiVersion.V10;
            if (componentNames.Count > 0 || v1)
            {
                result["anyComponent"] = BuildComponentUnion(componentNames);
            }

            if (functionNames.Count > 0 || v1)
            {
                result["anyFunction"] = BuildFunctionUnion(functionNames);
            }

            return result;
        }

        foreach (var (name, schema) in _unionDefs)
        {
            if (schema is not null || _nullUnions.Contains(name))
            {
                result[name] = schema?.DeepClone();
            }
            else if (name == "anyComponent")
            {
                result[name] = BuildComponentUnion(componentNames);
            }
            else if (name == "anyFunction")
            {
                result[name] = BuildFunctionUnion(functionNames);
            }
        }

        return result;
    }

    private JsonObject BuildValidationSchema()
    {
        var schema = new JsonObject
        {
            ["$schema"] = JsonSchemaDialect,
            ["catalogId"] = _catalogId,
        };

        if (!string.IsNullOrEmpty(_instructions))
        {
            schema["instructions"] = _instructions;
        }

        var ownDefs = new JsonObject();
        foreach (var kv in _defs)
        {
            if (!UnionDefs.Contains(kv.Key))
            {
                ownDefs[kv.Key] = NormalizeExternalSchemaRefs(RestoreCatalogDefRefs(kv.Value, _defs));
            }
        }

        if (_themeSchema.Count > 0)
        {
            var theme = NormalizeExternalSchemaRefs(_themeSchema.DeepClone()) as JsonObject ?? new JsonObject();
            if (Version != A2uiVersion.V08 &&
                (GetStringOrNull(theme, "type") == "object" || theme.ContainsKey("properties")) &&
                !theme.ContainsKey("additionalProperties") &&
                !theme.ContainsKey("unevaluatedProperties") &&
                !theme.ContainsKey("$ref"))
            {
                theme["additionalProperties"] = true;
            }

            ownDefs["theme"] = theme;
        }

        var commonTypesVersion = Version == A2uiVersion.V08 ? A2uiVersion.V09 : Version;
        var commonTypesFile = commonTypesVersion.CommonTypesSchemaFile()!;
        var rawCommonTypes = SchemaResourceLoader.LoadFromBundledResource(commonTypesVersion.Value(), commonTypesFile);
        var publishedCommonDefs = NormalizeExternalSchemaRefs(rawCommonTypes["$defs"]?.DeepClone()) as JsonObject ?? new JsonObject();

        var rootForResolution = new JsonObject
        {
            ["$defs"] = ownDefs.DeepClone(),
        };

        if (_components.Count > 0)
        {
            var compsObj = new JsonObject();
            foreach (var (name, comp) in _components)
            {
                var restored = RestoreCatalogDefRefs(comp.Schema, _defs);
                var normalized = NormalizeExternalSchemaRefs(restored) as JsonObject ?? new JsonObject();
                var inlined = InlineLocalRefs(normalized, rootForResolution, inlineLocalDefs: false) as JsonObject ?? normalized;
                inlined.Remove("$defs");
                compsObj[name] = inlined;
            }

            schema["components"] = compsObj;
        }

        if (_functions.Count > 0)
        {
            var fnsObj = new JsonObject();
            foreach (var (name, fn) in _functions)
            {
                JsonObject fnSchema;
                if (IsAuthoredFunction(fn) && fn.Schema is not null)
                {
                    fnSchema = NormalizeExternalSchemaRefs(fn.Schema.DeepClone()) as JsonObject ?? new JsonObject();
                }
                else
                {
                    fnSchema = NormalizeExternalSchemaRefs(
                        BuildCodeFunctionEntry(fn, Version == A2uiVersion.V10, ownDefs)) as JsonObject ?? new JsonObject();
                }

                if (fnSchema["$defs"] is JsonObject localFnDefs)
                {
                    foreach (var kv in localFnDefs)
                    {
                        if (!ownDefs.ContainsKey(kv.Key))
                        {
                            ownDefs[kv.Key] = kv.Value?.DeepClone();
                        }
                    }

                    fnSchema.Remove("$defs");
                }

                fnsObj[name] = fnSchema;
            }

            schema["functions"] = fnsObj;
        }

        if (_components.Count > 0)
        {
            ownDefs["anyComponent"] = BuildComponentUnion(_components.Keys.ToList());
        }

        if (_functions.Count > 0)
        {
            ownDefs["anyFunction"] = BuildFunctionUnion(_functions.Keys.ToList());
        }

        if (ownDefs.Count > 0)
        {
            schema["$defs"] = ownDefs;
        }

        FlattenValidationComponents(schema, publishedCommonDefs, Version);
        PropagateRefDescriptions(schema["components"], publishedCommonDefs);
        PropagateRefDescriptions(schema["functions"], publishedCommonDefs);
        PropagateRefDescriptions(schema["$defs"], publishedCommonDefs);

        var seeds = CollectDefsRefs(schema);
        BundleCommonTypes(schema, seeds, publishedCommonDefs);

        if (!string.IsNullOrEmpty(_declaredProtocolVersion))
        {
            schema["protocolVersion"] = Regex.Replace(_declaredProtocolVersion.Trim(), @"^[vV](?=\d)", "");
        }

        var v1 = Version == A2uiVersion.V10;
        if (schema["functions"] is JsonObject valFns)
        {
            foreach (var kv in valFns)
            {
                if (kv.Value is JsonObject entry)
                {
                    if (!v1 && _functions.TryGetValue(kv.Key, out var fn))
                    {
                        CloseFunctionCall(entry, fn.ReturnType);
                    }

                    NormalizeFunctionArgsClosure(entry);
                }
            }
        }

        return schema;
    }

    private void FlattenValidationComponents(
        JsonObject schema,
        JsonObject standardDefs,
        A2uiVersion protocolVersion)
    {
        if (schema["components"] is not JsonObject components)
        {
            return;
        }

        var localDefs = schema["$defs"] as JsonObject ?? new JsonObject();
        var usedLocalMixins = new HashSet<string>(StringComparer.Ordinal);
        var isV10 = protocolVersion == A2uiVersion.V10;

        foreach (var name in components.Select(kv => kv.Key).ToList())
        {
            if (components[name] is not JsonObject compSchema)
            {
                continue;
            }

            _components.TryGetValue(name, out var compObj);
            components[name] = FlattenSingleValidationComponent(
                name,
                compSchema,
                compObj,
                localDefs,
                standardDefs,
                usedLocalMixins,
                isV10);
        }

        PruneUnusedLocalMixins(schema, localDefs, usedLocalMixins);
    }

    private JsonObject FlattenSingleValidationComponent(
        string name,
        JsonObject compSchema,
        ComponentApi? compObj,
        JsonObject localDefs,
        JsonObject standardDefs,
        HashSet<string> usedLocalMixins,
        bool isV10)
    {
        if (compObj is not null)
        {
            CollectAllOfLocalMixinRefs(compObj.Schema, localDefs, usedLocalMixins);
        }

        var unmerged = new List<JsonObject>();
        var (mixins, local, commonInline, specificInline) = CollectComponentSubSchemas(
            compSchema,
            localDefs,
            standardDefs,
            new HashSet<string>(StringComparer.Ordinal),
            usedLocalMixins,
            unmerged);

        var (description, compConst, rawProps, reqSet) = MergeSubSchemaGroups(
            name,
            mixins,
            local,
            commonInline,
            specificInline);

        var orderedProps = OrderMergedProperties(rawProps, specificInline, local, commonInline, mixins);
        return BuildFlattenedComponentSchema(
            compSchema,
            compObj,
            description,
            compConst,
            orderedProps,
            reqSet,
            unmerged,
            isV10);
    }

    private static (
        string? Description,
        string CompConst,
        Dictionary<string, JsonNode?> RawProps,
        HashSet<string> ReqSet) MergeSubSchemaGroups(
        string defaultName,
        List<JsonObject> mixins,
        List<JsonObject> local,
        List<JsonObject> commonInline,
        List<JsonObject> specificInline)
    {
        string? description = null;
        var compConst = defaultName;
        var rawProps = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        var reqSet = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (isMixin, group) in new[]
                 {
                     (true, mixins),
                     (false, local),
                     (false, commonInline),
                     (false, specificInline),
                 })
        {
            var skipKeys = isMixin ? ComponentEnvelopeKeys : BaseComponentEnvelopeKeys;
            foreach (var piece in group)
            {
                MergeSingleSubSchemaPiece(piece, skipKeys, ref description, ref compConst, rawProps, reqSet);
            }
        }

        return (description, compConst, rawProps, reqSet);
    }

    private static void MergeSingleSubSchemaPiece(
        JsonObject piece,
        HashSet<string> skipKeys,
        ref string? description,
        ref string compConst,
        Dictionary<string, JsonNode?> rawProps,
        HashSet<string> reqSet)
    {
        var pieceDesc = GetStringOrNull(piece, "description");
        if (!string.IsNullOrEmpty(pieceDesc))
        {
            description = pieceDesc;
        }

        if (piece["properties"] is JsonObject pieceProps)
        {
            if (pieceProps["component"] is JsonObject compProp &&
                GetStringOrNull(compProp, "const") is { } cVal)
            {
                compConst = cVal;
            }

            var hasInlineId = pieceProps.ContainsKey("id");
            foreach (var propKv in pieceProps)
            {
                if (skipKeys.Contains(propKv.Key) ||
                    (propKv.Key is "catalogId" or "@catalogId" &&
                     IsStandardMixinPropertySchema(propKv.Key, propKv.Value, hasInlineId)))
                {
                    continue;
                }

                rawProps[propKv.Key] = propKv.Value?.DeepClone();
            }
        }

        if (piece["required"] is JsonArray pieceReq)
        {
            foreach (var reqNode in pieceReq)
            {
                if (reqNode is JsonValue rv && rv.TryGetValue<string>(out var reqName) && !skipKeys.Contains(reqName))
                {
                    reqSet.Add(reqName);
                }
            }
        }
    }

    private static Dictionary<string, JsonNode?> OrderMergedProperties(
        Dictionary<string, JsonNode?> rawProps,
        List<JsonObject> specificInline,
        List<JsonObject> local,
        List<JsonObject> commonInline,
        List<JsonObject> mixins)
    {
        var orderedProps = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var group in new[] { specificInline, local, commonInline, mixins })
        {
            foreach (var piece in group)
            {
                if (piece["properties"] is not JsonObject pieceProps)
                {
                    continue;
                }

                foreach (var propKv in pieceProps)
                {
                    if (rawProps.TryGetValue(propKv.Key, out var propVal) && !orderedProps.ContainsKey(propKv.Key))
                    {
                        orderedProps[propKv.Key] = propVal;
                    }
                }
            }
        }

        foreach (var (propName, propVal) in rawProps)
        {
            orderedProps.TryAdd(propName, propVal);
        }

        return orderedProps;
    }

    private static JsonObject BuildFlattenedComponentSchema(
        JsonObject compSchema,
        ComponentApi? compObj,
        string? description,
        string compConst,
        Dictionary<string, JsonNode?> orderedProps,
        HashSet<string> reqSet,
        List<JsonObject> unmerged,
        bool isV10)
    {
        var flattened = new JsonObject { ["type"] = "object" };
        foreach (var kv in compSchema)
        {
            if (!MergedComponentKeys.Contains(kv.Key))
            {
                flattened[kv.Key] = kv.Value?.DeepClone();
            }
        }

        if (description is not null)
        {
            flattened["description"] = description;
        }

        var finalProps = new JsonObject
        {
            ["id"] = new JsonObject { ["$ref"] = "#/$defs/ComponentId" },
        };
        foreach (var (propName, propVal) in orderedProps)
        {
            finalProps[propName] = propVal?.DeepClone();
        }

        finalProps["component"] = new JsonObject { ["const"] = compConst };
        flattened["properties"] = finalProps;

        var reqArray = new JsonArray((JsonNode)"id");
        foreach (var r in reqSet.OrderBy(x => x, StringComparer.Ordinal))
        {
            reqArray.Add((JsonNode)r);
        }

        reqArray.Add((JsonNode)"component");
        flattened["required"] = reqArray;

        if (unmerged.Count > 0)
        {
            flattened["allOf"] = new JsonArray(unmerged.Select(u => (JsonNode)u.DeepClone()).ToArray());
        }

        var closure = ResolveFlattenedClosure(compSchema, isV10);
        if (closure is not null)
        {
            flattened["unevaluatedProperties"] = closure;
        }

        CopyStringListPropertyIfPresent(flattened, "allowedParents", ReadStringList(compSchema["allowedParents"]) ?? compObj?.AllowedParents);
        CopyStringListPropertyIfPresent(flattened, "allowedChildren", ReadStringList(compSchema["allowedChildren"]) ?? compObj?.AllowedChildren);

        return flattened;
    }

    private static JsonNode? ResolveFlattenedClosure(JsonObject compSchema, bool isV10)
    {
        JsonNode? closure = compSchema.ContainsKey("unevaluatedProperties")
            ? compSchema["unevaluatedProperties"]?.DeepClone()
            : compSchema["additionalProperties"]?.DeepClone();

        return closure is null && !isV10
            ? JsonValue.Create(false)
            : closure;
    }

    private static void CopyStringListPropertyIfPresent(JsonObject target, string key, IReadOnlyList<string>? values)
    {
        if (values is { Count: > 0 })
        {
            target[key] = new JsonArray(values.Select(v => (JsonNode)JsonValue.Create(v)!).ToArray());
        }
    }

    private static void PruneUnusedLocalMixins(
        JsonObject schema,
        JsonObject localDefs,
        HashSet<string> usedLocalMixins)
    {
        if (localDefs.Count == 0 || usedLocalMixins.Count == 0)
        {
            return;
        }

        var roots = new List<JsonNode?>
        {
            schema["components"],
            schema["functions"],
            localDefs["theme"],
        };
        var stillReachable = GetReachableDefs(roots, localDefs);
        foreach (var defName in usedLocalMixins)
        {
            if (localDefs.ContainsKey(defName) &&
                !stillReachable.Contains(defName) &&
                !UnionDefs.Contains(defName) &&
                defName != "theme")
            {
                localDefs.Remove(defName);
            }
        }
    }

    private void BundleCommonTypes(
        JsonObject schema,
        HashSet<string> seeds,
        JsonObject publishedCommonDefs)
    {
        var defs = schema["$defs"] as JsonObject;
        if (defs is null)
        {
            defs = new JsonObject();
            schema["$defs"] = defs;
        }

        var own = defs.Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal);
        var chosen = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        var queue = new Queue<string>(seeds.OrderBy(x => x, StringComparer.Ordinal));
        while (queue.Count > 0)
        {
            var name = queue.Dequeue();
            if (own.Contains(name) || chosen.ContainsKey(name))
            {
                continue;
            }

            if (publishedCommonDefs.TryGetPropertyValue(name, out var pubNode) && pubNode is not null)
            {
                chosen[name] = pubNode.DeepClone();
            }
            else if (UnionDefs.Contains(name))
            {
                chosen[name] = new JsonObject { ["not"] = new JsonObject() };
            }
            else
            {
                continue;
            }

            foreach (var next in CollectDefsRefs(chosen[name]).OrderBy(x => x, StringComparer.Ordinal))
            {
                queue.Enqueue(next);
            }
        }

        foreach (var name in chosen.Keys.OrderBy(x => x, StringComparer.Ordinal))
        {
            defs[name] = chosen[name]?.DeepClone();
        }
    }

    /// <summary>
    /// Returns a copy of this catalog pruned to only the allowed components, messages, and referenced common types.
    /// </summary>
    public A2uiCatalog WithPruning(
        IReadOnlyList<string>? allowedComponents = null,
        IReadOnlyList<string>? allowedMessages = null)
    {
        var result = this;
        if (allowedComponents is { Count: > 0 })
        {
            result = result.WithPrunedComponents(allowedComponents);
        }

        if (allowedMessages is { Count: > 0 })
        {
            result = result.WithPrunedMessages(allowedMessages);
        }

        return result.WithPrunedCommonTypes();
    }

    /// <summary>
    /// Renders the protocol, common types, and catalog schemas as an LLM system-prompt instruction block.
    /// </summary>
    public string RenderAsLlmInstructions()
    {
        var compact = new JsonSerializerOptions { WriteIndented = false };
        var sb = new StringBuilder();
        sb.AppendLine(A2uiConstants.A2uiSchemaBlockStart);
        sb.AppendLine();
        sb.AppendLine("### Server To Client Schema:");
        sb.AppendLine(ServerToClientSchema.ToJsonString(compact));
        if (CommonTypesSchema["$defs"] is JsonObject defs && defs.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("### Common Types Schema:");
            sb.AppendLine(CommonTypesSchema.ToJsonString(compact));
        }

        sb.AppendLine();
        sb.AppendLine("### Catalog Schema:");
        sb.AppendLine(CatalogSchema.ToJsonString(compact));
        sb.AppendLine();
        sb.Append(A2uiConstants.A2uiSchemaBlockEnd);
        return sb.ToString();
    }

    /// <summary>
    /// Loads and concatenates example payloads from <paramref name="path"/>, optionally validating each file.
    /// </summary>
    public string LoadExamples(string? path, bool validate = false)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        var files = ResolveExampleFiles(path).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        if (files.Count == 0)
        {
            return string.Empty;
        }

        var merged = new List<string>();
        foreach (var file in files)
        {
            if (!File.Exists(file))
            {
                continue;
            }

            var content = File.ReadAllText(file);
            if (validate)
            {
                try
                {
                    Validator.Validate(JsonNode.Parse(content) ?? throw new InvalidOperationException("Invalid JSON example."));
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"Failed to validate example {file}: {ex.Message}", ex);
                }
            }

            var basename = Path.GetFileNameWithoutExtension(file);
            merged.Add($"---BEGIN {basename}---\n{content}\n---END {basename}---");
        }

        return string.Join("\n\n", merged);
    }

    private void PopulateComponentsAndFunctionsFromCatalogSchema(JsonObject catalogSchema, bool validateIdentifiers)
    {
        var rawDefs = catalogSchema["$defs"] as JsonObject;
        var permittedNames = GetUnionMemberNames(rawDefs?["anyComponent"], "#/components/");
        var permittedFuncNames = GetUnionMemberNames(rawDefs?["anyFunction"], "#/functions/");

        if (catalogSchema[A2uiConstants.CatalogComponentsKey] is JsonObject compsObj)
        {
            foreach (var kv in compsObj)
            {
                if (kv.Value is JsonObject compSchema &&
                    (permittedNames.Count == 0 || permittedNames.Contains(kv.Key)))
                {
                    _components[kv.Key] = new ComponentApi(
                        kv.Key,
                        compSchema,
                        ReadStringList(compSchema["allowedParents"]),
                        ReadStringList(compSchema["allowedChildren"]),
                        fromDocument: true,
                        metadata: compSchema["metadata"] as JsonObject);
                }
            }
        }

        if (catalogSchema["functions"] is not null)
        {
            foreach (var (name, spec) in GetFunctionEntries(catalogSchema["functions"], _catalogId))
            {
                if (permittedFuncNames.Count == 0 || permittedFuncNames.Contains(name))
                {
                    _functions[name] = new FunctionApi(
                        name: name,
                        returnType: GetDeclaredReturnType(spec),
                        schema: spec,
                        allowedCallers: GetStringOrNull(spec, "allowedCallers"),
                        requiresUserActivation: spec["requiresUserActivation"] is JsonValue ruv && ruv.TryGetValue<bool>(out var rub) && rub,
                        description: GetStringOrNull(spec, "description"),
                        isDefinition: true,
                        fromDocument: true);
                }
            }
        }
    }

    private static bool IsAuthoredFunction(FunctionApi function)
    {
        if (function.IsDefinition.HasValue)
        {
            return function.IsDefinition.Value && function.Schema is not null;
        }

        if (function.Schema is not JsonObject schema)
        {
            return false;
        }

        if (schema["properties"] is JsonObject props &&
            (props.ContainsKey("call") || props.ContainsKey("@call") || props.ContainsKey("args")))
        {
            return true;
        }

        return schema.ContainsKey("returnType") ||
               schema.ContainsKey("parameters") ||
               schema.ContainsKey("allowedCallers") ||
               schema.ContainsKey("requiresUserActivation");
    }

    private static JsonObject BuildAuthoredFunctionEntry(FunctionApi function)
    {
        var entry = function.Schema is not null
            ? (JsonObject)function.Schema.DeepClone()
            : new JsonObject();
        if (function.Description is not null)
        {
            entry["description"] = function.Description;
        }

        var declaredReturnType = GetDeclaredReturnType(entry) ?? "any";
        if (function.ReturnType != declaredReturnType)
        {
            if (!entry.ContainsKey("returnType") &&
                entry["properties"] is JsonObject props &&
                props["returnType"] is JsonObject rtObj &&
                rtObj.ContainsKey("const"))
            {
                rtObj["const"] = function.ReturnType;
            }
            else
            {
                entry["returnType"] = function.ReturnType;
            }
        }

        var declaredAllowedCallers = GetStringOrNull(entry, "allowedCallers") ?? "rendererOnly";
        if (function.AllowedCallers != declaredAllowedCallers)
        {
            entry["allowedCallers"] = function.AllowedCallers;
        }

        var declaredUserActivation = entry["requiresUserActivation"] is JsonValue ruv &&
            ruv.TryGetValue<bool>(out var rub) && rub;
        if (function.RequiresUserActivation != declaredUserActivation)
        {
            entry["requiresUserActivation"] = function.RequiresUserActivation;
        }

        return entry;
    }

    private static JsonObject BuildCodeFunctionEntry(
        FunctionApi function,
        bool v1,
        JsonObject hoistedDefs)
    {
        var schema = function.Schema is not null
            ? (JsonObject)function.Schema.DeepClone()
            : new JsonObject();
        if (schema["$defs"] is JsonObject topDefs)
        {
            foreach (var kv in topDefs)
            {
                if (!hoistedDefs.ContainsKey(kv.Key))
                {
                    hoistedDefs[kv.Key] = kv.Value?.DeepClone();
                }
            }

            schema.Remove("$defs");
        }

        var props = schema["properties"] as JsonObject;
        var isCall = props is not null && (props.ContainsKey("@call") || props.ContainsKey("call"));
        JsonObject document;
        if (!isCall)
        {
            var argsSource = schema.ContainsKey("parameters") && !schema.ContainsKey("properties")
                ? schema["parameters"] as JsonObject
                : schema;
            var args = argsSource is not null ? (JsonObject)argsSource.DeepClone() : new JsonObject();
            if (args["$defs"] is JsonObject argsDefs)
            {
                foreach (var kv in argsDefs)
                {
                    if (!hoistedDefs.ContainsKey(kv.Key))
                    {
                        hoistedDefs[kv.Key] = kv.Value?.DeepClone();
                    }
                }

                args.Remove("$defs");
            }

            if (args.Count == 0)
            {
                args["additionalProperties"] = true;
            }

            if (!args.ContainsKey("type"))
            {
                args["type"] = "object";
            }

            document = new JsonObject { ["type"] = "object" };
            if (v1)
            {
                document["properties"] = new JsonObject
                {
                    ["@call"] = new JsonObject { ["const"] = function.Name },
                    ["args"] = args,
                };
                document["required"] = new JsonArray("@call", "args");
            }
            else
            {
                document["properties"] = new JsonObject
                {
                    ["call"] = new JsonObject { ["const"] = function.Name },
                    ["args"] = args,
                    ["returnType"] = new JsonObject { ["const"] = function.ReturnType },
                };
                document["required"] = new JsonArray("call", "args");
                document["unevaluatedProperties"] = false;
            }
        }
        else
        {
            document = schema;
        }

        if (!string.IsNullOrEmpty(function.Description) && !document.ContainsKey("description"))
        {
            document["description"] = function.Description;
        }

        if (v1)
        {
            if (!document.ContainsKey("returnType"))
            {
                document["returnType"] = function.ReturnType;
            }

            if (function.AllowedCallers != "rendererOnly" && !document.ContainsKey("allowedCallers"))
            {
                document["allowedCallers"] = function.AllowedCallers;
            }

            if (function.RequiresUserActivation && !document.ContainsKey("requiresUserActivation"))
            {
                document["requiresUserActivation"] = true;
            }
        }

        return document;
    }

    private static List<FunctionApi> WithAgentFunctions(
        string catalogId,
        IReadOnlyList<FunctionApi> functions,
        IReadOnlyList<AgentFunction>? agentFunctions)
    {
        var merged = functions.ToList();
        if (agentFunctions is null || agentFunctions.Count == 0)
        {
            return merged;
        }

        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < merged.Count; i++)
        {
            positions[merged[i].Name] = i;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var agentFn in agentFunctions)
        {
            if (agentFn is null)
            {
                throw new A2uiCatalogError($"Catalog '{catalogId}' was given a null agent function.");
            }

            if (!seen.Add(agentFn.Name))
            {
                throw DuplicateAgentFunctionError(catalogId, agentFn.Name);
            }

            if (!positions.TryGetValue(agentFn.Name, out var position))
            {
                if (agentFn.Declaration is not null)
                {
                    throw new A2uiCatalogError(
                        $"Catalog '{catalogId}' has no function named '{agentFn.Name}' for the agent function built with AgentFunction.FromApi to replace.");
                }

                positions[agentFn.Name] = merged.Count;
                merged.Add(agentFn);
            }
            else if (ReferenceEquals(agentFn.Declaration, merged[position]))
            {
                merged[position] = agentFn;
            }
            else if (agentFn.Declaration is not null)
            {
                throw new A2uiCatalogError(
                    $"Agent function '{agentFn.Name}' was built with AgentFunction.FromApi from a different declaration than the one in catalog '{catalogId}'.");
            }
            else
            {
                throw AgentFunctionNameTakenError(catalogId, agentFn.Name);
            }
        }

        return merged;
    }

    private static A2uiCatalogError AgentFunctionNameTakenError(string catalogId, string name) =>
        new($"Catalog '{catalogId}' already declares a function named '{name}', so an agent function can't use that name.");

    private static A2uiCatalogError DuplicateAgentFunctionError(string catalogId, string name) =>
        new($"Catalog '{catalogId}' was given more than one agent function named '{name}'. Each agent function needs a name of its own.");

    private static JsonObject? GetAgentFunctionArgsSchema(AgentFunction fn)
    {
        if (fn.Schema is not JsonObject schema)
        {
            return null;
        }

        if (schema["properties"] is JsonObject props && props["args"] is JsonObject propArgs)
        {
            return propArgs;
        }

        if (schema["args"] is JsonObject directArgs)
        {
            return directArgs;
        }

        if (schema["parameters"] is JsonObject paramArgs)
        {
            return paramArgs;
        }

        if (schema["properties"] is JsonObject callProps &&
            (callProps.ContainsKey("@call") || callProps.ContainsKey("call")))
        {
            return null;
        }

        return schema;
    }

    private static Dictionary<string, JsonNode> GetAgentFunctionLocalDefs(AgentFunction fn)
    {
        var result = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
        var sources = new List<JsonObject>();
        if (fn.Schema is not null)
        {
            sources.Add(fn.Schema);
        }

        var argsSchema = GetAgentFunctionArgsSchema(fn);
        if (argsSchema is not null && !ReferenceEquals(argsSchema, fn.Schema))
        {
            sources.Add(argsSchema);
        }

        foreach (var source in sources)
        {
            if (source["$defs"] is JsonObject defs)
            {
                foreach (var kv in defs)
                {
                    if (kv.Value is not null)
                    {
                        result[kv.Key] = kv.Value;
                    }
                }
            }
        }

        return result;
    }

    private static void CheckAgentFunctionLocalDefs(
        AgentFunction fn,
        JsonObject catalogDefs,
        Dictionary<string, (string FnName, JsonNode DefSchema)> seen)
    {
        foreach (var (defName, defSchema) in GetAgentFunctionLocalDefs(fn))
        {
            if (catalogDefs.TryGetPropertyValue(defName, out var catDef) &&
                catDef is not null &&
                !JsonNode.DeepEquals(catDef, defSchema))
            {
                throw new A2uiCatalogError(
                    $"Agent function '{fn.Name}' defines $defs '{defName}' differently from the catalog.");
            }

            if (seen.TryGetValue(defName, out var prev) &&
                !JsonNode.DeepEquals(prev.DefSchema, defSchema))
            {
                throw new A2uiCatalogError(
                    $"Agent function '{fn.Name}' defines $defs '{defName}' differently from agent function '{prev.FnName}'.");
            }

            seen.TryAdd(defName, (fn.Name, defSchema));
        }
    }

    private static IReadOnlyList<string> ExtractParameterNames(
        JsonObject? schema,
        JsonObject? catalogDefs = null,
        JsonObject? outerDefs = null)
    {
        if (schema is null)
        {
            return [];
        }

        var defs = new JsonObject();
        foreach (var source in new[] { catalogDefs, outerDefs, schema["$defs"] as JsonObject })
        {
            if (source is not null)
            {
                foreach (var kv in source)
                {
                    defs[kv.Key] = kv.Value?.DeepClone();
                }
            }
        }

        var names = new List<string>();
        var visited = new HashSet<string>(StringComparer.Ordinal);

        void ExtractProperties(JsonNode? node)
        {
            if (node is not JsonObject obj)
            {
                return;
            }

            var refStr = GetStringOrNull(obj, "$ref");
            if (refStr is not null && refStr.StartsWith("#/$defs/", StringComparison.Ordinal) && visited.Add(refStr))
            {
                var target = FollowDefsPointer(defs, refStr);
                if (target is JsonObject targetObj)
                {
                    ExtractProperties(targetObj);
                }
            }

            if (obj["properties"] is JsonObject props)
            {
                names.AddRange(props.Select(kv => kv.Key));
            }

            foreach (var keyword in new[] { "allOf", "anyOf", "oneOf" })
            {
                if (obj[keyword] is JsonArray arr)
                {
                    foreach (var member in arr)
                    {
                        ExtractProperties(member);
                    }
                }
            }
        }

        if (schema["properties"] is JsonObject ||
            GetStringOrNull(schema, "$ref") is not null ||
            schema["allOf"] is JsonArray ||
            schema["anyOf"] is JsonArray ||
            schema["oneOf"] is JsonArray)
        {
            ExtractProperties(schema);
            return names;
        }

        if (schema.Count > 0 &&
            GetStringOrNull(schema, "type") is null &&
            !schema.ContainsKey("$ref") &&
            !schema.ContainsKey("allOf") &&
            !schema.ContainsKey("oneOf") &&
            !schema.ContainsKey("anyOf") &&
            !schema.ContainsKey("not") &&
            schema.All(kv => kv.Value is JsonObject || (kv.Value is JsonValue v && v.TryGetValue<bool>(out _))))
        {
            return schema.Select(kv => kv.Key).ToList();
        }

        return [];
    }

    private static JsonNode? FollowDefsPointer(JsonObject defs, string reference)
    {
        JsonNode? current = defs;
        foreach (var token in reference["#/$defs/".Length..].Split('/'))
        {
            var key = token.Replace("~1", "/").Replace("~0", "~");
            if (current is JsonObject obj)
            {
                current = obj[key];
            }
            else if (current is JsonArray arr && int.TryParse(key, out var idx) && idx >= 0 && idx < arr.Count)
            {
                current = arr[idx];
            }
            else
            {
                return null;
            }
        }

        return current;
    }

    private static void CheckV10ExternalRefs(JsonNode? node, string pointer = "")
    {
        switch (node)
        {
            case JsonObject obj:
                if (GetStringOrNull(obj, "$ref") is { } refStr && !IsSupportedV10Ref(refStr))
                {
                    throw new A2uiCatalogError(
                        $"Unsupported external $ref '{refStr}' at {pointer}/$ref: a v1.0 catalog may only reference its own components and functions (#/...) or common_types.json.");
                }

                foreach (var kv in obj)
                {
                    var escaped = kv.Key.Replace("~", "~0").Replace("/", "~1");
                    CheckV10ExternalRefs(kv.Value, $"{pointer}/{escaped}");
                }

                break;

            case JsonArray arr:
                for (var i = 0; i < arr.Count; i++)
                {
                    CheckV10ExternalRefs(arr[i], $"{pointer}/{i}");
                }

                break;
        }
    }

    private static bool IsSupportedV10Ref(string reference)
    {
        var document = reference.Split('#', 2)[0];
        if (string.IsNullOrEmpty(document) || document == "catalog.json")
        {
            return true;
        }

        var lastSegment = document.Split('/').Last();
        return lastSegment == "common_types.json";
    }

    private static HashSet<string> GetUnionMemberNames(JsonNode? unionNode, string prefix)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (unionNode is JsonObject unionObj && unionObj["oneOf"] is JsonArray oneOf)
        {
            foreach (var item in oneOf)
            {
                if (item is JsonObject itemObj &&
                    GetStringOrNull(itemObj, "$ref") is { } refStr &&
                    refStr.StartsWith(prefix, StringComparison.Ordinal))
                {
                    names.Add(refStr.Split('/').Last());
                }
            }
        }

        return names;
    }

    private static List<(string Name, JsonObject Spec)> GetFunctionEntries(JsonNode? raw, string catalogId)
    {
        if (raw is null)
        {
            return [];
        }

        var entries = new List<(string Name, JsonObject Spec)>();
        if (raw is JsonObject map)
        {
            foreach (var kv in map)
            {
                if (kv.Value is not JsonObject spec)
                {
                    throw new A2uiCatalogError(
                        $"Catalog '{catalogId}' function '{kv.Key}' must be a JSON schema object.");
                }

                entries.Add((kv.Key, (JsonObject)spec.DeepClone()));
            }

            return entries;
        }

        if (raw is JsonArray list)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i] is not JsonObject entry)
                {
                    throw new A2uiCatalogError(
                        $"Catalog '{catalogId}' function definition {i} must be an object.");
                }

                var name = GetStringOrNull(entry, "name");
                if (string.IsNullOrEmpty(name))
                {
                    throw new A2uiCatalogError(
                        $"Catalog '{catalogId}' function definition {i} is missing a non-empty 'name' string.");
                }

                if (!seen.Add(name))
                {
                    throw new A2uiCatalogError(
                        $"Catalog '{catalogId}' function definition {i} duplicates the name '{name}'.");
                }

                var withoutName = new JsonObject();
                foreach (var kv in entry)
                {
                    if (kv.Key != "name")
                    {
                        withoutName[kv.Key] = kv.Value?.DeepClone();
                    }
                }

                entries.Add((name, withoutName));
            }

            return entries;
        }

        throw new A2uiCatalogError(
            $"Catalog '{catalogId}' 'functions' must be an object or a list of definitions.");
    }

    private static string? GetDeclaredReturnType(JsonObject spec)
    {
        if (GetStringOrNull(spec, "returnType") is { } topRt)
        {
            return topRt;
        }

        if (spec["properties"] is JsonObject props &&
            props["returnType"] is JsonObject rtObj &&
            GetStringOrNull(rtObj, "const") is { } constRt)
        {
            return constRt;
        }

        return null;
    }

    private static JsonObject BuildComponentUnion(IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return new JsonObject { ["not"] = new JsonObject() };
        }

        return new JsonObject
        {
            ["oneOf"] = new JsonArray(names.Select(n => (JsonNode)new JsonObject { ["$ref"] = $"#/components/{n}" }).ToArray()),
            ["discriminator"] = new JsonObject { ["propertyName"] = "component" },
        };
    }

    private static JsonObject BuildFunctionUnion(IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return new JsonObject { ["not"] = new JsonObject() };
        }

        return new JsonObject
        {
            ["oneOf"] = new JsonArray(names.Select(n => (JsonNode)new JsonObject { ["$ref"] = $"#/functions/{n}" }).ToArray()),
        };
    }

    private static bool IsObjectSchema(JsonObject node) =>
        node.ContainsKey("properties") || node.ContainsKey("allOf") || GetStringOrNull(node, "type") == "object";

    private static JsonNode? InlineLeafCatalogDefs(
        JsonNode? node,
        JsonObject defs,
        HashSet<string>? visited = null,
        bool isPropertiesMap = false,
        bool underProperty = false)
    {
        if (node is JsonArray arr)
        {
            return new JsonArray(
                arr.Select(item => InlineLeafCatalogDefs(item, defs, visited, underProperty: underProperty))
                   .ToArray());
        }

        if (node is not JsonObject obj)
        {
            return node?.DeepClone();
        }

        if (!isPropertiesMap && underProperty)
        {
            var rawRef = GetStringOrNull(obj, "$ref");
            if (rawRef is not null &&
                rawRef.StartsWith("#/$defs/", StringComparison.Ordinal) &&
                obj.All(kv => kv.Key is "$ref" or "description" or "default"))
            {
                var tail = rawRef["#/$defs/".Length..];
                if (!tail.Contains('/'))
                {
                    var defName = tail.Replace("~1", "/").Replace("~0", "~");
                    if (defs.TryGetPropertyValue(defName, out var targetNode) &&
                        targetNode is JsonObject targetObj &&
                        !UnionDefs.Contains(defName) &&
                        defName != "theme" &&
                        !PreservedTypeRefs.Contains(defName) &&
                        (visited is null || !visited.Contains(defName)) &&
                        !targetObj.ContainsKey(CatalogDefMarker))
                    {
                        var nextVisited = visited is null
                            ? new HashSet<string>(StringComparer.Ordinal) { defName }
                            : new HashSet<string>(visited, StringComparer.Ordinal) { defName };
                        var resolvedTarget = InlineLeafCatalogDefs(
                            targetObj,
                            defs,
                            nextVisited,
                            underProperty: true) as JsonObject;
                        if (resolvedTarget is not null && !resolvedTarget.ContainsKey("$ref"))
                        {
                            var inlined = (JsonObject)resolvedTarget.DeepClone();
                            foreach (var kv in obj)
                            {
                                if (kv.Key != "$ref")
                                {
                                    inlined[kv.Key] = kv.Value?.DeepClone();
                                }
                            }

                            inlined[CatalogDefMarker] = defName;
                            return inlined;
                        }
                    }
                }
            }
        }

        var result = new JsonObject();
        foreach (var kv in obj)
        {
            result[kv.Key] = InlineLeafCatalogDefs(
                kv.Value,
                defs,
                visited,
                isPropertiesMap: !isPropertiesMap && kv.Key == "properties",
                underProperty: underProperty || isPropertiesMap);
        }

        return result;
    }

    private static JsonNode? RestoreCatalogDefRefs(
        JsonNode? node,
        JsonObject defs,
        bool isPropertiesMap = false)
    {
        if (node is JsonArray arr)
        {
            return new JsonArray(arr.Select(item => RestoreCatalogDefRefs(item, defs)).ToArray());
        }

        if (node is not JsonObject obj)
        {
            return node?.DeepClone();
        }

        if (!isPropertiesMap && GetStringOrNull(obj, CatalogDefMarker) is { Length: > 0 } defName)
        {
            JsonObject? targetMap = null;
            if (defs.TryGetPropertyValue(defName, out var targetNode) && targetNode is JsonObject targetObj)
            {
                targetMap = InlineLeafCatalogDefs(
                    targetObj,
                    defs,
                    new HashSet<string>(StringComparer.Ordinal) { defName },
                    underProperty: true) as JsonObject ?? targetObj;
            }

            var escapedName = defName.Replace("~", "~0").Replace("/", "~1");
            var refNode = new JsonObject
            {
                ["$ref"] = $"#/$defs/{escapedName}",
            };

            foreach (var key in new[] { "description", "default" })
            {
                if (obj.TryGetPropertyValue(key, out var valNode))
                {
                    var targetVal = targetMap?[key];
                    if (!JsonNode.DeepEquals(valNode, targetVal))
                    {
                        refNode[key] = valNode?.DeepClone();
                    }
                }
            }

            return refNode;
        }

        var result = new JsonObject();
        foreach (var kv in obj)
        {
            result[kv.Key] = RestoreCatalogDefRefs(
                kv.Value,
                defs,
                isPropertiesMap: !isPropertiesMap && kv.Key == "properties");
        }

        return result;
    }

    private static string LocalizeRef(string reference)
    {
        if (!reference.Contains("#/$defs/", StringComparison.Ordinal) || reference.StartsWith("#/", StringComparison.Ordinal))
        {
            return reference;
        }

        var parts = reference.Split('#', 2);
        var document = parts[0];
        var fragment = parts[1];
        if (!document.EndsWith("common_types.json", StringComparison.Ordinal) &&
            !document.EndsWith("catalog.json", StringComparison.Ordinal))
        {
            return reference;
        }

        return $"#{fragment}";
    }

    internal static JsonNode? NormalizeExternalSchemaRefs(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                var result = new JsonObject();
                foreach (var kv in obj)
                {
                    if (kv.Key == "$ref" && kv.Value is JsonValue val && val.TryGetValue<string>(out var refStr))
                    {
                        result[kv.Key] = LocalizeRef(refStr);
                    }
                    else
                    {
                        result[kv.Key] = NormalizeExternalSchemaRefs(kv.Value);
                    }
                }

                return result;

            case JsonArray arr:
                return new JsonArray(arr.Select(NormalizeExternalSchemaRefs).ToArray());

            default:
                return node?.DeepClone();
        }
    }

    private static JsonNode? InlineLocalRefs(
        JsonNode? node,
        JsonObject rootCatalog,
        HashSet<string>? visited = null,
        bool inlineLocalDefs = true)
    {
        visited ??= new HashSet<string>(StringComparer.Ordinal);
        if (node is JsonObject obj)
        {
            if (GetStringOrNull(obj, "$ref") is { } refPath && refPath.StartsWith("#/", StringComparison.Ordinal))
            {
                var refName = refPath.Split('/').Last();
                if (refPath.StartsWith("#/$defs/", StringComparison.Ordinal) &&
                    (PreservedTypeRefs.Contains(refName) || !inlineLocalDefs))
                {
                    return obj.DeepClone();
                }

                if (visited.Contains(refPath))
                {
                    return obj.DeepClone();
                }

                var nextVisited = new HashSet<string>(visited, StringComparer.Ordinal) { refPath };
                var resolvedNode = QueryJsonPointer(rootCatalog, refPath);
                if (resolvedNode is not null)
                {
                    resolvedNode = InlineLocalRefs(resolvedNode, rootCatalog, nextVisited, inlineLocalDefs);
                    if (resolvedNode is JsonObject resolvedObj)
                    {
                        var res = (JsonObject)resolvedObj.DeepClone();
                        foreach (var kv in obj)
                        {
                            if (kv.Key == "$ref")
                            {
                                continue;
                            }

                            var inlinedVal = InlineLocalRefs(kv.Value, rootCatalog, visited, inlineLocalDefs);
                            if (res[kv.Key] is JsonObject existingObj && inlinedVal is JsonObject newObj)
                            {
                                foreach (var subKv in newObj)
                                {
                                    existingObj[subKv.Key] = subKv.Value?.DeepClone();
                                }
                            }
                            else
                            {
                                res[kv.Key] = inlinedVal?.DeepClone();
                            }
                        }

                        return res;
                    }

                    return resolvedNode?.DeepClone();
                }
            }

            var outObj = new JsonObject();
            foreach (var kv in obj)
            {
                outObj[kv.Key] = InlineLocalRefs(kv.Value, rootCatalog, visited, inlineLocalDefs);
            }

            return outObj;
        }

        if (node is JsonArray arr)
        {
            return new JsonArray(arr.Select(item => InlineLocalRefs(item, rootCatalog, visited, inlineLocalDefs)).ToArray());
        }

        return node?.DeepClone();
    }

    private static JsonNode? QueryJsonPointer(JsonObject doc, string pointer)
    {
        if (!pointer.StartsWith("#/", StringComparison.Ordinal))
        {
            return null;
        }

        JsonNode? current = doc;
        foreach (var rawPart in pointer[2..].Split('/'))
        {
            var part = rawPart.Replace("~1", "/").Replace("~0", "~");
            if (current is JsonObject obj)
            {
                if (!obj.TryGetPropertyValue(part, out current))
                {
                    return null;
                }
            }
            else if (current is JsonArray arr && int.TryParse(part, out var idx) && idx >= 0 && idx < arr.Count)
            {
                current = arr[idx];
            }
            else
            {
                return null;
            }
        }

        return current;
    }

    private static string? GetLocalDefName(string? reference)
    {
        if (string.IsNullOrEmpty(reference))
        {
            return null;
        }

        var pointer = reference;
        if (!pointer.StartsWith('#'))
        {
            var document = pointer.Split('#', 2)[0];
            if (!document.EndsWith("catalog.json", StringComparison.Ordinal))
            {
                return null;
            }

            pointer = LocalizeRef(pointer);
        }

        if (!pointer.StartsWith("#/$defs/", StringComparison.Ordinal))
        {
            return null;
        }

        return pointer["#/$defs/".Length..].Split('/')[0];
    }

    private static HashSet<string> GetLocalDefRefs(JsonNode? node)
    {
        var refs = new HashSet<string>(StringComparer.Ordinal);
        void Walk(JsonNode? current)
        {
            switch (current)
            {
                case JsonObject obj:
                    if (GetLocalDefName(GetStringOrNull(obj, "$ref")) is { } defName)
                    {
                        refs.Add(defName);
                    }

                    if (GetStringOrNull(obj, CatalogDefMarker) is { Length: > 0 } marker)
                    {
                        refs.Add(marker);
                    }

                    foreach (var kv in obj)
                    {
                        Walk(kv.Value);
                    }

                    break;

                case JsonArray arr:
                    foreach (var item in arr)
                    {
                        Walk(item);
                    }

                    break;
            }
        }

        Walk(node);
        return refs;
    }

    private static HashSet<string> GetReachableDefs(IEnumerable<JsonNode?> roots, JsonObject defs)
    {
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        foreach (var root in roots)
        {
            foreach (var r in GetLocalDefRefs(root))
            {
                queue.Enqueue(r);
            }
        }

        while (queue.Count > 0)
        {
            var name = queue.Dequeue();
            if (defs.TryGetPropertyValue(name, out var defNode) && reachable.Add(name))
            {
                foreach (var next in GetLocalDefRefs(defNode))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return reachable;
    }

    private static HashSet<string> CollectDefsRefs(JsonNode? node)
    {
        var refs = new HashSet<string>(StringComparer.Ordinal);
        void Walk(JsonNode? current)
        {
            switch (current)
            {
                case JsonObject obj:
                    if (GetStringOrNull(obj, "$ref") is { } refStr &&
                        refStr.StartsWith("#/$defs/", StringComparison.Ordinal))
                    {
                        refs.Add(refStr["#/$defs/".Length..].Split('/')[0]);
                    }

                    if (GetStringOrNull(obj, CatalogDefMarker) is { Length: > 0 } marker)
                    {
                        refs.Add(marker);
                    }

                    foreach (var kv in obj)
                    {
                        Walk(kv.Value);
                    }

                    break;

                case JsonArray arr:
                    foreach (var item in arr)
                    {
                        Walk(item);
                    }

                    break;
            }
        }

        Walk(node);
        return refs;
    }

    private static void CollectAllOfLocalMixinRefs(
        JsonNode? node,
        JsonObject localDefs,
        HashSet<string> found)
    {
        if (node is not JsonObject obj || obj["allOf"] is not JsonArray allOf)
        {
            return;
        }

        foreach (var sub in allOf)
        {
            if (sub is not JsonObject subObj)
            {
                continue;
            }

            var defName = GetLocalDefName(GetStringOrNull(subObj, "$ref"));
            if (defName is not null && !StandardMixinDefs.Contains(defName) && found.Add(defName))
            {
                if (localDefs[defName] is JsonObject target)
                {
                    CollectAllOfLocalMixinRefs(target, localDefs, found);
                }
            }
            else
            {
                CollectAllOfLocalMixinRefs(subObj, localDefs, found);
            }
        }
    }

    private static (List<JsonObject> Mixins, List<JsonObject> Local, List<JsonObject> CommonInline, List<JsonObject> SpecificInline)
        CollectComponentSubSchemas(
            JsonObject schema,
            JsonObject localDefs,
            JsonObject standardDefs,
            HashSet<string> visited,
            HashSet<string> usedLocalMixins,
            List<JsonObject>? unmerged = null)
    {
        var mixins = new List<JsonObject>();
        var local = new List<JsonObject>();
        var commonInline = new List<JsonObject>();
        var specificInline = new List<JsonObject>();

        if (schema["allOf"] is JsonArray allOf)
        {
            foreach (var sub in allOf)
            {
                if (sub is not JsonObject subObj)
                {
                    continue;
                }

                var refStr = GetStringOrNull(subObj, "$ref");
                if (refStr is null)
                {
                    var (subM, subL, subCi, subSi) = CollectComponentSubSchemas(
                        subObj,
                        localDefs,
                        standardDefs,
                        visited,
                        usedLocalMixins,
                        unmerged);
                    mixins.AddRange(subM);
                    local.AddRange(subL);
                    commonInline.AddRange(subCi);
                    specificInline.AddRange(subSi);
                    if (unmerged is not null)
                    {
                        var extra = new JsonObject();
                        foreach (var kv in subObj)
                        {
                            if (!MergedComponentKeys.Contains(kv.Key))
                            {
                                extra[kv.Key] = kv.Value?.DeepClone();
                            }
                        }

                        if (extra.Count > 0)
                        {
                            unmerged.Add(extra);
                        }
                    }

                    continue;
                }

                var defName = GetLocalDefName(refStr);
                if (defName is null && refStr.Contains("#/$defs/", StringComparison.Ordinal))
                {
                    defName = refStr.Split("#/$defs/").Last().Split('/')[0];
                }

                if (defName is not null &&
                    !StandardMixinDefs.Contains(defName) &&
                    localDefs[defName] is JsonObject localTarget)
                {
                    usedLocalMixins.Add(defName);
                    if (visited.Add(refStr))
                    {
                        var (subM, subL, subCi, subSi) = CollectComponentSubSchemas(
                            localTarget,
                            localDefs,
                            standardDefs,
                            visited,
                            usedLocalMixins,
                            unmerged);
                        mixins.AddRange(subM);
                        local.AddRange(subL);
                        local.AddRange(subCi);
                        local.AddRange(subSi);
                    }

                    continue;
                }

                if (defName is not null &&
                    standardDefs[defName] is JsonObject mixin &&
                    mixin["properties"] is JsonObject mixinProps)
                {
                    var piece = new JsonObject
                    {
                        ["properties"] = mixinProps.DeepClone(),
                    };
                    if (mixin["required"] is JsonArray mixinReq)
                    {
                        piece["required"] = mixinReq.DeepClone();
                    }

                    mixins.Add(piece);
                }
                else if (unmerged is not null)
                {
                    unmerged.Add((JsonObject)subObj.DeepClone());
                }
            }
        }

        if (schema.ContainsKey("properties") || schema.ContainsKey("required") || schema.ContainsKey("description"))
        {
            var ownPiece = (JsonObject)schema.DeepClone();
            if (ownPiece["properties"] is JsonObject props && props.ContainsKey("component"))
            {
                specificInline.Add(ownPiece);
            }
            else
            {
                commonInline.Add(ownPiece);
            }
        }

        return (mixins, local, commonInline, specificInline);
    }

    private static bool IsStandardMixinPropertySchema(string propName, JsonNode? propSchema, bool hasInlineId)
    {
        if (propSchema is not JsonObject obj)
        {
            return false;
        }

        var refStr = GetStringOrNull(obj, "$ref");
        if (propName is "accessibility" or "@accessibility")
        {
            return refStr is not null && refStr.EndsWith("/AccessibilityAttributes", StringComparison.Ordinal);
        }

        if (propName is "checks" or "@checks")
        {
            if (refStr is not null && refStr.EndsWith("/Checkable", StringComparison.Ordinal))
            {
                return true;
            }

            return obj["items"] is JsonObject items &&
                GetStringOrNull(items, "$ref") is { } itemRef &&
                itemRef.EndsWith("/CheckRule", StringComparison.Ordinal);
        }

        if (propName is "metadata" or "@metadata")
        {
            if (refStr is not null && refStr.EndsWith("/ComponentCommonMetadata", StringComparison.Ordinal))
            {
                return true;
            }

            return (hasInlineId || propName == "@metadata") &&
                GetStringOrNull(obj, "type") == "object" &&
                obj["properties"] is JsonObject props &&
                props.Count == 1 &&
                props.ContainsKey("extensions");
        }

        if (propName is "catalogId" or "@catalogId")
        {
            return (hasInlineId || propName == "@catalogId") &&
                GetStringOrNull(obj, "type") == "string";
        }

        return false;
    }

    private static void PropagateRefDescriptions(JsonNode? node, JsonObject standardDefs)
    {
        switch (node)
        {
            case JsonArray arr:
                foreach (var item in arr)
                {
                    PropagateRefDescriptions(item, standardDefs);
                }

                break;

            case JsonObject obj:
                if (GetStringOrNull(obj, "$ref") is { } refStr &&
                    refStr.StartsWith("#/$defs/", StringComparison.Ordinal))
                {
                    var defName = refStr["#/$defs/".Length..].Split('/')[0];
                    if (!obj.ContainsKey("description") &&
                        standardDefs[defName] is JsonObject target &&
                        GetStringOrNull(target, "description") is { } targetDesc)
                    {
                        obj["description"] = targetDesc;
                    }
                }

                foreach (var kv in obj)
                {
                    PropagateRefDescriptions(kv.Value, standardDefs);
                }

                break;
        }
    }

    private static void CloseFunctionCall(JsonObject entry, string returnType)
    {
        if (entry["properties"] is not JsonObject props || !props.ContainsKey("call"))
        {
            return;
        }

        if (!props.ContainsKey("returnType"))
        {
            props["returnType"] = new JsonObject { ["const"] = returnType };
        }

        if (!ClosesProperties(entry))
        {
            entry["unevaluatedProperties"] = false;
        }

        var required = entry["required"] as JsonArray;
        if (required is null)
        {
            required = new JsonArray();
            entry["required"] = required;
        }

        if (!required.Any(n => n is JsonValue v && v.TryGetValue<string>(out var s) && s == "call"))
        {
            required.Insert(0, "call");
        }

        if (props["args"] is JsonObject args)
        {
            if (!ClosesProperties(args) && !args.ContainsKey("$ref"))
            {
                args["unevaluatedProperties"] = false;
            }

            if (args["required"] is JsonArray argsReq && argsReq.Count > 0 &&
                !required.Any(n => n is JsonValue v && v.TryGetValue<string>(out var s) && s == "args"))
            {
                required.Add((JsonNode)"args");
            }
        }
    }

    private static void NormalizeFunctionArgsClosure(JsonObject entry)
    {
        if (entry["properties"] is not JsonObject props ||
            (!props.ContainsKey("call") && !props.ContainsKey("@call")))
        {
            return;
        }

        if (props["args"] is JsonObject args &&
            GetStringOrNull(args, "type") == "object" &&
            !args.ContainsKey("$ref"))
        {
            var additional = args["additionalProperties"]?.DeepClone();
            args.Remove("additionalProperties");
            if (!args.ContainsKey("unevaluatedProperties"))
            {
                args["unevaluatedProperties"] = additional ?? JsonValue.Create(false);
            }
        }
    }

    private static bool ClosesProperties(JsonObject schema) =>
        schema.ContainsKey("additionalProperties") || schema.ContainsKey("unevaluatedProperties");

    private static string? GetStringOrNull(JsonObject obj, string key) =>
        obj.TryGetPropertyValue(key, out var node) &&
        node is JsonValue val &&
        val.TryGetValue<string>(out var str)
            ? str
            : null;

    private static IReadOnlyList<string>? ReadStringList(JsonNode? node)
    {
        if (node is not JsonArray arr)
        {
            return null;
        }

        var list = new List<string>();
        foreach (var item in arr)
        {
            if (item is JsonValue val && val.TryGetValue<string>(out var str))
            {
                list.Add(str);
            }
        }

        return list;
    }

    private A2uiCatalog WithPrunedComponents(IReadOnlyList<string> allowedComponents)
    {
        var schema = (JsonObject)CatalogSchema.DeepClone();
        if (schema[A2uiConstants.CatalogComponentsKey] is JsonObject components)
        {
            var pruned = new JsonObject();
            foreach (var component in allowedComponents)
            {
                if (components[component] is not null)
                {
                    pruned[component] = components[component]!.DeepClone();
                }
            }

            schema[A2uiConstants.CatalogComponentsKey] = pruned;
        }

        if (schema["$defs"] is JsonObject defs &&
            defs["anyComponent"] is JsonObject anyComponent &&
            anyComponent["oneOf"] is JsonArray oneOf)
        {
            var filtered = new JsonArray();
            foreach (var item in oneOf)
            {
                var reference = item?["$ref"]?.GetValue<string>();
                if (reference is null || !reference.StartsWith($"#/{A2uiConstants.CatalogComponentsKey}/", StringComparison.Ordinal))
                {
                    if (item is not null)
                    {
                        filtered.Add(item.DeepClone());
                    }

                    continue;
                }

                var name = reference.Split('/').Last();
                if (allowedComponents.Contains(name))
                {
                    filtered.Add(item!.DeepClone());
                }
            }

            anyComponent["oneOf"] = filtered;
        }

        return new A2uiCatalog(Version, Name, ServerToClientSchema, CommonTypesSchema, schema, CustomCuttableKeys);
    }

    private A2uiCatalog WithPrunedMessages(IReadOnlyList<string> allowedMessages)
    {
        var s2c = (JsonObject)ServerToClientSchema.DeepClone();
        if (Version == A2uiVersion.V08)
        {
            if (s2c["properties"] is JsonObject properties)
            {
                var pruned = new JsonObject();
                foreach (var message in allowedMessages)
                {
                    if (properties[message] is not null)
                    {
                        pruned[message] = properties[message]!.DeepClone();
                    }
                }

                s2c["properties"] = pruned;
            }
        }
        else
        {
            if (s2c["oneOf"] is JsonArray oneOf)
            {
                var filtered = new JsonArray();
                foreach (var item in oneOf)
                {
                    var reference = item?["$ref"]?.GetValue<string>();
                    if (reference is null || !reference.StartsWith("#/$defs/", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var name = reference.Split('/').Last();
                    if (allowedMessages.Contains(name))
                    {
                        filtered.Add(item!.DeepClone());
                    }
                }

                s2c["oneOf"] = filtered;
            }

            if (s2c["$defs"] is JsonObject defs)
            {
                var reachable = new HashSet<string>(StringComparer.Ordinal);
                var queue = new Queue<string>(allowedMessages);
                while (queue.Count > 0)
                {
                    var current = queue.Dequeue();
                    if (!reachable.Add(current))
                    {
                        continue;
                    }

                    if (defs[current] is null)
                    {
                        continue;
                    }

                    var refs = new HashSet<string>(StringComparer.Ordinal);
                    CollectRefs(defs[current], refs);
                    foreach (var reference in refs)
                    {
                        if (!reference.StartsWith("#/$defs/", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        var refName = reference.Split('/').Last();
                        if (!reachable.Contains(refName))
                        {
                            queue.Enqueue(refName);
                        }
                    }
                }

                var prunedDefs = new JsonObject();
                foreach (var name in reachable)
                {
                    if (defs[name] is not null)
                    {
                        prunedDefs[name] = defs[name]!.DeepClone();
                    }
                }

                s2c["$defs"] = prunedDefs;
            }
        }

        return new A2uiCatalog(Version, Name, s2c, CommonTypesSchema, CatalogSchema, CustomCuttableKeys);
    }

    private A2uiCatalog WithPrunedCommonTypes()
    {
        if (CommonTypesSchema["$defs"] is not JsonObject commonDefs)
        {
            return this;
        }

        var refs = new HashSet<string>(StringComparer.Ordinal);
        CollectRefs(CatalogSchema, refs);
        CollectRefs(ServerToClientSchema, refs);

        var roots = refs
            .Where(r => r.StartsWith("common_types.json#/$defs/", StringComparison.Ordinal))
            .Select(r => r.Split("#/$defs/").Last())
            .ToHashSet(StringComparer.Ordinal);

        var reachable = new HashSet<string>(roots, StringComparer.Ordinal);
        var queue = new Queue<string>(roots);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (commonDefs[current] is null)
            {
                continue;
            }

            var nestedRefs = new HashSet<string>(StringComparer.Ordinal);
            CollectRefs(commonDefs[current], nestedRefs);
            foreach (var nestedRef in nestedRefs)
            {
                if (!nestedRef.StartsWith("#/$defs/", StringComparison.Ordinal))
                {
                    continue;
                }

                var nestedName = nestedRef.Split('/').Last();
                if (reachable.Add(nestedName))
                {
                    queue.Enqueue(nestedName);
                }
            }
        }

        var prunedDefs = new JsonObject();
        foreach (var root in reachable)
        {
            if (commonDefs[root] is not null)
            {
                prunedDefs[root] = commonDefs[root]!.DeepClone();
            }
        }

        var common = (JsonObject)CommonTypesSchema.DeepClone();
        common["$defs"] = prunedDefs;
        return new A2uiCatalog(Version, Name, ServerToClientSchema, common, CatalogSchema, CustomCuttableKeys);
    }

    private static void CollectRefs(JsonNode? node, ISet<string> refs)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var kv in obj)
                {
                    if (kv.Key == "$ref" && kv.Value is JsonValue value && value.TryGetValue<string>(out var reference))
                    {
                        refs.Add(reference);
                    }
                    else
                    {
                        CollectRefs(kv.Value, refs);
                    }
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    CollectRefs(item, refs);
                }

                break;
        }
    }

    private static IEnumerable<string> ResolveExampleFiles(string path)
    {
        if (Directory.Exists(path))
        {
            return Directory.GetFiles(path, "*.json", SearchOption.TopDirectoryOnly);
        }

        if (!ContainsGlob(path))
        {
            return File.Exists(path) ? [path] : [];
        }

        var fullPattern = Path.GetFullPath(path);
        var root = GetGlobRoot(fullPattern);
        if (!Directory.Exists(root))
        {
            return [];
        }

        var normalizedPattern = fullPattern.Replace('\\', '/');
        var normalizedRoot = root.Replace('\\', '/').TrimEnd('/');
        var relativePattern = normalizedPattern.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase)
            ? normalizedPattern[(normalizedRoot.Length + 1)..]
            : normalizedPattern;

        var patternSegments = relativePattern.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(file => MatchGlob(patternSegments, Path.GetRelativePath(root, file).Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries)));
    }

    private static bool ContainsGlob(string value) => value.IndexOfAny(['*', '?', '[', ']']) >= 0;

    private static string GetGlobRoot(string pattern)
    {
        var firstWildcard = pattern.IndexOfAny(['*', '?', '[']);
        if (firstWildcard < 0)
        {
            return Path.GetDirectoryName(pattern) ?? Directory.GetCurrentDirectory();
        }

        var prefix = pattern[..firstWildcard];
        var index = Math.Max(prefix.LastIndexOf('\\'), prefix.LastIndexOf('/'));
        if (index <= 0)
        {
            return Path.GetPathRoot(pattern) ?? Directory.GetCurrentDirectory();
        }

        return prefix[..index];
    }

    private static bool MatchGlob(string[] patternSegments, string[] fileSegments) =>
        MatchGlob(patternSegments, 0, fileSegments, 0);

    private static bool MatchGlob(string[] patternSegments, int pIndex, string[] fileSegments, int fIndex)
    {
        if (pIndex == patternSegments.Length)
        {
            return fIndex == fileSegments.Length;
        }

        if (patternSegments[pIndex] == "**")
        {
            for (var i = fIndex; i <= fileSegments.Length; i++)
            {
                if (MatchGlob(patternSegments, pIndex + 1, fileSegments, i))
                {
                    return true;
                }
            }

            return false;
        }

        if (fIndex >= fileSegments.Length)
        {
            return false;
        }

        return MatchSegment(patternSegments[pIndex], fileSegments[fIndex]) &&
               MatchGlob(patternSegments, pIndex + 1, fileSegments, fIndex + 1);
    }

    private static bool MatchSegment(string pattern, string value)
    {
        var escaped = Regex.Escape(pattern);
        escaped = Regex.Replace(escaped, @"\\\[(?<c>[^\\\]]+)\\\]", m =>
        {
            var charClass = m.Groups["c"].Value.Replace(@"\-", "-").Replace(@"\!", "!");
            if (charClass.StartsWith('!'))
            {
                return $"[^{charClass[1..]}]";
            }

            return $"[{charClass}]";
        });
        escaped = escaped.Replace(@"\*", @"[^/\\]*");
        escaped = escaped.Replace(@"\?", @"[^/\\]");
        return Regex.IsMatch(value, $"^{escaped}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    }
}
