using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Normalizes non-identifier A2UI component IDs (such as <c>f-nonstop</c>) and all schema-declared
/// child references into valid Express identifiers (<c>f_nonstop</c>) before decompilation.
/// </summary>
public static partial class ExpressIdentifierNormalizer
{
    /// <summary>
    /// Computes deterministic identifier renames for any IDs in <paramref name="ids"/> that are not
    /// already valid Express identifiers, resolving collisions with numeric suffixes (<c>_2</c>, <c>_3</c>, ...).
    /// </summary>
    public static Dictionary<string, string> ComputeRenames(IEnumerable<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var distinct = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var id in ids)
        {
            if (seen.Add(id))
            {
                distinct.Add(id);
                if (IdentifierRegex().IsMatch(id))
                {
                    taken.Add(id);
                }
            }
        }

        var rename = new Dictionary<string, string>(StringComparer.Ordinal);
        var suffix = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var id in distinct)
        {
            if (IdentifierRegex().IsMatch(id))
            {
                continue;
            }

            var baseName = NonWordRegex().Replace(id, "_");
            if (baseName.Length == 0 || !IdentifierStartRegex().IsMatch(baseName))
            {
                baseName = "_" + baseName;
            }

            var next = baseName;
            if (taken.Contains(next))
            {
                var n = suffix.TryGetValue(baseName, out var existing) ? existing : 2;
                while (taken.Contains($"{baseName}_{n}"))
                {
                    n++;
                }

                suffix[baseName] = n + 1;
                next = $"{baseName}_{n}";
            }

            taken.Add(next);
            rename[id] = next;
        }

        return rename;
    }

    /// <summary>
    /// Clones <paramref name="operations"/> and renames all non-identifier component IDs and their
    /// schema-declared child references using <paramref name="catalog"/>'s <see cref="A2uiCatalog.ComponentRefMap"/>.
    /// </summary>
    public static (List<JsonObject> Operations, int Renamed) NormalizeIds(
        A2uiCatalog catalog,
        IReadOnlyList<JsonObject> operations)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(operations);

        var allIds = new List<string>();
        foreach (var op in operations)
        {
            CollectComponentIds(op["createSurface"] as JsonObject, allIds);
            CollectComponentIds(op["updateComponents"] as JsonObject, allIds);
        }

        var rename = ComputeRenames(allIds);
        if (rename.Count == 0)
        {
            return (operations.Select(op => (JsonObject)op.DeepClone()).ToList(), 0);
        }

        var updated = new List<JsonObject>(operations.Count);
        foreach (var op in operations)
        {
            var clone = (JsonObject)op.DeepClone();
            RenameSurfaceOpComponents(catalog, clone["createSurface"] as JsonObject, rename);
            RenameSurfaceOpComponents(catalog, clone["updateComponents"] as JsonObject, rename);
            updated.Add(clone);
        }

        return (updated, rename.Count);
    }

    private static void RenameSurfaceOpComponents(
        A2uiCatalog catalog,
        JsonObject? payload,
        Dictionary<string, string> rename)
    {
        if (payload?["components"] is not JsonArray components)
        {
            return;
        }

        foreach (var item in components)
        {
            if (item is not JsonObject comp)
            {
                continue;
            }

            if (comp["id"] is JsonValue idVal &&
                idVal.TryGetValue<string>(out var oldId) &&
                rename.TryGetValue(oldId, out var newId))
            {
                comp["id"] = newId;
            }

            var type = comp["component"]?.GetValue<string>();
            if (string.IsNullOrEmpty(type) || !catalog.ComponentRefMap.TryGetValue(type, out var spec))
            {
                continue;
            }

            foreach (var propName in spec.SingleRefs)
            {
                if (comp.TryGetPropertyValue(propName, out var node) && node is not null)
                {
                    RenameRefNode(comp, propName, node, rename);
                }
            }

            foreach (var propName in spec.ListRefs)
            {
                if (!comp.TryGetPropertyValue(propName, out var node) || node is null)
                {
                    continue;
                }

                if (spec.ObjectArrayChildFields.TryGetValue(propName, out var arrFields) && node is JsonArray objArr)
                {
                    foreach (var elem in objArr)
                    {
                        if (elem is not JsonObject elemObj)
                        {
                            continue;
                        }

                        foreach (var field in arrFields)
                        {
                            if (elemObj.TryGetPropertyValue(field, out var fNode) && fNode is not null)
                            {
                                RenameRefNode(elemObj, field, fNode, rename);
                            }
                        }
                    }
                }
                else if (spec.NestedObjectChildFields.TryGetValue(propName, out var objFields) && node is JsonObject nestedObj)
                {
                    foreach (var field in objFields)
                    {
                        if (nestedObj.TryGetPropertyValue(field, out var fNode) && fNode is not null)
                        {
                            RenameRefNode(nestedObj, field, fNode, rename);
                        }
                    }
                }
                else
                {
                    RenameRefNode(comp, propName, node, rename);
                }
            }
        }
    }

    private static void RenameRefNode(
        JsonObject parent,
        string propertyName,
        JsonNode node,
        Dictionary<string, string> rename)
    {
        if (node is JsonValue sv && sv.TryGetValue<string>(out var strVal) && rename.TryGetValue(strVal, out var mapped))
        {
            parent[propertyName] = mapped;
        }
        else if (node is JsonArray arr)
        {
            for (var i = 0; i < arr.Count; i++)
            {
                if (arr[i] is JsonValue isv &&
                    isv.TryGetValue<string>(out var itemStr) &&
                    rename.TryGetValue(itemStr, out var itemMapped))
                {
                    arr[i] = itemMapped;
                }
                else if (arr[i] is JsonObject itemObj)
                {
                    RenameObjectRefFields(itemObj, rename);
                }
            }
        }
        else if (node is JsonObject obj)
        {
            RenameObjectRefFields(obj, rename);
        }
    }

    private static void RenameObjectRefFields(JsonObject obj, Dictionary<string, string> rename)
    {
        foreach (var key in new[] { ComponentRefSpec.ComponentIdKey, ComponentRefSpec.ChildKey })
        {
            if (obj[key] is JsonValue kv &&
                kv.TryGetValue<string>(out var oldVal) &&
                rename.TryGetValue(oldVal, out var mapped))
            {
                obj[key] = mapped;
            }
        }

        if (obj["explicitList"] is JsonArray expArr)
        {
            for (var i = 0; i < expArr.Count; i++)
            {
                if (expArr[i] is JsonValue ev &&
                    ev.TryGetValue<string>(out var oldVal) &&
                    rename.TryGetValue(oldVal, out var mapped))
                {
                    expArr[i] = mapped;
                }
            }
        }

        if (obj["template"] is JsonObject tmplObj &&
            tmplObj[ComponentRefSpec.ComponentIdKey] is JsonValue tv &&
            tv.TryGetValue<string>(out var oldTmpl) &&
            rename.TryGetValue(oldTmpl, out var mappedTmpl))
        {
            tmplObj[ComponentRefSpec.ComponentIdKey] = mappedTmpl;
        }
    }

    private static void CollectComponentIds(JsonObject? payload, List<string> target)
    {
        if (payload?["components"] is not JsonArray components)
        {
            return;
        }

        foreach (var item in components)
        {
            if (item is JsonObject obj &&
                obj["id"] is JsonValue val &&
                val.TryGetValue<string>(out var id))
            {
                target.Add(id);
            }
        }
    }

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex IdentifierRegex();

    [GeneratedRegex(@"^[A-Za-z_]")]
    private static partial Regex IdentifierStartRegex();

    [GeneratedRegex(@"\W")]
    private static partial Regex NonWordRegex();
}
