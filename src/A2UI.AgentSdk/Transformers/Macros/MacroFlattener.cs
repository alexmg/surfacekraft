using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.AgentSdk.Utils;

namespace A2UI.AgentSdk.Transformers.Macros;

/// <summary>Deterministic allocator generating scoped component IDs matching upstream <c>IdAllocator</c>.</summary>
public sealed class MacroIdAllocator
{
    private readonly string _scopePrefix;
    private readonly Dictionary<string, int> _counters = new(StringComparer.Ordinal);
    private readonly HashSet<string> _existingIds;

    public MacroIdAllocator(string scopePrefix = "c", IEnumerable<string>? existingIds = null)
    {
        _scopePrefix = scopePrefix;
        _existingIds = existingIds is not null
            ? new HashSet<string>(existingIds, StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
    }

    public string Allocate(string componentName, string? preferredId = null)
    {
        if (!string.IsNullOrEmpty(preferredId))
        {
            var preferredCandidate = $"{_scopePrefix}__{preferredId}";
            _existingIds.Add(preferredCandidate);
            return preferredCandidate;
        }

        var prefix = componentName.ToLowerInvariant();
        while (true)
        {
            _counters.TryGetValue(prefix, out var count);
            count++;
            _counters[prefix] = count;
            var candidate = $"{_scopePrefix}__{prefix}_{count}";
            if (_existingIds.Add(candidate))
            {
                return candidate;
            }
        }
    }
}

/// <summary>
/// Two-pass depth-first post-order flattener that converts a hierarchical <see cref="MacroNode"/>
/// subtree into a flat list of wire-format A2UI component <see cref="JsonObject"/>s.
/// </summary>
public static class MacroFlattener
{
    private sealed class ReferenceEqualityComparer<T> : IEqualityComparer<T> where T : class
    {
        public static readonly ReferenceEqualityComparer<T> Instance = new();
        public bool Equals(T? x, T? y) => ReferenceEquals(x, y);
        public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
    }

    private sealed class FlattenContext
    {
        public FlattenContext(string prefix, bool useV10, MacroIdAllocator? allocator = null, HashSet<string>? reserved = null)
        {
            Prefix = prefix;
            UseV10 = useV10;
            Allocator = allocator;
            Reserved = reserved ?? new HashSet<string>(StringComparer.Ordinal);
        }

        public string Prefix { get; }
        public bool UseV10 { get; }
        public MacroIdAllocator? Allocator { get; }
        public HashSet<string> Reserved { get; }
        public List<JsonObject> Components { get; } = [];
        public Dictionary<MacroNode, string> Assigned { get; } = new(ReferenceEqualityComparer<MacroNode>.Instance);
        public HashSet<MacroNode> Visited { get; } = new(ReferenceEqualityComparer<MacroNode>.Instance);

        public bool Scanning => Allocator is null;
    }

    public static List<JsonObject> Flatten(
        MacroNode root,
        string? rootId = null,
        bool useV10 = false)
    {
        ArgumentNullException.ThrowIfNull(root);

        if (root is MacroComponentRef)
        {
            return [];
        }

        var prefix = !string.IsNullOrEmpty(rootId)
            ? rootId
            : !string.IsNullOrEmpty(root.Id)
                ? root.Id
                : "root";

        // Pass 1: reserve author-supplied IDs so allocation cannot collide with one.
        var scan = new FlattenContext(prefix, useV10);
        ScanNode(root, scan);
        if (!string.IsNullOrEmpty(rootId))
        {
            scan.Reserved.Add(rootId);
        }

        // Pass 2: allocate and emit in depth-first post-order.
        var allocator = new MacroIdAllocator(prefix, scan.Reserved);
        var context = new FlattenContext(prefix, useV10, allocator, scan.Reserved);
        var resolvedRootId = !string.IsNullOrEmpty(rootId)
            ? rootId
            : !string.IsNullOrEmpty(root.Id)
                ? root.Id
                : allocator.Allocate(root.Component);
        context.Assigned[root] = resolvedRootId;

        var payload = DumpComponent(root, resolvedRootId, context);
        context.Components.Add(payload);
        return context.Components;
    }

