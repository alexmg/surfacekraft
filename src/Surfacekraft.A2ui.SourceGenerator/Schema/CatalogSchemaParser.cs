using Surfacekraft.A2ui.SourceGenerator.Emission;
using Surfacekraft.A2ui.SourceGenerator.Model;
using Surfacekraft.A2ui.SourceGenerator.Parsing;

namespace Surfacekraft.A2ui.SourceGenerator.Schema;

internal sealed class CatalogSchemaParser
{
    private static readonly HashSet<string> V09BaseReservedPropertyNames = new(StringComparer.Ordinal)
    {
        "Component",
        "Id",
        "ComponentName",
        "ToJsonObject",
        "ToJsonString",
        "Validate",
        "Flatten",
        "FromJson",
    };

    private static readonly HashSet<string> V10BaseReservedPropertyNames = new(StringComparer.Ordinal)
    {
        "Component",
        "Id",
        "ComponentName",
        "CatalogId",
        "Accessibility",
        "Extensions",
        "Metadata",
        "DefaultCatalogId",
        "ToJsonObject",
        "ToJsonString",
        "Validate",
        "Flatten",
        "FromJson",
    };

    private readonly JsonVal _root;
    private readonly JsonVal? _defs;
    private readonly CatalogProtocol _protocol;
    private readonly HashSet<string> _usedTypeNames = new(StringComparer.Ordinal);
    private readonly List<EnumModel> _enums = new();
    private readonly List<NestedObjectModel> _nestedModels = new();
    private readonly List<UnionModel> _unions = new();
    private readonly List<DiagnosticInfo> _diagnostics = new();

    private CatalogSchemaParser(JsonVal root, CatalogProtocol protocol)
    {
        _root = root;
        _defs = root.GetPropertyOrNull("$defs") ?? root.GetPropertyOrNull("definitions");
        _protocol = protocol;
    }

    public static CatalogParseResult? Parse(CatalogInputOptions input)
    {
        var explicitFalse = string.Equals(input.ExplicitCatalogFlag, "false", StringComparison.OrdinalIgnoreCase);
        if (explicitFalse)
        {
            return null;
        }

        var explicitTrue = string.Equals(input.ExplicitCatalogFlag, "true", StringComparison.OrdinalIgnoreCase);

        JsonVal root;
        try
        {
            root = CatalogJsonParser.Parse(input.Content);
        }
        catch (JsonParseException ex)
        {
            if (!explicitTrue && !LooksLikeCatalogFileName(input.FilePath))
            {
                return null;
            }

            return new CatalogParseResult(
                null,
                new EquatableArray<DiagnosticInfo>(new[]
                {
                    new DiagnosticInfo(DiagnosticKind.InvalidJson, input.FilePath, ex.Message),
                }));
        }

        if (root.Kind != JsonValKind.Object)
        {
            if (explicitTrue)
            {
                return new CatalogParseResult(
                    null,
                    new EquatableArray<DiagnosticInfo>(new[]
                    {
                        new DiagnosticInfo(DiagnosticKind.InvalidCatalogSchema, input.FilePath, "Root JSON value must be an object."),
                    }));
            }

            return null;
        }

        var componentsVal = root.GetPropertyOrNull("components");
        var hasComponentsObject = componentsVal is { Kind: JsonValKind.Object };
        var hasCatalogMarker = root.HasProperty("catalogId")
            || root.HasProperty("protocolVersion")
            || root.HasProperty("$id")
            || root.HasProperty("functions");

        if (!hasComponentsObject || !hasCatalogMarker)
        {
            if (explicitTrue)
            {
                return new CatalogParseResult(
                    null,
                    new EquatableArray<DiagnosticInfo>(new[]
                    {
                        new DiagnosticInfo(
                            DiagnosticKind.InvalidCatalogSchema,
                            input.FilePath,
                            "Expected a JSON object containing a 'components' object and catalog metadata ('catalogId', 'protocolVersion', or '$id')."),
                    }));
            }

            return null;
        }

        if (!TryResolveProtocol(input, root, out var protocol, out var protocolVersionStr, out var versionError))
        {
            return new CatalogParseResult(
                null,
                new EquatableArray<DiagnosticInfo>(new[]
                {
                    new DiagnosticInfo(DiagnosticKind.InvalidProtocolVersion, input.FilePath, versionError!),
                }));
        }

        var parser = new CatalogSchemaParser(root, protocol);
        var model = parser.BuildCatalogModel(input, protocolVersionStr);
        return new CatalogParseResult(model, new EquatableArray<DiagnosticInfo>(parser._diagnostics));
    }

