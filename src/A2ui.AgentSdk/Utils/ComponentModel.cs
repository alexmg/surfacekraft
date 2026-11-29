using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.Utils;

/// <summary>
/// Represents a single active UI component instance on a surface.
/// </summary>
public sealed class ComponentModel
{
    private static readonly HashSet<string> V08SingleRefFields = new(StringComparer.Ordinal)
    {
        "child",
        "contentChild",
        "entryPointChild",
        ComponentRefSpec.ComponentIdKey,
    };

    private static readonly HashSet<string> V08ListRefFields = new(StringComparer.Ordinal)
    {
        "children",
        "explicitList",
        "template",
        "tabs",
    };

    private static readonly HashSet<string> V08NonChildProps = new(StringComparer.OrdinalIgnoreCase)
    {
        "text",
        "title",
        "label",
        "description",
        "icon",
        "url",
        "path",
        "value",
        "key",
        "id",
        "component",
        "type",
        "variant",
        "size",
        "color",
        "action",
        "style",
        "styles",
        "theme",
        "weight",
        "align",
        "distribution",
        "disabled",
        "selected",
        "usageHint",
    };

    private JsonObject _properties;
    private JsonObject? _metadata;

    public ComponentModel(
        string id,
        string type,
        A2uiCatalog catalog,
        JsonObject? properties = null,
        JsonObject? metadata = null)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        Type = type ?? throw new ArgumentNullException(nameof(type));
        Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _properties = properties is not null ? (JsonObject)properties.DeepClone() : new JsonObject();
        Uax31.ValidateMetadata(metadata, $"component '{id}' metadata");
        _metadata = Uax31.NormalizeMetadata(metadata);
    }

    public string Id { get; }
    public string Type { get; }
    public string Component => Type;
    public A2uiCatalog Catalog { get; }

    public JsonObject Properties
    {
        get => (JsonObject)_properties.DeepClone();
        set => _properties = value is not null ? (JsonObject)value.DeepClone() : new JsonObject();
    }

    internal JsonObject InternalProperties
    {
        get => _properties;
        set => _properties = value;
    }

    public JsonObject? Metadata
    {
        get => Uax31.CloneMetadata(_metadata);
        set
        {
            Uax31.ValidateMetadata(value, $"component '{Id}' metadata");
            _metadata = Uax31.NormalizeMetadata(value);
        }
    }

    internal JsonObject? InternalMetadata
    {
        get => _metadata;
        set => _metadata = value;
    }

    public JsonObject ComponentTree
    {
        get
        {
            var tree = (JsonObject)_properties.DeepClone();
            tree["id"] = Id;
            tree["component"] = Type;
            if (_metadata is not null)
            {
                tree["@metadata"] = Uax31.CloneMetadata(_metadata);
            }

            return tree;
        }
    }

    public void ApplyUpdate(JsonObject newProperties, JsonObject? newMetadata)
    {
        Uax31.ValidateMetadata(newMetadata, $"component '{Id}' metadata");
        var nextMeta = Uax31.NormalizeMetadata(newMetadata);
        _properties = (JsonObject)newProperties.DeepClone();
        _metadata = nextMeta;
    }

    public void Validate(ValidationConfig? config = null) =>
        new PayloadValidator(Catalog, config).ValidateComponent(ComponentTree);

    public IEnumerable<(string RefId, string PropertyPath)> GetChildReferences(
        IReadOnlySet<string>? knownComponentIds = null,
        A2uiCatalog? catalog = null)
    {
        var targetCatalog = catalog ?? Catalog;
        var refSpec = targetCatalog.GetComponentRefSpec(Type);
        if (refSpec is not null && (refSpec.SingleRefs.Count > 0 || refSpec.ListRefs.Count > 0))
        {
            foreach (var r in refSpec.ExtractChildReferences(_properties))
            {
                yield return r;
            }

            yield break;
        }

        var inferRefs = refSpec is null || targetCatalog.Version == A2uiVersion.V08;
        if (!inferRefs)
        {
            yield break;
        }

        foreach (var kv in _properties)
        {
            if (kv.Key is "id" or "component")
            {
                continue;
            }

            if (IsV08HeuristicChildPropKey(kv.Key, kv.Value, knownComponentIds))
            {
                foreach (var (refId, subPath) in ComponentRefSpec.ExtractChildRefsFromVal(kv.Value))
                {
                    var fullPath = string.IsNullOrEmpty(subPath) ? kv.Key : $"{kv.Key}.{subPath}";
                    yield return (refId, fullPath);
                }
            }
        }
    }

    public static bool IsV08HeuristicChildPropKey(
        string key,
        JsonNode? val = null,
        IReadOnlySet<string>? knownIds = null)
    {
        if (V08NonChildProps.Contains(key))
        {
            return false;
        }

        if (V08SingleRefFields.Contains(key) ||
            V08ListRefFields.Contains(key) ||
            key.EndsWith("Child", StringComparison.Ordinal) ||
            key.EndsWith("children", StringComparison.Ordinal) ||
            key.StartsWith("child", StringComparison.Ordinal) ||
            key.StartsWith("children", StringComparison.Ordinal))
        {
            return true;
        }

        if (val is JsonArray arr)
        {
            return arr.Any(item =>
                (item is JsonValue sv && sv.TryGetValue<string>(out var s) && knownIds is not null && knownIds.Contains(s)) ||
                (item is JsonObject obj && (obj.ContainsKey(ComponentRefSpec.ChildKey) || obj.ContainsKey(ComponentRefSpec.ComponentIdKey))));
        }

        if (val is JsonObject valObj)
        {
            return valObj.ContainsKey(ComponentRefSpec.ChildKey) || valObj.ContainsKey(ComponentRefSpec.ComponentIdKey);
        }

        return false;
    }
}

