using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.AgentSdk.InferenceFormats.Shared;
using A2UI.AgentSdk.Schema;

namespace A2uiPlayground.Sample;

public sealed record CSharpFormatResult(string Code, string SurfaceId, int ComponentCount);

/// <summary>
/// Formats A2UI v1.0 surface operations as idiomatic <c>A2UI.SourceGenerator</c> /
/// <c>PlaygroundCatalog</c> fluent C# builder code for the playground's C# code tab.
/// </summary>
public static class CSharpSurfaceFormatter
{
    private static readonly HashSet<string> EnvelopeKeys = new(StringComparer.Ordinal)
    {
        "id",
        "component",
        "catalogId",
        "@catalogId",
        "metadata",
        "@metadata",
        "accessibility",
        "@accessibility",
        "checks",
        "@checks",
    };

    private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
        "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this",
        "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while",
    };

    public static CSharpFormatResult Format(
        IReadOnlyList<JsonObject> operations,
        A2uiCatalog catalog,
        string catalogClassName = "PlaygroundCatalog",
        string catalogNamespace = "A2UI.Playground")
    {
        ArgumentNullException.ThrowIfNull(operations);
        ArgumentNullException.ThrowIfNull(catalog);

        var coalesced = SurfaceMessageCoalescer.CoalesceSurfaceMessages(
            operations,
            v1: true,
            defaultSurfaceCatalogId: catalog.CatalogId);

        var surfaceEntry = coalesced.LastOrDefault(e => e.Kind is "create" or "update" && (e.Components?.Count ?? 0) > 0)
            ?? coalesced.LastOrDefault(e => e.Kind is "create" or "update");

        if (surfaceEntry is null)
        {
            return new CSharpFormatResult(
                "// No surface components to format.",
                "surface",
                0);
        }

        var surfaceId = surfaceEntry.SurfaceId;
        var components = surfaceEntry.Components ?? [];
        var dataModel = surfaceEntry.Data is { Count: > 0 } dm ? dm : null;

        var byId = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var comp in components)
        {
            var id = comp["id"]?.GetValue<string>();
            if (!string.IsNullOrEmpty(id))
            {
                byId[id] = comp;
            }
        }

        var helper = new CatalogSchemaHelper(catalog, "1.0");
        var refCounts = CountChildReferences(components, helper);
        var rootComp = byId.ContainsKey("root") ? "root" : components.FirstOrDefault()?["id"]?.GetValue<string>();

        // Components referenced >1 time or not referenced by any parent become top-level variables.
        var varIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var comp in components)
        {
            var id = comp["id"]?.GetValue<string>();
            if (string.IsNullOrEmpty(id))
            {
                continue;
            }

            if (id == rootComp || !refCounts.TryGetValue(id, out var rc) || rc != 1)
            {
                varIds.Add(id);
            }
        }

        var varNames = AssignVariableNames(components, varIds);
        var orderedTopLevel = TopologicalOrder(components, varIds, helper, byId, rootComp);

        var sb = new StringBuilder();
        sb.AppendLine("using System.Text.Json.Nodes;");
        sb.AppendLine("using A2UI.AgentSdk.Builder.V10;");
        sb.AppendLine($"using {catalogNamespace};");
        sb.AppendLine();

        var activeRecursion = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in orderedTopLevel)
        {
            if (!byId.TryGetValue(id, out var comp))
            {
                continue;
            }

            var varName = varNames[id];
            var expr = FormatComponentExpression(
                comp,
                indentLevel: 0,
                inlineVarId: id,
                helper,
                catalogClassName,
                byId,
                varIds,
                varNames,
                activeRecursion);

            sb.AppendLine($"var {varName} = {expr};");
            sb.AppendLine();
        }

        if (dataModel is not null)
        {
            sb.Append("var dataModel = ");
            sb.Append(FormatJsonObject(dataModel, 0));
            sb.AppendLine(";");
            sb.AppendLine();
        }

        var rootVar = rootComp is not null && varNames.TryGetValue(rootComp, out var rv) ? rv : "root";
        if (components.Count > 0)
        {
            sb.Append($"var messages = {catalogClassName}.BuildSurfaceMessages(");
            sb.Append(QuoteString(surfaceId));
            sb.Append($", {rootVar}");
            if (dataModel is not null)
            {
                sb.Append(", dataModel: dataModel");
            }
            sb.AppendLine(");");
        }

        return new CSharpFormatResult(sb.ToString().TrimEnd(), surfaceId, byId.Count);
    }

    private static Dictionary<string, int> CountChildReferences(
        IReadOnlyList<JsonObject> components,
        CatalogSchemaHelper helper)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        void Increment(string? id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                counts[id] = counts.TryGetValue(id, out var c) ? c + 1 : 1;
            }
        }

        foreach (var comp in components)
        {
            var compName = comp["component"]?.GetValue<string>() ?? "";
            foreach (var (propName, propVal) in comp)
            {
                if (propVal is null || EnvelopeKeys.Contains(propName))
                {
                    continue;
                }

                var pType = helper.GetPropertyType(compName, propName);
                if (pType == "Child" && propVal is JsonValue jv && jv.TryGetValue<string>(out var childId))
                {
                    Increment(childId);
                }
                else if (pType == "ChildList" && propVal is JsonArray childArr)
                {
                    foreach (var item in childArr)
                    {
                        if (item is JsonValue cv && cv.TryGetValue<string>(out var itemId))
                        {
                            Increment(itemId);
                        }
                    }
                }
            }
        }

        return counts;
    }

    private static List<string> TopologicalOrder(
        IReadOnlyList<JsonObject> components,
        HashSet<string> varIds,
        CatalogSchemaHelper helper,
        Dictionary<string, JsonObject> byId,
        string? rootComp)
    {
        var order = new List<string>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var visiting = new HashSet<string>(StringComparer.Ordinal);

        void Visit(string id)
        {
            if (visited.Contains(id) || !visiting.Add(id))
            {
                return;
            }

            if (byId.TryGetValue(id, out var comp))
            {
                var compName = comp["component"]?.GetValue<string>() ?? "";
                foreach (var (propName, propVal) in comp)
                {
                    if (propVal is null || EnvelopeKeys.Contains(propName))
                    {
                        continue;
                    }

                    var pType = helper.GetPropertyType(compName, propName);
                    if (pType == "Child" && propVal is JsonValue jv && jv.TryGetValue<string>(out var cid) && byId.ContainsKey(cid))
                    {
                        Visit(cid);
                    }
                    else if (pType == "ChildList" && propVal is JsonArray arr)
                    {
                        foreach (var item in arr)
                        {
                            if (item is JsonValue cv && cv.TryGetValue<string>(out var itemId) && byId.ContainsKey(itemId))
                            {
                                Visit(itemId);
                            }
                        }
                    }
                }
            }

            visiting.Remove(id);
            if (visited.Add(id) && varIds.Contains(id))
            {
                order.Add(id);
            }
        }

        foreach (var comp in components)
        {
            var id = comp["id"]?.GetValue<string>();
            if (!string.IsNullOrEmpty(id) && id != rootComp && varIds.Contains(id))
            {
                Visit(id);
            }
        }

        if (!string.IsNullOrEmpty(rootComp) && varIds.Contains(rootComp))
        {
            Visit(rootComp);
        }

        return order;
    }

    private static Dictionary<string, string> AssignVariableNames(
        IReadOnlyList<JsonObject> components,
        HashSet<string> varIds)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal) { "dataModel", "messages" };
        var result = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var comp in components)
        {
            var id = comp["id"]?.GetValue<string>();
            if (string.IsNullOrEmpty(id) || !varIds.Contains(id))
            {
                continue;
            }

            var candidate = SanitizeIdentifier(id);
            var unique = candidate;
            var suffix = 2;
            while (!taken.Add(unique))
            {
                unique = $"{candidate}_{suffix++}";
            }

            result[id] = unique;
        }

        return result;
    }

    private static string FormatComponentExpression(
        JsonObject comp,
        int indentLevel,
        string? inlineVarId,
        CatalogSchemaHelper helper,
        string catalogClassName,
        Dictionary<string, JsonObject> byId,
        HashSet<string> varIds,
        Dictionary<string, string> varNames,
        HashSet<string> activeRecursion)
    {
        var compId = comp["id"]?.GetValue<string>() ?? "";
        var compName = comp["component"]?.GetValue<string>() ?? "Component";
        var methodName = SanitizeTypeIdentifier(compName);
        var props = helper.Components.ContainsKey(compName)
            ? helper.GetComponentProperties(compName)
            : [];

        IReadOnlySet<string> customEnvelope = helper.Components.ContainsKey(compName)
            ? helper.GetCustomEnvelopeProperties(compName)
            : new HashSet<string>(StringComparer.Ordinal);

        var orderedPropKeys = new List<string>();
        foreach (var p in props)
        {
            if (comp.ContainsKey(p) && comp[p] is not null && (!EnvelopeKeys.Contains(p) || customEnvelope.Contains(p)))
            {
                orderedPropKeys.Add(p);
            }
        }

        foreach (var (k, v) in comp)
        {
            if (v is not null && !EnvelopeKeys.Contains(k) && !orderedPropKeys.Contains(k, StringComparer.Ordinal))
            {
                orderedPropKeys.Add(k);
            }
        }

        // Check if this is a container with ONLY a ChildList property (so we can emit params overload cleanly).
        string? primaryChildListProp = null;
        if (orderedPropKeys.Count >= 1)
        {
            foreach (var k in orderedPropKeys)
            {
                if (helper.GetPropertyType(compName, k) == "ChildList" && comp[k] is JsonArray)
                {
                    primaryChildListProp = k;
                    break;
                }
            }
        }

        var canUseParamsOverload =
            primaryChildListProp is not null &&
            orderedPropKeys.Count == 1 &&
            comp[primaryChildListProp] is JsonArray paramsArr &&
            paramsArr.Count > 0;

        var indent = new string(' ', indentLevel * 4);
        var childIndent = new string(' ', (indentLevel + 1) * 4);

        var sb = new StringBuilder();
        sb.Append($"{catalogClassName}.{methodName}(");

        if (canUseParamsOverload)
        {
            var arr = (JsonArray)comp[primaryChildListProp!]!;
            sb.AppendLine();
            for (var i = 0; i < arr.Count; i++)
            {
                var expr = FormatChildRef(
                    arr[i],
                    indentLevel + 1,
                    helper,
                    catalogClassName,
                    byId,
                    varIds,
                    varNames,
                    activeRecursion);
                sb.Append(childIndent);
                sb.Append(expr);
                if (i < arr.Count - 1)
                {
                    sb.AppendLine(",");
                }
            }
            sb.Append(')');
        }
        else if (orderedPropKeys.Count == 0)
        {
            sb.Append(')');
        }
        else if (orderedPropKeys.Count == 1 && IsShortSingleArg(comp[orderedPropKeys[0]], helper.GetPropertyType(compName, orderedPropKeys[0])))
        {
            var propName = orderedPropKeys[0];
            var pType = helper.GetPropertyType(compName, propName);
            var formatted = FormatPropertyValue(
                comp[propName],
                pType,
                indentLevel,
                helper,
                catalogClassName,
                byId,
                varIds,
                varNames,
                activeRecursion);
            sb.Append($"{SafeParamName(propName)}: {formatted})");
        }
        else
        {
            sb.AppendLine();
            for (var i = 0; i < orderedPropKeys.Count; i++)
            {
                var propName = orderedPropKeys[i];
                var pType = helper.GetPropertyType(compName, propName);
                var formatted = FormatPropertyValue(
                    comp[propName],
                    pType,
                    indentLevel + 1,
                    helper,
                    catalogClassName,
                    byId,
                    varIds,
                    varNames,
                    activeRecursion);

                sb.Append(childIndent);
                sb.Append($"{SafeParamName(propName)}: {formatted}");
                if (i < orderedPropKeys.Count - 1)
                {
                    sb.AppendLine(",");
                }
            }
            sb.Append(')');
        }

        // Preserve explicit IDs for top-level variables (such as "root" or named slots).
        if (!string.IsNullOrEmpty(compId) &&
            (inlineVarId == "root" || varIds.Contains(compId) || !compId.StartsWith("c_", StringComparison.Ordinal)))
        {
            sb.AppendLine();
            sb.Append($"{indent}    .WithId({QuoteString(compId)})");
        }

        return sb.ToString();
    }

    private static string FormatPropertyValue(
        JsonNode? value,
        string? propType,
        int indentLevel,
        CatalogSchemaHelper helper,
        string catalogClassName,
        Dictionary<string, JsonObject> byId,
        HashSet<string> varIds,
        Dictionary<string, string> varNames,
        HashSet<string> activeRecursion)
    {
        if (value is null)
        {
            return "null";
        }

        if (propType == "Child")
        {
            return FormatChildRef(value, indentLevel, helper, catalogClassName, byId, varIds, varNames, activeRecursion);
        }

        if (propType == "ChildList" && value is JsonArray childArr)
        {
            if (childArr.Count == 0)
            {
                return "new ChildList([])";
            }

            var childIndent = new string(' ', (indentLevel + 1) * 4);
            var endIndent = new string(' ', indentLevel * 4);
            var sb = new StringBuilder();
            sb.AppendLine("new ChildList([");
            for (var i = 0; i < childArr.Count; i++)
            {
                var expr = FormatChildRef(
                    childArr[i],
                    indentLevel + 1,
                    helper,
                    catalogClassName,
                    byId,
                    varIds,
                    varNames,
                    activeRecursion);
                sb.Append(childIndent);
                sb.Append(expr);
                sb.AppendLine(i < childArr.Count - 1 ? "," : "");
            }
            sb.Append($"{endIndent}])");
            return sb.ToString();
        }

        if (value is JsonObject obj)
        {
            if (obj["@path"] is JsonValue pv && pv.TryGetValue<string>(out var pathStr))
            {
                return $"{catalogClassName}.Path({QuoteString(pathStr)})";
            }

            if (obj["@call"] is JsonValue cv && cv.TryGetValue<string>(out var callName))
            {
                return FormatFunctionCall(callName, obj["args"] as JsonObject, indentLevel, catalogClassName);
            }

            if (obj["event"] is JsonObject evObj &&
                evObj["name"] is JsonValue evNameVal &&
                evNameVal.TryGetValue<string>(out var evName))
            {
                return FormatEventAction(evName, evObj["context"] as JsonObject, indentLevel, catalogClassName);
            }

            return FormatJsonObject(obj, indentLevel);
        }

        if (value is JsonArray arr)
        {
            return FormatJsonArray(arr, indentLevel, catalogClassName);
        }

        return FormatPrimitive(value as JsonValue);
    }

    private static string FormatChildRef(
        JsonNode? childRefNode,
        int indentLevel,
        CatalogSchemaHelper helper,
        string catalogClassName,
        Dictionary<string, JsonObject> byId,
        HashSet<string> varIds,
        Dictionary<string, string> varNames,
        HashSet<string> activeRecursion)
    {
        if (childRefNode is JsonValue jv && jv.TryGetValue<string>(out var childId))
        {
            if (varIds.Contains(childId) && varNames.TryGetValue(childId, out var vn))
            {
                return vn;
            }

            if (byId.TryGetValue(childId, out var childComp) && activeRecursion.Add(childId))
            {
                try
                {
                    return FormatComponentExpression(
                        childComp,
                        indentLevel,
                        inlineVarId: null,
                        helper,
                        catalogClassName,
                        byId,
                        varIds,
                        varNames,
                        activeRecursion);
                }
                finally
                {
                    activeRecursion.Remove(childId);
                }
            }

            return $"{catalogClassName}.Ref({QuoteString(childId)})";
        }

        return FormatJsonValueOrNode(childRefNode, indentLevel, catalogClassName);
    }

    private static string FormatEventAction(
        string name,
        JsonObject? context,
        int indentLevel,
        string catalogClassName)
    {
        if (context is null || context.Count == 0)
        {
            return $"{catalogClassName}.Event({QuoteString(name)})";
        }

        var childIndent = new string(' ', (indentLevel + 1) * 4);
        var endIndent = new string(' ', indentLevel * 4);
        var sb = new StringBuilder();
        sb.AppendLine($"{catalogClassName}.Event({QuoteString(name)}, new Dictionary<string, DynamicValue>");
        sb.AppendLine($"{endIndent}{{");
        foreach (var (k, v) in context)
        {
            sb.AppendLine($"{childIndent}[{QuoteString(k)}] = {FormatDynamicValue(v, indentLevel + 1, catalogClassName)},");
        }
        sb.Append($"{endIndent}}})");
        return sb.ToString();
    }

    private static string FormatFunctionCall(
        string callName,
        JsonObject? args,
        int indentLevel,
        string catalogClassName)
    {
        if (args is null || args.Count == 0)
        {
            return $"{catalogClassName}.Call({QuoteString(callName)})";
        }

        var childIndent = new string(' ', (indentLevel + 1) * 4);
        var endIndent = new string(' ', indentLevel * 4);
        var sb = new StringBuilder();
        sb.AppendLine($"{catalogClassName}.Call({QuoteString(callName)}, new Dictionary<string, object?>");
        sb.AppendLine($"{endIndent}{{");
        foreach (var (k, v) in args)
        {
            sb.AppendLine($"{childIndent}[{QuoteString(k)}] = {FormatDynamicValue(v, indentLevel + 1, catalogClassName)},");
        }
        sb.Append($"{endIndent}}})");
        return sb.ToString();
    }

    private static string FormatDynamicValue(JsonNode? node, int indentLevel, string catalogClassName)
    {
        if (node is JsonObject obj)
        {
            if (obj["@path"] is JsonValue pv && pv.TryGetValue<string>(out var pathStr))
            {
                return $"{catalogClassName}.Path({QuoteString(pathStr)})";
            }

            if (obj["@call"] is JsonValue cv && cv.TryGetValue<string>(out var callName))
            {
                return FormatFunctionCall(callName, obj["args"] as JsonObject, indentLevel, catalogClassName);
            }

            return FormatJsonObject(obj, indentLevel);
        }

        if (node is JsonArray arr)
        {
            return FormatJsonArray(arr, indentLevel, catalogClassName);
        }

        return FormatPrimitive(node as JsonValue);
    }

    private static string FormatJsonArray(JsonArray arr, int indentLevel, string catalogClassName)
    {
        if (arr.Count == 0)
        {
            return "[]";
        }

        var items = arr.Select(item => FormatDynamicValue(item, indentLevel + 1, catalogClassName)).ToList();
        if (items.All(x => !x.Contains('\n')) && items.Sum(x => x.Length) <= 60)
        {
            return $"[{string.Join(", ", items)}]";
        }

        var childIndent = new string(' ', (indentLevel + 1) * 4);
        var endIndent = new string(' ', indentLevel * 4);
        var sb = new StringBuilder();
        sb.AppendLine("[");
        foreach (var item in items)
        {
            sb.AppendLine($"{childIndent}{item},");
        }
        sb.Append($"{endIndent}]");
        return sb.ToString();
    }

    private static string FormatJsonObject(JsonObject obj, int indentLevel)
    {
        if (obj.Count == 0)
        {
            return "new JsonObject()";
        }

        var childIndent = new string(' ', (indentLevel + 1) * 4);
        var endIndent = new string(' ', indentLevel * 4);
        var sb = new StringBuilder();
        sb.AppendLine("new JsonObject");
        sb.AppendLine($"{endIndent}{{");
        foreach (var (k, v) in obj)
        {
            sb.AppendLine($"{childIndent}[{QuoteString(k)}] = {FormatJsonNode(v, indentLevel + 1)},");
        }
        sb.Append($"{endIndent}}}");
        return sb.ToString();
    }

    private static string FormatJsonNode(JsonNode? node, int indentLevel) =>
        node switch
        {
            null => "null",
            JsonObject obj => FormatJsonObject(obj, indentLevel),
            JsonArray arr => $"new JsonArray({string.Join(", ", arr.Select(x => FormatJsonNode(x, indentLevel + 1)))})",
            JsonValue val => FormatPrimitive(val),
            _ => "null",
        };

    private static string FormatJsonValueOrNode(JsonNode? node, int indentLevel, string catalogClassName) =>
        node is JsonValue val ? FormatPrimitive(val) : FormatDynamicValue(node, indentLevel, catalogClassName);

    private static bool IsShortSingleArg(JsonNode? node, string? propType) =>
        propType is not ("Child" or "ChildList") &&
        node is JsonValue;

    private static string FormatPrimitive(JsonValue? val)
    {
        if (val is null)
        {
            return "null";
        }

        return val.GetValueKind() switch
        {
            JsonValueKind.String => QuoteString(val.GetValue<string>()),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null => "null",
            JsonValueKind.Number => val.TryGetValue<long>(out var l)
                ? l.ToString(CultureInfo.InvariantCulture)
                : val.TryGetValue<double>(out var d)
                    ? d.ToString(CultureInfo.InvariantCulture)
                    : val.ToJsonString(),
            _ => val.ToJsonString(),
        };
    }

    private static string QuoteString(string value)
    {
        var sb = new StringBuilder(value.Length + 2);
        sb.Append('"');
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\r': sb.Append("\\r"); break;
                case '\n': sb.Append("\\n"); break;
                case '\t': sb.Append("\\t"); break;
                default: sb.Append(ch); break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    private static string SanitizeIdentifier(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "node";
        }

        var sb = new StringBuilder(raw.Length);
        foreach (var ch in raw)
        {
            sb.Append(char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_');
        }

        var id = sb.ToString();
        if (!char.IsLetter(id[0]) && id[0] != '_')
        {
            id = $"_{id}";
        }

        return CSharpKeywords.Contains(id) ? $"@{id}" : id;
    }

    private static string SanitizeTypeIdentifier(string raw)
    {
        var sb = new StringBuilder(raw.Length);
        var upperNext = true;
        foreach (var ch in raw)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(upperNext ? char.ToUpperInvariant(ch) : ch);
                upperNext = false;
            }
            else
            {
                upperNext = true;
            }
        }

        return sb.Length > 0 ? sb.ToString() : "Component";
    }

    private static string SafeParamName(string name)
    {
        var clean = SanitizeIdentifier(name);
        return clean;
    }
}
