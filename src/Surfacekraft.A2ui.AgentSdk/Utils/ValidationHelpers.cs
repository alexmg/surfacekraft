using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// Graph integrity, topology analysis, and composition constraint helpers for ComponentModel trees.
/// </summary>
public static class ValidationHelpers
{
    /// <summary>Default root component identifier expected on a surface.</summary>
    public const string DefaultRootId = "root";
    /// <summary>Maximum allowed nesting depth for JSON payloads and component trees.</summary>
    public const int MaxGlobalDepth = 50;

    /// <summary>Regular expression matching permissive JSON Pointer paths allowed during validation.</summary>
    public static readonly Regex RelaxedPathPattern =
        new("^(?:(?:/(?:[^~/]|~[01])*)*|(?:[^~/]|~[01])+(?:/(?:[^~/]|~[01])*)*)$", RegexOptions.Compiled);

    /// <summary>Validates root presence and checks for dangling child component references.</summary>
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

    /// <summary>Validates JSON nesting depth and path syntax across a payload subtree.</summary>
    public static void ValidateRecursionAndPaths(JsonNode? data, int startDepth = 0)
    {
        if (startDepth < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startDepth), "startDepth must be >= 0");
        }

        static void Traverse(JsonNode? item, int globalDepth)
        {
            if (globalDepth > MaxGlobalDepth)
            {
                throw new A2uiRecursionError($"Global recursion limit exceeded: Depth > {MaxGlobalDepth}");
            }

            if (item is JsonArray arr)
            {
                foreach (var x in arr)
                {
                    Traverse(x, globalDepth + 1);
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

                foreach (var kv in obj)
                {
                    Traverse(kv.Value, globalDepth + 1);
                }
            }
        }

        Traverse(data, startDepth);
    }

    /// <summary>Traverses component references to detect cycles, excessive depth, and unreachable orphan components.</summary>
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

    /// <summary>Determines whether any component in <paramref name="catalog"/> declares allowed parent or child rules.</summary>
    public static bool DeclaresCompositionRules(A2uiCatalog? catalog) =>
        catalog is not null &&
        catalog.Components.Values.Any(c =>
            c.AllowedParents is { Count: > 0 } ||
            c.AllowedChildren is { Count: > 0 });

    /// <summary>Validates parent-child composition constraints declared by catalog components across <paramref name="components"/>.</summary>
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

    /// <summary>Verifies that a component's parents satisfy its <see cref="ComponentApi.AllowedParents"/> constraint.</summary>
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

    /// <summary>Verifies that a container's children satisfy its <see cref="ComponentApi.AllowedChildren"/> constraint.</summary>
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
