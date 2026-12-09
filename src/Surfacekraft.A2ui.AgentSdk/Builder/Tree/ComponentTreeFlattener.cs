using System.Collections;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Converts hierarchical <see cref="ComponentBuilderNode"/> trees into the flat A2UI wire
/// component list using two-pass ID reservation and depth-first post-order emission
/// (matches upstream <c>a2ui.builder.core.flattener.flatten_component_tree</c>).
/// </summary>
public static class ComponentTreeFlattener
{
    /// <summary>Flattens a single builder subtree into depth-first post-order A2UI component objects.</summary>
    public static List<JsonObject> Flatten(ComponentBuilderNode root, string? rootId = null)
    {
        ArgumentNullException.ThrowIfNull(root);

        if (root is ComponentRef)
        {
            return [];
        }

        var prefix = !string.IsNullOrEmpty(rootId)
            ? rootId
            : !string.IsNullOrEmpty(root.Id)
                ? root.Id
                : "root";

        // Pass 1: reserve author-supplied IDs so allocation cannot collide with one.
        var scan = new FlattenContext(prefix);
        EmitComponent(root, scan);
        if (!string.IsNullOrEmpty(rootId))
        {
            scan.Reserved.Add(rootId);
        }

        // Pass 2: allocate and emit in depth-first post-order.
        var allocator = new IdAllocator(prefix, scan.Reserved);
        var context = new FlattenContext(prefix, allocator, scan.Reserved);
        var resolvedRootId = !string.IsNullOrEmpty(rootId)
            ? rootId
            : !string.IsNullOrEmpty(root.Id)
                ? root.Id
                : allocator.Allocate(root.Component);
        context.Assigned[root] = resolvedRootId;

        // DumpComponent emits root's descendants first so root lands last.
        var payload = DumpComponent(root, resolvedRootId, context);
        context.Components.Add(payload);
        return context.Components;
    }

    /// <summary>
    /// Flattens a sequence of independent root component trees, each in its own scope.
    /// When <paramref name="rootId"/> is provided, each root uses <c>{rootId}_{index}</c>.
    /// </summary>
    public static List<JsonObject> Flatten(IEnumerable<ComponentBuilderNode> roots, string? rootId = null)
    {
        ArgumentNullException.ThrowIfNull(roots);

        var components = new List<JsonObject>();
        var index = 0;
        foreach (var item in roots)
        {
            var itemRootId = !string.IsNullOrEmpty(rootId) ? $"{rootId}_{index}" : null;
            components.AddRange(Flatten(item, rootId: itemRootId));
            index++;
        }

        return components;
    }

    internal static JsonObject DumpComponent(
        ComponentBuilderNode node,
        string componentId,
        FlattenContext context)
    {
        var payload = node.SerializeToJson(context);
        var componentName = payload["component"]?.GetValue<string>() ?? node.Component;

        var ordered = new JsonObject
        {
            ["component"] = componentName,
            ["id"] = componentId,
        };

        foreach (var (key, value) in payload)
        {
            if (key is "component" or "id")
            {
                continue;
            }

            ordered[key] = value?.DeepClone();
        }

        return ordered;
    }

    internal static string EmitComponent(ComponentBuilderNode node, FlattenContext context)
    {
        if (node is ComponentRef)
        {
            return node.Id ?? string.Empty;
        }

        if (context.Scanning)
        {
            if (!context.Visited.Add(node))
            {
                return node.Id ?? string.Empty;
            }

            if (!string.IsNullOrEmpty(node.Id))
            {
                context.Reserved.Add(node.Id);
                context.Reserved.Add($"{context.Prefix}__{node.Id}");
            }

            node.ScanChildSlots(context);
            return node.Id ?? string.Empty;
        }

        if (context.Assigned.TryGetValue(node, out var existing))
        {
            return existing;
        }

        var allocated = context.Allocator!.Allocate(node.Component, preferredId: node.Id);
        context.Assigned[node] = allocated;
        context.Components.Add(DumpComponent(node, allocated, context));
        return allocated;
    }

    internal static void ScanValue(object? value, FlattenContext context)
    {
        switch (value)
        {
            case null:
                return;
            case ComponentRef:
                return;
            case ComponentBuilderNode child:
                EmitComponent(child, context);
                return;
            case IBuilderValue builderValue:
                builderValue.ScanChildSlots(context);
                return;
            case BuilderBaseModel model:
                model.ScanChildSlots(context);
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

    internal static JsonNode? SerializeValue(object? value, FlattenContext? context)
    {
        switch (value)
        {
            case null:
                return null;

            case ComponentRef compRef:
                return context is null
                    ? compRef.SerializeToJson(null)
                    : JsonValue.Create(compRef.Id ?? string.Empty);

            case ComponentBuilderNode child:
                return context is null
                    ? child.SerializeToJson(null)
                    : JsonValue.Create(EmitComponent(child, context));

            case IBuilderValue builderValue:
                return builderValue.ToJsonNode(context);

            case IOpenEnum openEnum:
                return JsonValue.Create(openEnum.Value);

            case BuilderBaseModel model:
                return model.SerializeToJson(context);

            default:
                return JsonValueSerializer.SerializeCommon(value, item => SerializeValue(item, context));
        }
    }
}
