using System.Text.Json.Nodes;

namespace A2UI.Hosting.AGUI;

/// <summary>
/// Reduced snapshot of a surface's components (in insertion order) and data model extracted from
/// a sequence of A2UI operations.
/// </summary>
public sealed record A2uiSurfaceState(List<JsonObject> Components, JsonObject DataModel);

/// <summary>
/// Reduces a sequence of A2UI surface operations (<c>createSurface</c>, <c>updateComponents</c>,
/// <c>updateDataModel</c>, <c>deleteSurface</c>) into an ordered component list and data model.
/// </summary>
public static class A2uiSurfaceStateExtractor
{
    public static A2uiSurfaceState ExtractSurfaceState(IEnumerable<JsonObject> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var byId = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        var order = new List<string>();
        var data = new JsonObject();

        void AddComponents(JsonNode? listNode)
        {
            if (listNode is not JsonArray arr)
            {
                return;
            }

            foreach (var item in arr)
            {
                if (item is not JsonObject comp)
                {
                    continue;
                }

                var id = comp["id"]?.GetValue<string>();
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }

                if (!byId.ContainsKey(id))
                {
                    order.Add(id);
                }

                byId[id] = (JsonObject)comp.DeepClone();
            }
        }

        foreach (var msg in messages)
        {
            if (msg["deleteSurface"] is JsonObject)
            {
                byId.Clear();
                order.Clear();
                data = new JsonObject();
                continue;
            }

            if (msg["createSurface"] is JsonObject create)
            {
                byId.Clear();
                order.Clear();
                AddComponents(create["components"]);
                data = create["dataModel"] is JsonObject dm
                    ? (JsonObject)dm.DeepClone()
                    : new JsonObject();
            }

            if (msg["updateComponents"] is JsonObject updateComps)
            {
                AddComponents(updateComps["components"]);
            }

            if (msg["updateDataModel"] is JsonObject updateData)
            {
                ApplyDataModelUpdate(data, updateData["path"]?.GetValue<string>() ?? "/", updateData["value"]);
            }
        }

        var ordered = order
            .Where(byId.ContainsKey)
            .Select(id => (JsonObject)byId[id].DeepClone())
            .ToList();

        return new A2uiSurfaceState(ordered, data);
    }

    internal static void ApplyDataModelUpdate(JsonObject root, string path, JsonNode? value)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal))
            .ToList();

        if (segments.Count == 0)
        {
            if (value is JsonObject obj)
            {
                foreach (var kv in obj)
                {
                    root[kv.Key] = kv.Value?.DeepClone();
                }
            }

            return;
        }

        var cursor = root;
        for (var i = 0; i < segments.Count - 1; i++)
        {
            var seg = segments[i];
            if (cursor[seg] is not JsonObject next)
            {
                next = new JsonObject();
                cursor[seg] = next;
            }

            cursor = next;
        }

        cursor[segments[^1]] = value?.DeepClone();
    }
}