/// <summary>
/// Represents an active A2UI surface state including its catalogs, components, data model, theme, and metadata.
/// </summary>
public sealed class SurfaceState
{
    private readonly List<string> _componentOrder = [];
    private readonly Dictionary<string, ComponentModel> _components = new(StringComparer.Ordinal);
    private JsonObject? _metadata;
    private JsonObject _theme;

    public SurfaceState(
        string id,
        A2uiCatalog? defaultCatalog = null,
        IReadOnlyDictionary<string, A2uiCatalog>? availableCatalogs = null,
        string rootId = "root",
        bool sendDataModel = false,
        JsonObject? theme = null,
        JsonObject? metadata = null,
        A2uiVersion? protocolVersion = null)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        DefaultCatalog = defaultCatalog;

        var catMap = new Dictionary<string, A2uiCatalog>(StringComparer.Ordinal);
        if (defaultCatalog is not null)
        {
            catMap[defaultCatalog.CatalogId] = defaultCatalog;
        }

        if (availableCatalogs is not null)
        {
            foreach (var kv in availableCatalogs)
            {
                catMap[kv.Key] = kv.Value;
            }
        }

        AvailableCatalogs = catMap;
        ProtocolVersion = protocolVersion
            ?? defaultCatalog?.Version
            ?? catMap.Values.FirstOrDefault()?.Version
            ?? A2uiVersion.V10;
        RootId = string.IsNullOrEmpty(rootId) ? "root" : rootId;
        SendDataModel = sendDataModel;
        _theme = theme is not null ? (JsonObject)theme.DeepClone() : new JsonObject();
        Uax31.ValidateMetadata(metadata, $"surface '{id}' metadata");
        _metadata = Uax31.NormalizeMetadata(metadata);
        DataModel = new DataModel();
    }

    public string Id { get; }
    public A2uiCatalog? DefaultCatalog { get; }
    public IReadOnlyDictionary<string, A2uiCatalog> AvailableCatalogs { get; }
    public A2uiVersion ProtocolVersion { get; }
    public string RootId { get; set; }
    public bool SendDataModel { get; set; }
    public DataModel DataModel { get; }

    public JsonObject Theme
    {
        get => (JsonObject)_theme.DeepClone();
        set => _theme = value is not null ? (JsonObject)value.DeepClone() : new JsonObject();
    }

    internal JsonObject InternalTheme
    {
        get => _theme;
        set => _theme = value;
    }

    public JsonObject? Metadata
    {
        get => Uax31.CloneMetadata(_metadata);
        set
        {
            Uax31.ValidateMetadata(value, $"surface '{Id}' metadata");
            _metadata = Uax31.NormalizeMetadata(value);
        }
    }

    internal JsonObject? InternalMetadata
    {
        get => _metadata;
        set => _metadata = value;
    }

    public IReadOnlyDictionary<string, ComponentModel> Components => _components;

    public IEnumerable<KeyValuePair<string, ComponentModel>> OrderedComponents =>
        _componentOrder
            .Where(_components.ContainsKey)
            .Select(k => new KeyValuePair<string, ComponentModel>(k, _components[k]));

    public ComponentModel? GetComponent(string id) =>
        _components.TryGetValue(id, out var comp) ? comp : null;

    internal void SetComponent(ComponentModel component)
    {
        if (!_components.ContainsKey(component.Id))
        {
            _componentOrder.Add(component.Id);
        }

        _components[component.Id] = component;
    }

    internal int GetComponentIndex(string id) => _componentOrder.IndexOf(id);

    internal void InsertComponent(int position, ComponentModel component)
    {
        _components.Remove(component.Id);
        _componentOrder.Remove(component.Id);
        var idx = Math.Clamp(position, 0, _componentOrder.Count);
        _componentOrder.Insert(idx, component.Id);
        _components[component.Id] = component;
    }

    internal bool RemoveComponent(string id)
    {
        if (_components.Remove(id))
        {
            _componentOrder.Remove(id);
            return true;
        }

        return false;
    }

    internal SurfaceSnapshot CaptureSnapshot()
    {
        var comps = new List<(string Id, string Type, A2uiCatalog Catalog, JsonObject Props, JsonObject? Meta)>(_componentOrder.Count);
        foreach (var id in _componentOrder)
        {
            if (_components.TryGetValue(id, out var comp))
            {
                comps.Add((
                    comp.Id,
                    comp.Type,
                    comp.Catalog,
                    (JsonObject)comp.InternalProperties.DeepClone(),
                    Uax31.CloneMetadata(comp.InternalMetadata)));
            }
        }

        return new SurfaceSnapshot(
            Id,
            DefaultCatalog,
            AvailableCatalogs,
            ProtocolVersion,
            RootId,
            SendDataModel,
            (JsonObject)_theme.DeepClone(),
            Uax31.CloneMetadata(_metadata),
            (JsonObject)DataModel.InternalData.DeepClone(),
            comps);
    }

    internal void RestoreSnapshot(SurfaceSnapshot snapshot)
    {
        RootId = snapshot.RootId;
        SendDataModel = snapshot.SendDataModel;
        _theme = (JsonObject)snapshot.Theme.DeepClone();
        _metadata = Uax31.CloneMetadata(snapshot.Metadata);
        DataModel.InternalData = (JsonObject)snapshot.Data.DeepClone();
        _components.Clear();
        _componentOrder.Clear();
        foreach (var item in snapshot.Components)
        {
            _componentOrder.Add(item.Id);
            _components[item.Id] = new ComponentModel(
                item.Id,
                item.Type,
                item.Catalog,
                (JsonObject)item.Props.DeepClone(),
                Uax31.CloneMetadata(item.Meta));
        }
    }
}