    private static bool LooksLikeCatalogFileName(string filePath)
    {
        var name = Path.GetFileName(filePath);
        return name.IndexOf("catalog", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool TryResolveProtocol(
        CatalogInputOptions input,
        JsonVal root,
        out CatalogProtocol protocol,
        out string versionString,
        out string? errorValue)
    {
        errorValue = null;

        if (!string.IsNullOrWhiteSpace(input.ProtocolVersionOverride))
        {
            var raw = input.ProtocolVersionOverride!.Trim();
            var normalized = raw.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? raw.Substring(1) : raw;
            if (normalized.Equals("0.9", StringComparison.Ordinal) || normalized.Equals("0.9.1", StringComparison.Ordinal))
            {
                protocol = CatalogProtocol.V09;
                versionString = normalized;
                return true;
            }

            if (normalized.Equals("1.0", StringComparison.Ordinal) || normalized.Equals("1", StringComparison.Ordinal))
            {
                protocol = CatalogProtocol.V10;
                versionString = "1.0";
                return true;
            }

            protocol = CatalogProtocol.V10;
            versionString = raw;
            errorValue = raw;
            return false;
        }

        var declared = root.GetStringProperty("protocolVersion");
        if (!string.IsNullOrWhiteSpace(declared))
        {
            var normalized = declared!.Trim();
            if (normalized.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(1);
            }

            if (normalized.StartsWith("0.9", StringComparison.Ordinal))
            {
                protocol = CatalogProtocol.V09;
                versionString = normalized;
                return true;
            }

            if (normalized.StartsWith("1.", StringComparison.Ordinal) || normalized.Equals("1", StringComparison.Ordinal))
            {
                protocol = CatalogProtocol.V10;
                versionString = normalized.Equals("1", StringComparison.Ordinal) ? "1.0" : normalized;
                return true;
            }
        }

        var catalogId = root.GetStringProperty("catalogId") ?? root.GetStringProperty("$id") ?? string.Empty;
        if (catalogId.IndexOf("v0_9", StringComparison.OrdinalIgnoreCase) >= 0 ||
            catalogId.IndexOf("0.9", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            protocol = CatalogProtocol.V09;
            versionString = "0.9";
            return true;
        }

        if (catalogId.IndexOf("v1_0", StringComparison.OrdinalIgnoreCase) >= 0 ||
            catalogId.IndexOf("/v1/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            catalogId.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            protocol = CatalogProtocol.V10;
            versionString = "1.0";
            return true;
        }

        // Inspect content hints: @call or @checks indicates v1.0; v0_9/common_types.json indicates v0.9.
        if (input.Content.IndexOf("v0_9/common_types.json", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            protocol = CatalogProtocol.V09;
            versionString = "0.9";
            return true;
        }

        if (input.Content.IndexOf("\"@call\"", StringComparison.Ordinal) >= 0 ||
            input.Content.IndexOf("\"@checks\"", StringComparison.Ordinal) >= 0 ||
            input.Content.IndexOf("v1_0/common_types.json", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            protocol = CatalogProtocol.V10;
            versionString = "1.0";
            return true;
        }

        protocol = CatalogProtocol.V10;
        versionString = "1.0";
        return true;
    }

    private CatalogModel BuildCatalogModel(CatalogInputOptions input, string protocolVersionString)
    {
        var title = _root.GetStringProperty("title");
        var description = _root.GetStringProperty("description");
        var catalogId = _root.GetStringProperty("catalogId")
            ?? _root.GetStringProperty("$id")
            ?? Path.GetFileNameWithoutExtension(input.FilePath);

        var className = CSharpIdentifierHelper.DeriveCatalogClassName(
            input.ClassNameOverride,
            title,
            catalogId,
            input.FilePath);

        string ns;
        if (!string.IsNullOrWhiteSpace(input.NamespaceOverride))
        {
            ns = CSharpIdentifierHelper.SanitizeNamespace(input.NamespaceOverride!);
        }
        else if (!string.IsNullOrWhiteSpace(input.GlobalNamespace))
        {
            ns = CSharpIdentifierHelper.SanitizeNamespace(input.GlobalNamespace!);
        }
        else if (!string.IsNullOrWhiteSpace(input.RootNamespace))
        {
            ns = CSharpIdentifierHelper.SanitizeNamespace($"{input.RootNamespace}.Generated.{className}");
        }
        else
        {
            ns = CSharpIdentifierHelper.SanitizeNamespace($"Surfacekraft.A2ui.Generated.{className}");
        }

        var accessibility = string.Equals(input.Accessibility?.Trim(), "internal", StringComparison.OrdinalIgnoreCase)
            ? "internal"
            : "public";

        var includeSet = ParseNameList(input.IncludeComponents);
        var excludeSet = ParseNameList(input.ExcludeComponents);

        var componentsEntries = _root.GetPropertyOrNull("components")?.AsObjectEntries()
            ?? Array.Empty<KeyValuePair<string, JsonVal>>();

        // Reserve catalog class name and all component names up front so nested models/enums never collide.
        _usedTypeNames.Add(className);
        _usedTypeNames.Add("Functions");

        var filteredComponents = new List<(string WireName, string CSharpName, JsonVal Schema)>();
        foreach (var entry in componentsEntries)
        {
            if (entry.Value.Kind != JsonValKind.Object)
            {
                continue;
            }

            if (includeSet.Count > 0 && !includeSet.Contains(entry.Key))
            {
                continue;
            }

            if (excludeSet.Count > 0 && excludeSet.Contains(entry.Key))
            {
                continue;
            }

            var csName = ReserveTypeName(CSharpIdentifierHelper.ToPascalCase(entry.Key, "Component"));
            filteredComponents.Add((entry.Key, csName, entry.Value));
        }

        var components = new List<ComponentModel>(filteredComponents.Count);
        foreach (var (wireName, csName, schema) in filteredComponents)
        {
            components.Add(ParseComponent(wireName, csName, schema));
        }

        var functions = ParseFunctions();

        // Hint prefix combines namespace + class name for uniqueness when multiple catalogs exist in one compilation.
        var hintPrefix = CSharpIdentifierHelper.SanitizeHintSegment($"{ns}.{className}");

        return new CatalogModel(
            SourceFilePath: input.FilePath,
            HintPrefix: hintPrefix,
            Namespace: ns,
            ClassName: className,
            Accessibility: accessibility,
            CatalogId: catalogId,
            ProtocolVersionString: protocolVersionString,
            Protocol: _protocol,
            Title: title,
            Description: description,
            EmitDefaultCatalogId: input.EmitDefaultCatalogId,
            Enums: new EquatableArray<EnumModel>(_enums),
            NestedModels: new EquatableArray<NestedObjectModel>(_nestedModels),
            Unions: new EquatableArray<UnionModel>(_unions),
            Components: new EquatableArray<ComponentModel>(components),
            Functions: new EquatableArray<FunctionModel>(functions));
    }

    private ComponentModel ParseComponent(string wireName, string csName, JsonVal schema)
    {
        var description = schema.GetStringProperty("description");
        var mergedProps = new List<KeyValuePair<string, JsonVal>>();
        var seenProps = new HashSet<string>(StringComparer.Ordinal);
        var requiredSet = new HashSet<string>(StringComparer.Ordinal);
        var isCheckable = false;
        var hasAccessibility = false;

        CollectComponentSchemaMembers(
            schema,
            mergedProps,
            seenProps,
            requiredSet,
            ref description,
            ref isCheckable,
            ref hasAccessibility,
            new HashSet<string>(StringComparer.Ordinal));

        var reservedProps = _protocol == CatalogProtocol.V10
            ? new HashSet<string>(V10BaseReservedPropertyNames, StringComparer.Ordinal)
            : new HashSet<string>(V09BaseReservedPropertyNames, StringComparer.Ordinal);

        reservedProps.Add(csName);
        if (isCheckable)
        {
            reservedProps.Add("Checks");
        }

        if (_protocol == CatalogProtocol.V09 && hasAccessibility)
        {
            reservedProps.Add("Accessibility");
        }

        var usedParamNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "id",
        };
        if (_protocol == CatalogProtocol.V10)
        {
            usedParamNames.Add("catalogId");
            usedParamNames.Add("accessibility");
            usedParamNames.Add("extensions");
        }
        else if (hasAccessibility)
        {
            usedParamNames.Add("accessibility");
        }

        if (isCheckable)
        {
            usedParamNames.Add("checks");
        }

        var properties = new List<PropertyModel>();
        foreach (var entry in mergedProps)
        {
            var propWire = entry.Key;
            var propSchema = entry.Value;

            if (ShouldSkipEnvelopeProperty(propWire, propSchema, ref isCheckable, ref hasAccessibility))
            {
                continue;
            }

            var isRequired = requiredSet.Contains(propWire);
            var propCSharp = AllocatePropertyName(propWire, reservedProps);
            var paramName = AllocateParameterName(propWire, usedParamNames);
            var typeHintPrefix = csName + CSharpIdentifierHelper.ToPascalCase(propWire, "Prop");
            var typeRef = ResolvePropertyType(propSchema, typeHintPrefix, new HashSet<string>(StringComparer.Ordinal));
            var isChildSlot = typeRef.Kind is PropertyTypeKind.Child or PropertyTypeKind.ChildList;

            var propDesc = propSchema.GetStringProperty("description");
            var defaultVal = propSchema.GetPropertyOrNull("default");
            var defaultDoc = defaultVal is not null && defaultVal.Kind != JsonValKind.Null
                ? defaultVal.ToDisplayString()
                : null;

            properties.Add(new PropertyModel(
                WireName: propWire,
                CSharpName: propCSharp,
                ParameterName: paramName,
                SnakeCaseAlias: CSharpIdentifierHelper.ToSnakeCaseIfDifferent(propWire),
                Description: propDesc,
                DefaultDoc: defaultDoc,
                IsRequired: isRequired,
                IsChildSlot: isChildSlot,
                TypeRef: typeRef));
        }

        return new ComponentModel(
            WireName: wireName,
            CSharpName: csName,
            Description: description,
            IsCheckable: isCheckable,
            HasAccessibilityProperty: _protocol == CatalogProtocol.V09 && hasAccessibility,
            Properties: new EquatableArray<PropertyModel>(properties));
    }

    private void CollectComponentSchemaMembers(
        JsonVal schema,
        List<KeyValuePair<string, JsonVal>> mergedProps,
        HashSet<string> seenProps,
        HashSet<string> requiredSet,
        ref string? description,
        ref bool isCheckable,
        ref bool hasAccessibility,
        HashSet<string> visitedRefs)
    {
        if (schema.Kind != JsonValKind.Object)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            description = schema.GetStringProperty("description");
        }

        var refStr = schema.GetStringProperty("$ref");
        if (!string.IsNullOrWhiteSpace(refStr))
        {
            var defName = ExtractCommonRefName(refStr!);
            if (string.Equals(defName, "ComponentCommon", StringComparison.Ordinal))
            {
                hasAccessibility = true;
                return;
            }

            if (string.Equals(defName, "Checkable", StringComparison.Ordinal))
            {
                isCheckable = true;
                return;
            }

            if (TryResolveLocalRef(refStr!, out var target) && visitedRefs.Add(refStr!))
            {
                CollectComponentSchemaMembers(
                    target,
                    mergedProps,
                    seenProps,
                    requiredSet,
                    ref description,
                    ref isCheckable,
                    ref hasAccessibility,
                    visitedRefs);
            }

            return;
        }

        var allOf = schema.GetPropertyOrNull("allOf")?.AsArray();
        if (allOf is not null)
        {
            foreach (var sub in allOf)
            {
                CollectComponentSchemaMembers(
                    sub,
                    mergedProps,
                    seenProps,
                    requiredSet,
                    ref description,
                    ref isCheckable,
                    ref hasAccessibility,
                    visitedRefs);
            }
        }

        var props = schema.GetPropertyOrNull("properties")?.AsObjectEntries();
        if (props is not null)
        {
            foreach (var kv in props)
            {
                if (seenProps.Add(kv.Key))
                {
                    mergedProps.Add(kv);
                }
            }
        }

        var reqs = schema.GetPropertyOrNull("required")?.AsArray();
        if (reqs is not null)
        {
            foreach (var req in reqs)
            {
                var reqName = req.AsString();
                if (!string.IsNullOrEmpty(reqName))
                {
                    requiredSet.Add(reqName!);
                }
            }
        }
    }

    private bool ShouldSkipEnvelopeProperty(
        string propWire,
        JsonVal propSchema,
        ref bool isCheckable,
        ref bool hasAccessibility)
    {
        if (propWire is "component" or "id")
        {
            return true;
        }

        if (propWire == "@checks")
        {
            isCheckable = true;
            return true;
        }

        if (_protocol == CatalogProtocol.V10 && propWire is "@catalogId" or "@accessibility" or "@metadata")
        {
            return true;
        }

        if (_protocol == CatalogProtocol.V09 && propWire == "accessibility")
        {
            var commonRef = ExtractCommonRefName(propSchema.GetStringProperty("$ref"));
            if (string.Equals(commonRef, "AccessibilityAttributes", StringComparison.Ordinal))
            {
                hasAccessibility = true;
                return true;
            }
        }

        if (_protocol == CatalogProtocol.V09 && propWire == "checks")
        {
            var itemsRef = ExtractCommonRefName(propSchema.GetPropertyOrNull("items")?.GetStringProperty("$ref"));
            if (string.Equals(itemsRef, "CheckRule", StringComparison.Ordinal))
            {
                isCheckable = true;
                return true;
            }
        }

        return false;
    }

    private PropertyTypeRef ResolvePropertyType(JsonVal schema, string typeHintPrefix, HashSet<string> visitedRefs)
    {
        if (schema.Kind != JsonValKind.Object)
        {
            return new PropertyTypeRef(PropertyTypeKind.JsonNode);
        }

        // 1. Direct $ref
        var refStr = schema.GetStringProperty("$ref");
        if (!string.IsNullOrWhiteSpace(refStr))
        {
            var commonName = ExtractCommonRefName(refStr!);
            if (commonName is not null && TryMapCommonType(commonName, out var commonTypeRef))
            {
                return commonTypeRef;
            }

            if (TryResolveLocalRef(refStr!, out var localTarget) && visitedRefs.Add(refStr!))
            {
                return ResolvePropertyType(localTarget, typeHintPrefix, visitedRefs);
            }

            return new PropertyTypeRef(PropertyTypeKind.JsonNode);
        }

        // 2. allOf
        var allOf = schema.GetPropertyOrNull("allOf")?.AsArray();
        if (allOf is { Count: > 0 })
        {
            // Check if allOf wraps a known common type (e.g., allOf: [DynamicString, {format: date-time}])
            foreach (var sub in allOf)
            {
                var subRef = sub.GetStringProperty("$ref");
                var common = ExtractCommonRefName(subRef);
                if (common is not null && TryMapCommonType(common, out var mapped))
                {
                    return mapped;
                }
            }

            // Otherwise check if allOf merges object properties
            var mergedProps = new List<KeyValuePair<string, JsonVal>>();
            var mergedReq = new HashSet<string>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var sub in allOf)
            {
                CollectPlainObjectProperties(sub, mergedProps, seen, mergedReq, new HashSet<string>(visitedRefs, StringComparer.Ordinal));
            }

            if (mergedProps.Count > 0)
            {
                var nested = CreateNestedObjectModel(typeHintPrefix, schema.GetStringProperty("description"), mergedProps, mergedReq);
                return new PropertyTypeRef(PropertyTypeKind.NestedObject, nested.Name);
            }

            return ResolvePropertyType(allOf[0], typeHintPrefix, visitedRefs);
        }

        // 3. anyOf / oneOf
        var unionBranches = schema.GetPropertyOrNull("anyOf")?.AsArray()
            ?? schema.GetPropertyOrNull("oneOf")?.AsArray();
        if (unionBranches is { Count: > 0 })
        {
            return ResolveUnionSchema(unionBranches, schema.GetStringProperty("description"), typeHintPrefix, visitedRefs);
        }

        // 4. Static string enum
        var enumValues = ExtractStringEnumValues(schema);
        if (enumValues is { Count: > 0 })
        {
            var enumModel = CreateEnumModel(typeHintPrefix, schema.GetStringProperty("description"), enumValues);
            return new PropertyTypeRef(PropertyTypeKind.OpenEnum, enumModel.Name);
        }

        // 5. type keyword
        var typeVal = schema.GetPropertyOrNull("type");
        if (typeVal is { Kind: JsonValKind.String })
        {
            var typeStr = typeVal.AsString();
            switch (typeStr)
            {
                case "string":
                    return new PropertyTypeRef(PropertyTypeKind.String);
                case "boolean":
                    return new PropertyTypeRef(PropertyTypeKind.Boolean);
                case "integer":
                    return new PropertyTypeRef(PropertyTypeKind.Int64);
                case "number":
                    return new PropertyTypeRef(PropertyTypeKind.Double);
                case "array":
                    return ResolveArraySchema(schema, typeHintPrefix, visitedRefs);
                case "object":
                    return ResolveObjectSchema(schema, typeHintPrefix, visitedRefs);
            }
        }
        else if (typeVal is { Kind: JsonValKind.Array })
        {
            // Handle nullable single-type arrays like ["string", "null"]
            var types = typeVal.AsArray()!
                .Select(v => v.AsString())
                .Where(s => !string.IsNullOrEmpty(s) && !string.Equals(s, "null", StringComparison.Ordinal))
                .ToList();
            if (types.Count == 1)
            {
                switch (types[0])
                {
                    case "string": return new PropertyTypeRef(PropertyTypeKind.String);
                    case "boolean": return new PropertyTypeRef(PropertyTypeKind.Boolean);
                    case "integer": return new PropertyTypeRef(PropertyTypeKind.Int64);
                    case "number": return new PropertyTypeRef(PropertyTypeKind.Double);
                }
            }

            return new PropertyTypeRef(PropertyTypeKind.JsonNode);
        }

        // 6. Implicit object with properties/additionalProperties
        if (schema.GetPropertyOrNull("properties") is { Kind: JsonValKind.Object } ||
            schema.GetPropertyOrNull("additionalProperties") is { Kind: JsonValKind.Object })
        {
            return ResolveObjectSchema(schema, typeHintPrefix, visitedRefs);
        }

        // 7. Implicit array with items
        if (schema.GetPropertyOrNull("items") is { Kind: JsonValKind.Object })
        {
            return ResolveArraySchema(schema, typeHintPrefix, visitedRefs);
        }

        return new PropertyTypeRef(PropertyTypeKind.JsonNode);
    }

    private PropertyTypeRef ResolveUnionSchema(
        IReadOnlyList<JsonVal> branches,
        string? description,
        string typeHintPrefix,
        HashSet<string> visitedRefs)
    {
        var hasDataBinding = false;
        var hasFunctionCall = false;
        var hasDynamicValue = false;
        var nonDynamic = new List<JsonVal>();

        foreach (var branch in branches)
        {
            var resolved = DereferenceLocal(branch, visitedRefs);
            var refStr = resolved.GetStringProperty("$ref");
            var common = ExtractCommonRefName(refStr);

            if (string.Equals(common, "DataBinding", StringComparison.Ordinal))
            {
                hasDataBinding = true;
                continue;
            }

            if (string.Equals(common, "FunctionCall", StringComparison.Ordinal))
            {
                hasFunctionCall = true;
                continue;
            }

            if (string.Equals(common, "DynamicValue", StringComparison.Ordinal))
            {
                hasDynamicValue = true;
                continue;
            }

            // Skip pure "null" branches in nullable unions.
            if (string.Equals(resolved.GetStringProperty("type"), "null", StringComparison.Ordinal))
            {
                continue;
            }

            nonDynamic.Add(resolved);
        }

        if (hasDynamicValue)
        {
            return new PropertyTypeRef(PropertyTypeKind.DynamicValue);
        }

        var isDynamic = hasDataBinding || hasFunctionCall;

        if (isDynamic && nonDynamic.Count == 0)
        {
            if (hasDataBinding && !hasFunctionCall)
            {
                return new PropertyTypeRef(PropertyTypeKind.DataBinding);
            }

            if (hasFunctionCall && !hasDataBinding)
            {
                return new PropertyTypeRef(PropertyTypeKind.FunctionCall);
            }

            return new PropertyTypeRef(PropertyTypeKind.DynamicValue);
        }

        if (!isDynamic)
        {
            if (nonDynamic.Count == 1)
            {
                return ResolvePropertyType(nonDynamic[0], typeHintPrefix, visitedRefs);
            }

            // Check if all branches are string enums we can merge cleanly.
            if (TryMergeStringEnums(nonDynamic, out var mergedEnumValues))
            {
                var enumModel = CreateEnumModel(typeHintPrefix, description, mergedEnumValues);
                return new PropertyTypeRef(PropertyTypeKind.OpenEnum, enumModel.Name);
            }

            return new PropertyTypeRef(PropertyTypeKind.JsonNode);
        }

        // Dynamic wrapper around a single schema (very common in CopilotKit catalog!)
        if (nonDynamic.Count == 1)
        {
            return ResolveDynamicWrappedSchema(nonDynamic[0], description, typeHintPrefix, visitedRefs);
        }

        // Dynamic union of multiple non-dynamic branches (e.g., Basic Catalog Icon.name: enum | {svgPath} | DataBinding)
        if (TryBuildCustomUnionModel(nonDynamic, description, typeHintPrefix, visitedRefs, out var unionModel))
        {
            return new PropertyTypeRef(PropertyTypeKind.Union, unionModel.Name);
        }

        return new PropertyTypeRef(PropertyTypeKind.DynamicValue);
    }

    private PropertyTypeRef ResolveDynamicWrappedSchema(
        JsonVal inner,
        string? description,
        string typeHintPrefix,
        HashSet<string> visitedRefs)
    {
        var refStr = inner.GetStringProperty("$ref");
        var common = ExtractCommonRefName(refStr);
        if (common is not null && TryMapCommonType(common, out var mapped))
        {
            return mapped;
        }

        // Nested enum -> DynamicEnum<TEnum>
        var enumValues = ExtractStringEnumValues(inner);
        if (enumValues is { Count: > 0 })
        {
            var enumModel = CreateEnumModel(typeHintPrefix, description ?? inner.GetStringProperty("description"), enumValues);
            return new PropertyTypeRef(PropertyTypeKind.DynamicEnum, enumModel.Name);
        }

        var typeVal = inner.GetPropertyOrNull("type");
        if (typeVal is { Kind: JsonValKind.String })
        {
            switch (typeVal.AsString())
            {
                case "string":
                    return new PropertyTypeRef(PropertyTypeKind.DynamicString);
                case "number":
                case "integer":
                    return new PropertyTypeRef(PropertyTypeKind.DynamicNumber);
                case "boolean":
                    return new PropertyTypeRef(PropertyTypeKind.DynamicBoolean);
                case "array":
                {
                    var itemsSchema = inner.GetPropertyOrNull("items");
                    if (itemsSchema is null || itemsSchema.Kind != JsonValKind.Object)
                    {
                        return new PropertyTypeRef(PropertyTypeKind.DynamicValue);
                    }

                    var resolvedItems = DereferenceLocal(itemsSchema, visitedRefs);
                    if (string.Equals(resolvedItems.GetStringProperty("type"), "string", StringComparison.Ordinal) &&
                        !resolvedItems.HasProperty("enum"))
                    {
                        return new PropertyTypeRef(PropertyTypeKind.DynamicStringList);
                    }

                    var itemHint = CSharpIdentifierHelper.Singularize(typeHintPrefix) + "Item";
                    var elemType = ResolvePropertyType(resolvedItems, itemHint, visitedRefs);
                    return new PropertyTypeRef(PropertyTypeKind.DynamicList, ElementType: elemType);
                }
                case "object":
                {
                    var props = inner.GetPropertyOrNull("properties")?.AsObjectEntries();
                    if (props is { Count: > 0 })
                    {
                        var nested = ResolveObjectSchemaAsModel(inner, typeHintPrefix, description, visitedRefs);
                        return new PropertyTypeRef(PropertyTypeKind.DynamicObject, nested.Name);
                    }

                    return new PropertyTypeRef(PropertyTypeKind.DynamicValue);
                }
            }
        }

        // Multi-type primitive or nested anyOf/oneOf wrapped in DataBinding/FunctionCall -> DynamicValue
        return new PropertyTypeRef(PropertyTypeKind.DynamicValue);
    }

    private bool TryBuildCustomUnionModel(
        List<JsonVal> nonDynamicBranches,
        string? description,
        string typeHintPrefix,
        HashSet<string> visitedRefs,
        out UnionModel unionModel)
    {
        unionModel = null!;

        // Only build a custom union class when branches are cleanly distinguishable in C# and JSON:
        // e.g. at most one enum/string, at most one number, at most one bool, and structured object branches
        // with distinct required/property keys (like Basic Catalog Icon.name: enum | {svgPath} | DataBinding).
        var branches = new List<UnionBranchModel>();
        var hasStringOrEnum = false;
        var hasNumber = false;
        var hasBool = false;
        var usedObjectDiscriminators = new HashSet<string>(StringComparer.Ordinal);
        var pendingEnums = new List<EnumModel>();
        var pendingObjects = new List<NestedObjectModel>();

        foreach (var branch in nonDynamicBranches)
        {
            var enumVals = ExtractStringEnumValues(branch);
            if (enumVals is { Count: > 0 })
            {
                if (hasStringOrEnum)
                {
                    return false;
                }

                hasStringOrEnum = true;
                var enumName = ReserveTypeName(typeHintPrefix);
                var em = BuildEnumModelWithName(enumName, branch.GetStringProperty("description") ?? description, enumVals);
                pendingEnums.Add(em);
                branches.Add(new UnionBranchModel(UnionBranchKind.OpenEnum, "EnumValue", em.Name));
                continue;
            }

            var typeStr = branch.GetStringProperty("type");
            if (typeStr == "string")
            {
                if (hasStringOrEnum)
                {
                    return false;
                }

                hasStringOrEnum = true;
                branches.Add(new UnionBranchModel(UnionBranchKind.String, "StringValue"));
                continue;
            }

            if (typeStr is "number" or "integer")
            {
                if (hasNumber)
                {
                    return false;
                }

                hasNumber = true;
                branches.Add(new UnionBranchModel(UnionBranchKind.Double, "NumberValue"));
                continue;
            }

            if (typeStr == "boolean")
            {
                if (hasBool)
                {
                    return false;
                }

                hasBool = true;
                branches.Add(new UnionBranchModel(UnionBranchKind.Boolean, "BooleanValue"));
                continue;
            }

            if (typeStr == "object" && branch.GetPropertyOrNull("properties")?.AsObjectEntries() is { Count: > 0 } objProps)
            {
                var keys = objProps.Select(p => p.Key).ToList();
                var primaryKey = keys[0];
                if (!usedObjectDiscriminators.Add(primaryKey))
                {
                    return false;
                }

                var suffix = keys.Count == 1
                    ? CSharpIdentifierHelper.ToPascalCase(primaryKey, "Object")
                    : "Object";
                var objModelName = ReserveTypeName(typeHintPrefix + suffix);
                var reqs = ExtractRequiredSet(branch);
                var model = BuildNestedObjectModelWithName(objModelName, branch.GetStringProperty("description"), objProps, reqs);
                pendingObjects.Add(model);

                var discriminatorKeys = new List<string> { primaryKey };
                var snake = CSharpIdentifierHelper.ToSnakeCaseIfDifferent(primaryKey);
                if (snake is not null)
                {
                    discriminatorKeys.Add(snake);
                }

                var branchPropName = CSharpIdentifierHelper.ToPascalCase(suffix, "ObjectValue");
                branches.Add(new UnionBranchModel(
                    UnionBranchKind.NestedObject,
                    branchPropName,
                    model.Name,
                    new EquatableArray<string>(discriminatorKeys)));
                continue;
            }

            return false;
        }

        if (branches.Count < 2)
        {
            return false;
        }

        // Always support DataBinding & FunctionCall on dynamic unions
        branches.Add(new UnionBranchModel(UnionBranchKind.DataBinding, "Binding"));
        branches.Add(new UnionBranchModel(UnionBranchKind.FunctionCall, "Call"));

        // Commit generated enums/objects only after confirming union is valid!
        _enums.AddRange(pendingEnums);
        _nestedModels.AddRange(pendingObjects);

        var unionName = ReserveTypeName(typeHintPrefix + "Value");
        unionModel = new UnionModel(
            Name: unionName,
            Description: description,
            Branches: new EquatableArray<UnionBranchModel>(branches));
        _unions.Add(unionModel);
        return true;
    }

    private PropertyTypeRef ResolveArraySchema(JsonVal schema, string typeHintPrefix, HashSet<string> visitedRefs)
    {
        var items = schema.GetPropertyOrNull("items");
        if (items is null || items.Kind != JsonValKind.Object)
        {
            return new PropertyTypeRef(PropertyTypeKind.JsonArray);
        }

        var itemHint = CSharpIdentifierHelper.Singularize(typeHintPrefix) + "Item";
        var elemType = ResolvePropertyType(items, itemHint, visitedRefs);
        return new PropertyTypeRef(PropertyTypeKind.List, ElementType: elemType);
    }

    private PropertyTypeRef ResolveObjectSchema(JsonVal schema, string typeHintPrefix, HashSet<string> visitedRefs)
    {
        var props = schema.GetPropertyOrNull("properties")?.AsObjectEntries();
        if (props is { Count: > 0 })
        {
            var nested = ResolveObjectSchemaAsModel(schema, typeHintPrefix, schema.GetStringProperty("description"), visitedRefs);
            return new PropertyTypeRef(PropertyTypeKind.NestedObject, nested.Name);
        }

        var addProps = schema.GetPropertyOrNull("additionalProperties");
        if (addProps is { Kind: JsonValKind.Object })
        {
            var valueType = ResolvePropertyType(addProps, typeHintPrefix + "Value", visitedRefs);
            return new PropertyTypeRef(PropertyTypeKind.Dictionary, ElementType: valueType);
        }

        return new PropertyTypeRef(PropertyTypeKind.JsonObject);
    }

    private NestedObjectModel ResolveObjectSchemaAsModel(
        JsonVal schema,
        string typeHintPrefix,
        string? description,
        HashSet<string> visitedRefs)
    {
        var props = schema.GetPropertyOrNull("properties")!.AsObjectEntries()!;
        var reqs = ExtractRequiredSet(schema);
        return CreateNestedObjectModel(typeHintPrefix, description ?? schema.GetStringProperty("description"), props, reqs);
    }

    private NestedObjectModel CreateNestedObjectModel(
        string typeHintPrefix,
        string? description,
        IReadOnlyList<KeyValuePair<string, JsonVal>> rawProps,
        HashSet<string> requiredSet)
    {
        var modelName = ReserveTypeName(typeHintPrefix);
        var model = BuildNestedObjectModelWithName(modelName, description, rawProps, requiredSet);
        _nestedModels.Add(model);
        return model;
    }

    private NestedObjectModel BuildNestedObjectModelWithName(
        string modelName,
        string? description,
        IReadOnlyList<KeyValuePair<string, JsonVal>> rawProps,
        HashSet<string> requiredSet)
    {
        var reservedProps = new HashSet<string>(StringComparer.Ordinal)
        {
            modelName,
            "ToJsonObject",
            "ToJsonString",
            "Validate",
            "FromJson",
        };
        var usedParams = new HashSet<string>(StringComparer.Ordinal);
        var properties = new List<PropertyModel>(rawProps.Count);

        foreach (var kv in rawProps)
        {
            var propWire = kv.Key;
            var propSchema = kv.Value;
            var propCs = AllocatePropertyName(propWire, reservedProps);
            var paramName = AllocateParameterName(propWire, usedParams);
            var propType = ResolvePropertyType(
                propSchema,
                modelName + CSharpIdentifierHelper.ToPascalCase(propWire, "Prop"),
                new HashSet<string>(StringComparer.Ordinal));
            var isChildSlot = propType.Kind is PropertyTypeKind.Child or PropertyTypeKind.ChildList;
            var defaultVal = propSchema.GetPropertyOrNull("default");
            var defaultDoc = defaultVal is not null && defaultVal.Kind != JsonValKind.Null
                ? defaultVal.ToDisplayString()
                : null;

            properties.Add(new PropertyModel(
                WireName: propWire,
                CSharpName: propCs,
                ParameterName: paramName,
                SnakeCaseAlias: CSharpIdentifierHelper.ToSnakeCaseIfDifferent(propWire),
                Description: propSchema.GetStringProperty("description"),
                DefaultDoc: defaultDoc,
                IsRequired: requiredSet.Contains(propWire),
                IsChildSlot: isChildSlot,
                TypeRef: propType));
        }

        return new NestedObjectModel(
            Name: modelName,
            Description: description,
            Properties: new EquatableArray<PropertyModel>(properties));
    }

    private EnumModel CreateEnumModel(string typeHintPrefix, string? description, List<string> wireValues)
    {
        var name = ReserveTypeName(typeHintPrefix);
        var model = BuildEnumModelWithName(name, description, wireValues);
        _enums.Add(model);
        return model;
    }

    private static EnumModel BuildEnumModelWithName(string enumName, string? description, List<string> wireValues)
    {
        var usedMembers = new HashSet<string>(StringComparer.Ordinal);
        var members = new List<EnumMemberModel>(wireValues.Count);
        foreach (var wire in wireValues)
        {
            var baseName = CSharpIdentifierHelper.ToPascalCase(wire, "Value");
            if (baseName.Length > 0 && baseName[0] == '_')
            {
                baseName = "Value" + baseName;
            }

            var candidate = baseName;
            var suffix = 2;
            while (!usedMembers.Add(candidate))
            {
                candidate = baseName + suffix;
                suffix++;
            }

            members.Add(new EnumMemberModel(candidate, wire));
        }

        return new EnumModel(
            Name: enumName,
            Description: description,
            Members: new EquatableArray<EnumMemberModel>(members));
    }

    private List<FunctionModel> ParseFunctions()
    {
        var result = new List<FunctionModel>();
        var fnVal = _root.GetPropertyOrNull("functions");
        if (fnVal is null)
        {
            return result;
        }

        var rawFunctions = new List<(string WireName, JsonVal Schema)>();
        if (fnVal.Kind == JsonValKind.Object)
        {
            foreach (var kv in fnVal.AsObjectEntries()!)
            {
                if (kv.Value.Kind == JsonValKind.Object)
                {
                    rawFunctions.Add((kv.Key, kv.Value));
                }
            }
        }
        else if (fnVal.Kind == JsonValKind.Array)
        {
            foreach (var item in fnVal.AsArray()!)
            {
                if (item.Kind == JsonValKind.Object)
                {
                    var name = item.GetStringProperty("name");
                    if (!string.IsNullOrEmpty(name))
                    {
                        rawFunctions.Add((name!, item));
                    }
                }
            }
        }

        var usedMethodNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (wireName, fnSchema) in rawFunctions)
        {
            var methodBase = CSharpIdentifierHelper.ToPascalCase(wireName, "Invoke");
            var methodName = methodBase;
            var suffix = 2;
            while (!usedMethodNames.Add(methodName))
            {
                methodName = methodBase + suffix;
                suffix++;
            }

            var desc = fnSchema.GetStringProperty("description");
            var returnType = fnSchema.GetStringProperty("returnType");

            // Extract args schema: either properties.args (v0.9/v1.0 object schema) or parameters (array-form)
            var argsSchema = fnSchema.GetPropertyOrNull("properties")?.GetPropertyOrNull("args")
                ?? fnSchema.GetPropertyOrNull("parameters");

            var argsList = new List<FunctionArgModel>();
            if (argsSchema is { Kind: JsonValKind.Object })
            {
                var argProps = argsSchema.GetPropertyOrNull("properties")?.AsObjectEntries();
                var argReqs = ExtractRequiredSet(argsSchema);
                var usedArgParams = new HashSet<string>(StringComparer.Ordinal)
                {
                    "catalogId",
                    "returnType",
                };

                if (argProps is not null)
                {
                    foreach (var kv in argProps)
                    {
                        var argWire = kv.Key;
                        var argSchema = kv.Value;
                        var argParam = AllocateParameterName(argWire, usedArgParams);
                        var argType = ResolveFunctionArgType(argSchema, methodName + CSharpIdentifierHelper.ToPascalCase(argWire, "Arg"));

                        argsList.Add(new FunctionArgModel(
                            WireName: argWire,
                            ParameterName: argParam,
                            Description: argSchema.GetStringProperty("description"),
                            IsRequired: argReqs.Contains(argWire),
                            TypeRef: argType));
                    }
                }
            }

            result.Add(new FunctionModel(
                WireName: wireName,
                MethodName: methodName,
                Description: desc,
                ReturnType: returnType,
                Args: new EquatableArray<FunctionArgModel>(argsList)));
        }

        return result;
    }

    private PropertyTypeRef ResolveFunctionArgType(JsonVal argSchema, string hintPrefix)
    {
        // In catalog function schemas, an empty `{}` or `{ "description": "..." }` accepts any DynamicValue.
        var resolved = ResolvePropertyType(argSchema, hintPrefix, new HashSet<string>(StringComparer.Ordinal));
        return resolved.Kind == PropertyTypeKind.JsonNode
            ? new PropertyTypeRef(PropertyTypeKind.DynamicValue)
            : resolved;
    }

    private void CollectPlainObjectProperties(
        JsonVal schema,
        List<KeyValuePair<string, JsonVal>> mergedProps,
        HashSet<string> seen,
        HashSet<string> requiredSet,
        HashSet<string> visitedRefs)
    {
        var resolved = DereferenceLocal(schema, visitedRefs);
        var props = resolved.GetPropertyOrNull("properties")?.AsObjectEntries();
        if (props is not null)
        {
            foreach (var kv in props)
            {
                if (seen.Add(kv.Key))
                {
                    mergedProps.Add(kv);
                }
            }
        }

        foreach (var req in ExtractRequiredSet(resolved))
        {
            requiredSet.Add(req);
        }
    }

    private JsonVal DereferenceLocal(JsonVal schema, HashSet<string> visitedRefs)
    {
        var current = schema;
        var guard = 0;
        while (current.Kind == JsonValKind.Object && guard++ < 16)
        {
            var refStr = current.GetStringProperty("$ref");
            if (string.IsNullOrEmpty(refStr) || !refStr!.StartsWith("#/", StringComparison.Ordinal))
            {
                break;
            }

            if (!visitedRefs.Contains(refStr) && TryResolveLocalRef(refStr, out var target))
            {
                current = target;
            }
            else
            {
                break;
            }
        }

        return current;
    }

    private bool TryResolveLocalRef(string refStr, out JsonVal target)
    {
        target = JsonVal.Null;
        if (!refStr.StartsWith("#/", StringComparison.Ordinal))
        {
            return false;
        }

        var parts = refStr.Substring(2).Split('/');
        var current = _root;
        foreach (var rawPart in parts)
        {
            var part = rawPart.Replace("~1", "/").Replace("~0", "~");
            if (!current.TryGetProperty(part, out var next))
            {
                return false;
            }

            current = next;
        }

        target = current;
        return true;
    }

    private static string? ExtractCommonRefName(string? refStr)
    {
        if (string.IsNullOrWhiteSpace(refStr))
        {
            return null;
        }

        var value = refStr!;
        if (value.IndexOf("common_types.json", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return null;
        }

        var slash = value.LastIndexOf('/');
        return slash >= 0 && slash + 1 < value.Length ? value.Substring(slash + 1) : null;
    }

    private static bool TryMapCommonType(string commonDefName, out PropertyTypeRef typeRef)
    {
        switch (commonDefName)
        {
            case "DynamicString":
                typeRef = new PropertyTypeRef(PropertyTypeKind.DynamicString);
                return true;
            case "DynamicNumber":
                typeRef = new PropertyTypeRef(PropertyTypeKind.DynamicNumber);
                return true;
            case "DynamicBoolean":
                typeRef = new PropertyTypeRef(PropertyTypeKind.DynamicBoolean);
                return true;
            case "DynamicStringList":
                typeRef = new PropertyTypeRef(PropertyTypeKind.DynamicStringList);
                return true;
            case "DynamicValue":
                typeRef = new PropertyTypeRef(PropertyTypeKind.DynamicValue);
                return true;
            case "DataBinding":
                typeRef = new PropertyTypeRef(PropertyTypeKind.DataBinding);
                return true;
            case "FunctionCall":
                typeRef = new PropertyTypeRef(PropertyTypeKind.FunctionCall);
                return true;
            case "Action":
                typeRef = new PropertyTypeRef(PropertyTypeKind.Action);
                return true;
            case "AccessibilityAttributes":
                typeRef = new PropertyTypeRef(PropertyTypeKind.AccessibilityAttributes);
                return true;
            case "CheckRule":
                typeRef = new PropertyTypeRef(PropertyTypeKind.CheckRule);
                return true;
            case "Child":
            case "ComponentId":
                typeRef = new PropertyTypeRef(PropertyTypeKind.Child);
                return true;
            case "ChildList":
                typeRef = new PropertyTypeRef(PropertyTypeKind.ChildList);
                return true;
            default:
                typeRef = new PropertyTypeRef(PropertyTypeKind.JsonNode);
                return false;
        }
    }

    private static List<string>? ExtractStringEnumValues(JsonVal schema)
    {
        var arr = schema.GetPropertyOrNull("enum")?.AsArray();
        if (arr is null || arr.Count == 0)
        {
            return null;
        }

        var values = new List<string>(arr.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in arr)
        {
            var s = item.AsString();
            if (s is null)
            {
                return null;
            }

            if (seen.Add(s))
            {
                values.Add(s);
            }
        }

        return values;
    }

    private static bool TryMergeStringEnums(List<JsonVal> branches, out List<string> merged)
    {
        merged = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in branches)
        {
            var vals = ExtractStringEnumValues(b);
            if (vals is null)
            {
                return false;
            }

            foreach (var v in vals)
            {
                if (seen.Add(v))
                {
                    merged.Add(v);
                }
            }
        }

        return merged.Count > 0;
    }

    private static HashSet<string> ExtractRequiredSet(JsonVal schema)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var reqs = schema.GetPropertyOrNull("required")?.AsArray();
        if (reqs is not null)
        {
            foreach (var item in reqs)
            {
                var s = item.AsString();
                if (!string.IsNullOrEmpty(s))
                {
                    result.Add(s!);
                }
            }
        }

        return result;
    }

    private static HashSet<string> ParseNameList(string? raw)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return set;
        }

