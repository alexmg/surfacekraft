using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Inspects partial A2UI component lists against an <see cref="A2uiCatalog"/> to discover
/// referenced-but-unwritten child IDs and synthesize progressive placeholder frames.
/// </summary>
public static class A2uiPendingChildFrameBuilder
{
    /// <summary>
    /// Returns component IDs referenced as children by <paramref name="components"/> that have
    /// not been written yet, in discovery order.
    /// </summary>
    public static IReadOnlyList<string> GetPendingChildren(
        A2uiCatalog catalog,
        IReadOnlyList<JsonObject> components)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(components);

        var written = new HashSet<string>(StringComparer.Ordinal);
        foreach (var comp in components)
        {
            var id = comp["id"]?.GetValue<string>();
            if (!string.IsNullOrEmpty(id))
            {
                written.Add(id);
            }
        }

        var pending = new List<string>();
        var seenPending = new HashSet<string>(StringComparer.Ordinal);
        foreach (var comp in components)
        {
            var type = comp["component"]?.GetValue<string>();
            if (string.IsNullOrEmpty(type) || !catalog.ComponentRefMap.TryGetValue(type, out var spec))
            {
                continue;
            }

            foreach (var (refId, _) in spec.ExtractChildReferences(comp))
            {
                if (!written.Contains(refId) && seenPending.Add(refId))
                {
                    pending.Add(refId);
                }
            }
        }

        return pending;
    }

    /// <summary>
    /// Builds a progressive component frame containing all currently written <paramref name="components"/>
    /// followed by placeholders produced by <paramref name="placeholderFactory"/> for any pending child IDs.
    /// </summary>
    public static List<JsonObject> BuildFrame(
        A2uiCatalog catalog,
        IReadOnlyList<JsonObject> components,
        Func<string, JsonObject> placeholderFactory)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(components);
        ArgumentNullException.ThrowIfNull(placeholderFactory);

        var pendingIds = GetPendingChildren(catalog, components);
        var frame = new List<JsonObject>(components.Count + pendingIds.Count);
        frame.AddRange(components);

        foreach (var pendingId in pendingIds)
        {
            frame.Add(placeholderFactory(pendingId));
        }

        return frame;
    }
}