public sealed record SurfaceSnapshot(
    string Id,
    A2uiCatalog? DefaultCatalog,
    IReadOnlyDictionary<string, A2uiCatalog> AvailableCatalogs,
    A2uiVersion ProtocolVersion,
    string RootId,
    bool SendDataModel,
    JsonObject Theme,
    JsonObject? Metadata,
    JsonObject Data,
    IReadOnlyList<(string Id, string Type, A2uiCatalog Catalog, JsonObject Props, JsonObject? Meta)> Components);

/// <summary>
/// Graph integrity, topology analysis, and composition constraint helpers for ComponentModel trees.
/// </summary>
public static class ValidationHelpers
{
    public const string DefaultRootId = "root";
    public const int MaxGlobalDepth = 50;
    public const int MaxFuncCallDepth = 5;

    public static readonly Regex RelaxedPathPattern =
        new("^(?:(?:/(?:[^~/]|~[01])*)*|(?:[^~/]|~[01])+(?:/(?:[^~/]|~[01])*)*)$", RegexOptions.Compiled);

    public static void ValidateComponentIntegrity(
        IReadOnlyDictionary<string, ComponentModel> components,
        string rootId = DefaultRootId,
        ValidationConfig? config = null,
        IEnumerable<string>? orderedIds = null,
        string? surfaceId = null)
    {
        var allowDangling = config?.AllowDanglingReferences ?? false;
        var allowMissingRoot = config?.AllowMissingRoot ?? false;

        var ids = components.Keys.ToHashSet(StringComparer.Ordinal);
        if (!allowMissingRoot && !ids.Contains(rootId))
        {
            throw new A2uiIntegrityError($"Missing root component: No component has id='{rootId}'", surfaceId: surfaceId);
        }

        if (allowDangling)
        {
            return;
        }

        var keys = orderedIds ?? components.Keys;
        foreach (var compId in keys)
        {
            if (string.IsNullOrEmpty(compId) || !components.TryGetValue(compId, out var comp))
            {
                continue;
            }

            foreach (var (refId, fieldName) in comp.GetChildReferences(knownComponentIds: ids))
            {
                if (!ids.Contains(refId))
                {
                    throw new A2uiIntegrityError(
                        $"Dangling reference: Component '{compId}' references non-existent component '{refId}' in field '{fieldName}'",
                        surfaceId: surfaceId);
                }
            }
        }
    }