        var parts = raw!.Split(new[] { ',', ';', ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            set.Add(part.Trim());
        }

        return set;
    }

    private string ReserveTypeName(string desired)
    {
        var clean = CSharpIdentifierHelper.ToPascalCase(desired, "GeneratedType");
        var candidate = clean;
        var suffix = 2;
        while (!_usedTypeNames.Add(candidate))
        {
            candidate = clean + suffix;
            suffix++;
        }

        return candidate;
    }

    private static string AllocatePropertyName(string wireName, HashSet<string> reserved)
    {
        var baseName = CSharpIdentifierHelper.ToPascalCase(wireName, "Property");
        if (reserved.Add(baseName))
        {
            return baseName;
        }

        var withValue = baseName + "Value";
        if (reserved.Add(withValue))
        {
            return withValue;
        }

        var suffix = 2;
        while (true)
        {
            var candidate = baseName + suffix;
            if (reserved.Add(candidate))
            {
                return candidate;
            }

            suffix++;
        }
    }

    private static string AllocateParameterName(string wireName, HashSet<string> usedParams)
    {
        var candidate = CSharpIdentifierHelper.ToCamelCase(wireName, "value");
        var raw = candidate.StartsWith("@", StringComparison.Ordinal) ? candidate.Substring(1) : candidate;
        if (usedParams.Add(raw))
        {
            return candidate;
        }

        var suffix = 2;
        while (true)
        {
            var nextRaw = raw + suffix;
            if (usedParams.Add(nextRaw))
            {
                return CSharpIdentifierHelper.EscapeIfKeyword(nextRaw);
            }

            suffix++;
        }
    }
}