    public static void CollectNodeVersions(object? value, HashSet<MacroVersionFamily> versions)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer<object>.Instance);
        CollectNodeVersionsCore(value, versions, seen);
    }

    private static void CollectNodeVersionsCore(
        object? value,
        HashSet<MacroVersionFamily> versions,
        HashSet<object> seen)
    {
        if (value is null or string or bool or int or long or double or float or decimal or JsonValue)
        {
            return;
        }

        if (value is MacroComponentRef)
        {
            return;
        }

        if (!value.GetType().IsValueType && !seen.Add(value))
        {
            return;
        }

        switch (value)
        {
            case MacroNode node:
                if (node.ProtocolFamily is { } nodeFamily)
                {
                    versions.Add(nodeFamily);
                }
                foreach (var prop in node.Properties.Values)
                {
                    CollectNodeVersionsCore(prop, versions, seen);
                }
                break;

            case MacroDynamicChildList dcl:
                if (dcl.ProtocolFamily is { } dclFamily)
                {
                    versions.Add(dclFamily);
                }
                CollectNodeVersionsCore(dcl.Template, versions, seen);
                break;

            case MacroDataBinding db:
                if (db.ProtocolFamily is { } dbFamily)
                {
                    versions.Add(dbFamily);
                }
                break;

            case MacroFunctionCall fc:
                if (fc.ProtocolFamily is { } fcFamily)
                {
                    versions.Add(fcFamily);
                }
                break;

            case MacroAction action:
                if (action.ProtocolFamily is { } actFamily)
                {
                    versions.Add(actFamily);
                }
                CollectNodeVersionsCore(action.Event, versions, seen);
                CollectNodeVersionsCore(action.FunctionCall, versions, seen);
                break;

            case MacroActionEvent evt:
                if (evt.ProtocolFamily is { } evtFamily)
                {
                    versions.Add(evtFamily);
                }
                break;

            case IDictionary dict:
                foreach (DictionaryEntry entry in dict)
                {
                    CollectNodeVersionsCore(entry.Value, versions, seen);
                }
                break;

            case IEnumerable seq:
                foreach (var item in seq)
                {
                    CollectNodeVersionsCore(item, versions, seen);
                }
                break;
        }
    }

    private static void ScanNode(MacroNode node, FlattenContext context)
    {
        if (node is MacroComponentRef)
        {
            return;
        }

        if (!context.Visited.Add(node))
        {
            return;
        }

        if (!string.IsNullOrEmpty(node.Id))
        {
            context.Reserved.Add(node.Id);
            context.Reserved.Add($"{context.Prefix}__{node.Id}");
        }

        foreach (var val in node.Properties.Values)
        {
            ScanValue(val, context);
        }
    }

    private static void ScanValue(object? value, FlattenContext context)
    {
        switch (value)
        {
            case null:
                return;
            case MacroComponentRef:
                return;
            case MacroNode child:
                ScanNode(child, context);
                return;
            case MacroDynamicChildList dcl:
                ScanNode(dcl.Template, context);
                return;
            case IDictionary dict:
                foreach (DictionaryEntry entry in dict)
                {
                    ScanValue(entry.Value, context);
                }
                return;
            case IEnumerable seq when value is not string and not JsonNode:
                foreach (var item in seq)
                {
                    ScanValue(item, context);
                }
                return;
        }
    }

    private static string EmitComponent(MacroNode node, FlattenContext context)
    {
        if (node is MacroComponentRef)
        {
            return node.Id ?? string.Empty;
        }

        if (context.Assigned.TryGetValue(node, out var existing))
        {
            return existing;
        }

        var allocated = context.Allocator!.Allocate(node.Component, node.Id);
        context.Assigned[node] = allocated;
        var payload = DumpComponent(node, allocated, context);
        context.Components.Add(payload);
        return allocated;
    }

    private static JsonObject DumpComponent(MacroNode node, string componentId, FlattenContext context)
    {
        var result = new JsonObject
        {
            ["component"] = node.Component,
            ["id"] = componentId,
        };

        if (!string.IsNullOrEmpty(node.CatalogId))
        {
            var cidKey = ComponentEnvelope.EnvelopeKey("catalogId", context.UseV10);
            result[cidKey] = node.CatalogId;
        }

        if (node.Accessibility is not null)
        {
            var a11yKey = ComponentEnvelope.EnvelopeKey("accessibility", context.UseV10);
            result[a11yKey] = node.Accessibility.DeepClone();
        }

        if (node.Checks is not null)
        {
            var checksKey = ComponentEnvelope.EnvelopeKey("checks", context.UseV10);
            result[checksKey] = node.Checks.DeepClone();
        }

        if (context.UseV10 && node.Metadata is not null)
        {
            var metaKey = ComponentEnvelope.EnvelopeKey("metadata", true);
            result[metaKey] = node.Metadata.DeepClone();
        }

        foreach (var (key, value) in node.Properties)
        {
            if (value is null || key is "component" or "id")
            {
                continue;
            }

            result[key] = SerializeValue(value, context);
        }

        return result;
    }

    private static JsonNode? SerializeValue(object? value, FlattenContext context)
    {
        switch (value)
        {
            case null:
                return null;

            case MacroComponentRef compRef:
                return JsonValue.Create(compRef.Id);

            case MacroNode child:
                return JsonValue.Create(EmitComponent(child, context));

            case MacroDynamicChildList dcl:
            {
                var templateId = dcl.Template is MacroComponentRef r
                    ? r.Id!
                    : EmitComponent(dcl.Template, context);
                return new JsonObject
                {
                    ["path"] = dcl.Path,
                    [context.UseV10 ? "componentId" : "template"] = templateId,
                };
            }

            case MacroDataBinding binding:
                return binding.ToJson(context.UseV10);

            case MacroFunctionCall fn:
                return fn.ToJson(context.UseV10);

            case MacroAction action:
                return action.ToJson(context.UseV10);

            case MacroActionEvent evt:
                return evt.ToJson();

            case JsonNode jsonNode:
                return jsonNode.DeepClone();

            case JsonElement jsonElement:
                return JsonNode.Parse(jsonElement.GetRawText());

            case string s:
                return JsonValue.Create(s);

            case bool b:
                return JsonValue.Create(b);

            case int i:
                return JsonValue.Create(i);

            case long l:
                return JsonValue.Create(l);

            case double d:
                return JsonValue.Create(d);

            case float f:
                return JsonValue.Create(f);

            case decimal dec:
                return JsonValue.Create(dec);

            case short sh:
                return JsonValue.Create(sh);

            case ushort ush:
                return JsonValue.Create(ush);

            case uint ui:
                return JsonValue.Create(ui);

            case ulong ul:
                return JsonValue.Create(ul);

            case byte by:
                return JsonValue.Create(by);

            case sbyte sby:
                return JsonValue.Create(sby);

            case Guid guid:
                return JsonValue.Create(guid);

            case DateTimeOffset dto:
                return JsonValue.Create(dto);

            case DateTime dt:
                return JsonValue.Create(dt);

            case Uri uri:
                return JsonValue.Create(uri.OriginalString);

            case Enum enumVal:
                return JsonValue.Create(enumVal.ToString());

            case IDictionary<string, object?> typedDict:
            {
                var obj = new JsonObject();
                foreach (var (k, v) in typedDict)
                {
                    obj[k] = SerializeValue(v, context);
                }
                return obj;
            }

            case IReadOnlyDictionary<string, object?> roDict:
            {
                var obj = new JsonObject();
                foreach (var (k, v) in roDict)
                {
                    obj[k] = SerializeValue(v, context);
                }
                return obj;
            }

            case IDictionary dict:
            {
                var obj = new JsonObject();
                foreach (DictionaryEntry entry in dict)
                {
                    var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty;
                    obj[key] = SerializeValue(entry.Value, context);
                }
                return obj;
            }

            case IEnumerable seq:
            {
                var arr = new JsonArray();
                foreach (var item in seq)
                {
                    arr.Add(SerializeValue(item, context));
                }
                return arr;
            }

            default:
                return SerializeArbitraryObjectFallback(value);
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "All MacroNode AST nodes, JsonNodes, primitives, dictionaries, and sequences are serialized without reflection above; this fallback is only reached if a caller supplies an untyped user POCO.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "All MacroNode AST nodes, JsonNodes, primitives, dictionaries, and sequences are serialized without dynamic code above; this fallback is only reached if a caller supplies an untyped user POCO.")]
    private static JsonNode? SerializeArbitraryObjectFallback(object value) =>
        JsonSerializer.SerializeToNode(value);
}