    public static void ValidateRecursionAndPaths(JsonNode? data)
    {
        static void Traverse(JsonNode? item, int globalDepth, int funcDepth)
        {
            if (globalDepth > MaxGlobalDepth)
            {
                throw new A2uiRecursionError($"Global recursion limit exceeded: Depth > {MaxGlobalDepth}");
            }

            if (item is JsonArray arr)
            {
                foreach (var x in arr)
                {
                    Traverse(x, globalDepth + 1, funcDepth);
                }

                return;
            }

            if (item is JsonObject obj)
            {
                foreach (var pathKey in new[] { "path", "@path" })
                {
                    if (obj.TryGetPropertyValue(pathKey, out var pathNode) &&
                        pathNode is JsonValue pv &&
                        pv.TryGetValue<string>(out var pathStr) &&
                        !RelaxedPathPattern.IsMatch(pathStr))
                    {
                        var msg = $"Invalid path syntax: '{pathStr}'";
                        throw new A2uiValidationError(
                            msg,
                            details: [new A2uiErrorDetail(pathKey, "invalid_pointer", msg)],
                            path: $"/{pathKey}");
                    }
                }

                var isFuncV08 = obj["functionCall"] is JsonObject;
                var isFuncV09 = (obj.ContainsKey("call") || obj.ContainsKey("@call")) && obj.ContainsKey("args");

                if (isFuncV08)
                {
                    if (funcDepth >= MaxFuncCallDepth)
                    {
                        throw new A2uiRecursionError($"Recursion limit exceeded: functionCall depth > {MaxFuncCallDepth}");
                    }

                    Traverse(obj["functionCall"], globalDepth + 1, funcDepth + 1);
                }
                else if (isFuncV09)
                {
                    if (funcDepth >= MaxFuncCallDepth)
                    {
                        throw new A2uiRecursionError($"Recursion limit exceeded: functionCall depth > {MaxFuncCallDepth}");
                    }

                    foreach (var kv in obj)
                    {
                        Traverse(kv.Value, globalDepth + 1, kv.Key == "args" ? funcDepth + 1 : funcDepth);
                    }
                }
                else
                {
                    foreach (var kv in obj)
                    {
                        Traverse(kv.Value, globalDepth + 1, funcDepth);
                    }
                }
            }
        }

        Traverse(data, 0, 0);
    }

