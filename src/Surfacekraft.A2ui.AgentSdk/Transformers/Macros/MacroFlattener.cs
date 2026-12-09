using System.Collections;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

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

    /// <summary>Flattens a hierarchical <see cref="MacroNode"/> subtree into wire-format A2UI component objects.</summary>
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

    /// <summary>Collects all explicit protocol version families referenced anywhere inside <paramref name="value"/>.</summary>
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

            default:
                return JsonValueSerializer.SerializeCommon(value, item => SerializeValue(item, context));
        }
    }
}