    public static HashSet<string> AnalyzeTopology(
        IReadOnlyDictionary<string, ComponentModel> components,
        string rootId = DefaultRootId,
        ValidationConfig? config = null,
        IEnumerable<string>? orderedIds = null,
        string? surfaceId = null)
    {
        var allowOrphans = config?.AllowOrphanComponents ?? false;
        var allowMissingRoot = config?.AllowMissingRoot ?? false;
        var effectiveMaxDepth = config?.MaxDepth ?? MaxGlobalDepth;

        var adjList = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var allIds = components.Keys.ToHashSet(StringComparer.Ordinal);
        var keys = orderedIds ?? components.Keys;

        foreach (var compId in keys)
        {
            if (string.IsNullOrEmpty(compId) || !components.TryGetValue(compId, out var comp))
            {
                continue;
            }

            if (!adjList.TryGetValue(compId, out var neighbors))
            {
                neighbors = [];
                adjList[compId] = neighbors;
            }

            foreach (var (refId, fieldName) in comp.GetChildReferences(knownComponentIds: allIds))
            {
                if (refId == compId)
                {
                    throw new A2uiRecursionError(
                        $"Self-reference detected: Component '{compId}' references itself in field '{fieldName}'",
                        surfaceId: surfaceId);
                }

                neighbors.Add(refId);
            }
        }

        var visited = new HashSet<string>(StringComparer.Ordinal);
        var recursionStack = new HashSet<string>(StringComparer.Ordinal);

        void Dfs(string nodeId, int depth)
        {
            if (depth > effectiveMaxDepth)
            {
                throw new A2uiRecursionError($"Global recursion limit exceeded: logical depth > {effectiveMaxDepth}", surfaceId: surfaceId);
            }

            visited.Add(nodeId);
            recursionStack.Add(nodeId);

            if (adjList.TryGetValue(nodeId, out var neighbors))
            {
                foreach (var neighbor in neighbors)
                {
                    if (!allIds.Contains(neighbor))
                    {
                        continue;
                    }

                    if (!visited.Contains(neighbor))
                    {
                        Dfs(neighbor, depth + 1);
                    }
                    else if (recursionStack.Contains(neighbor))
                    {
                        var cycleNodes = recursionStack.SkipWhile(id => id != neighbor).ToList();
                        cycleNodes.Add(neighbor);
                        var cycleStr = string.Join(" -> ", cycleNodes);
                        throw new A2uiRecursionError(
                            $"Circular reference detected involving component '{neighbor}' (cycle: {cycleStr})",
                            surfaceId: surfaceId);
                    }
                }
            }

            recursionStack.Remove(nodeId);
        }

        var startNodes = new List<string>();
        if (allIds.Contains(rootId))
        {
            startNodes.Add(rootId);
        }

        if (allowMissingRoot)
        {
            foreach (var nodeId in allIds.OrderBy(x => x, StringComparer.Ordinal))
            {
                if (!startNodes.Contains(nodeId))
                {
                    startNodes.Add(nodeId);
                }
            }
        }

        foreach (var nodeId in startNodes)
        {
            if (!visited.Contains(nodeId))
            {
                Dfs(nodeId, 0);
            }
        }

        if (!allowMissingRoot && !allowOrphans)
        {
            var orphans = allIds.Except(visited, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (orphans.Count > 0)
            {
                throw new A2uiIntegrityError($"Component '{orphans[0]}' is not reachable from '{rootId}'", surfaceId: surfaceId);
            }
        }

        return visited;
    }

    public static bool DeclaresCompositionRules(A2uiCatalog? catalog) =>
        catalog is not null &&
        catalog.Components.Values.Any(c =>
            c.AllowedParents is { Count: > 0 } ||
            c.AllowedChildren is { Count: > 0 });

    public static void ValidateCompositionConstraints(
        IReadOnlyDictionary<string, ComponentModel> components,
        string rootId = DefaultRootId,
        IReadOnlyDictionary<string, int>? batchIndexMap = null,
        string? surfaceId = null,
        IEnumerable<string>? orderedIds = null)
    {
        var keys = (orderedIds ?? components.Keys).Where(components.ContainsKey).ToList();
        var typeMap = keys.ToDictionary(id => id, id => components[id].Type, StringComparer.Ordinal);
        var childRefsMap = new Dictionary<string, List<(string RefId, string Path)>>(StringComparer.Ordinal);

        foreach (var compId in keys)
        {
            var refs = components[compId].GetChildReferences().ToList();
            if (refs.Count > 0)
            {
                childRefsMap[compId] = refs;
            }
        }

        var parentMap = new Dictionary<string, List<(string ParentId, string ParentType)>>(StringComparer.Ordinal);
        foreach (var parentId in keys)
        {
            if (!childRefsMap.TryGetValue(parentId, out var refs))
            {
                continue;
            }

            var parentType = typeMap.GetValueOrDefault(parentId, "Unknown");
            foreach (var (childId, _) in refs)
            {
                if (!parentMap.TryGetValue(childId, out var parents))
                {
                    parents = [];
                    parentMap[childId] = parents;
                }

                parents.Add((parentId, parentType));
            }
        }

        foreach (var compId in keys)
        {
            var model = components[compId];
            var compApi = model.Catalog.GetComponent(model.Type);
            if (compApi is null)
            {
                continue;
            }

            CheckAllowedParents(
                compId,
                model,
                compApi,
                parentMap.GetValueOrDefault(compId) ?? [],
                isRoot: compId == rootId,
                batchIndexMap: batchIndexMap,
                surfaceId: surfaceId);

            var childRefs = childRefsMap.GetValueOrDefault(compId);
            CheckAllowedChildren(
                compId,
                model,
                compApi,
                childRefs?.Select(r => r.RefId) ?? [],
                id => typeMap.GetValueOrDefault(id),
                childRefs: childRefs,
                batchIndexMap: batchIndexMap,
                surfaceId: surfaceId);
        }
    }

    public static void CheckAllowedParents(
        string compId,
        ComponentModel model,
        ComponentApi componentApi,
        IEnumerable<(string ParentId, string ParentType)> parents,
        bool isRoot,
        IReadOnlyDictionary<string, int>? batchIndexMap = null,
        string? surfaceId = null)
    {
        if (componentApi.AllowedParents is not { Count: > 0 } allowedParents)
        {
            return;
        }

        var toCheck = new List<(string ParentId, string ParentType)>();
        if (isRoot)
        {
            toCheck.Add(("Surface", "Surface"));
        }

        toCheck.AddRange(parents);
        foreach (var (parentId, parentType) in toCheck)
        {
            if (!allowedParents.Contains(parentType, StringComparer.Ordinal))
            {
                var compIdx = 0;
                var hasIdx = batchIndexMap is not null && batchIndexMap.TryGetValue(compId, out compIdx);
                var jsonPtr = hasIdx
                    ? $"/components/{compIdx}"
                    : PayloadValidator.ToJsonPointer($"components.{compId}");
                var allowedStr = "[" + string.Join(", ", allowedParents.Select(p => $"'{p}'")) + "]";
                var msg = $"Component '{compId}' ({model.Type}) cannot be placed under parent '{parentId}' ({parentType}). Allowed parents: {allowedStr}.";
                throw new A2uiValidationError(
                    msg,
                    details: [new A2uiErrorDetail(jsonPtr, "UNALLOWED_PARENT", msg, surfaceId)],
                    code: "UNALLOWED_PARENT",
                    path: jsonPtr,
                    surfaceId: surfaceId);
            }
        }
    }

    public static void CheckAllowedChildren(
        string compId,
        ComponentModel model,
        ComponentApi componentApi,
        IEnumerable<string> children,
        Func<string, string?> typeOf,
        IReadOnlyList<(string RefId, string Path)>? childRefs = null,
        IReadOnlyDictionary<string, int>? batchIndexMap = null,
        string? surfaceId = null)
    {
        if (componentApi.AllowedChildren is not { Count: > 0 } allowedChildren)
        {
            return;
        }

        var refsIter = childRefs ?? children.Select(c => (c, string.Empty)).ToList();
        foreach (var (childId, fieldPath) in refsIter)
        {
            var childType = typeOf(childId);
            if (!string.IsNullOrEmpty(childType) && !allowedChildren.Contains(childType, StringComparer.Ordinal))
            {
                var jsonPtr = FormatChildConstraintPointer(compId, fieldPath, batchIndexMap);
                var allowedStr = "[" + string.Join(", ", allowedChildren.Select(c => $"'{c}'")) + "]";
                var msg = $"Container '{compId}' ({model.Type}) cannot contain child '{childId}' ({childType}). Allowed children: {allowedStr}.";
                throw new A2uiValidationError(
                    msg,
                    details: [new A2uiErrorDetail(jsonPtr, "UNALLOWED_CHILD", msg, surfaceId)],
                    code: "UNALLOWED_CHILD",
                    path: jsonPtr,
                    surfaceId: surfaceId);
            }
        }
    }

    private static string FormatChildConstraintPointer(
        string compId,
        string fieldPath,
        IReadOnlyDictionary<string, int>? batchIndexMap)
    {
        var baseSeg = batchIndexMap is not null && batchIndexMap.TryGetValue(compId, out var idx)
            ? idx.ToString()
            : compId;
        var dotPath = !string.IsNullOrEmpty(fieldPath)
            ? $"components.{baseSeg}.{fieldPath}"
            : $"components.{baseSeg}";
        return PayloadValidator.ToJsonPointer(dotPath);
    }
}
