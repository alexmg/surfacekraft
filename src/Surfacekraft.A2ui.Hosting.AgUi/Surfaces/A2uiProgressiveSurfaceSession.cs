using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Microsoft.Agents.AI;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Manages progressive AG-UI surface streaming state (<c>ACTIVITY_SNAPSHOT</c>,
/// incremental <c>ACTIVITY_DELTA</c> patches, optional pending-child placeholders, node change diffing,
/// and final surface closing) for a single surface lifecycle.
/// </summary>
public sealed class A2uiProgressiveSurfaceSession
{
    private readonly A2uiCatalog _catalog;
    private readonly A2uiSurfaceEnvelopeOptions _envelope;
    private readonly Func<string, JsonObject>? _placeholderFactory;
    private readonly Dictionary<string, string> _sentSnapshots = new(StringComparer.Ordinal);

    /// <summary>Initializes a new <see cref="A2uiProgressiveSurfaceSession"/> for <paramref name="surfaceId"/>.</summary>
    public A2uiProgressiveSurfaceSession(
        string surfaceId,
        A2uiCatalog catalog,
        bool isUpdate = false,
        A2uiSurfaceEnvelopeOptions? envelope = null,
        Func<string, JsonObject>? placeholderFactory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        ArgumentNullException.ThrowIfNull(catalog);

        SurfaceId = surfaceId;
        _catalog = catalog;
        IsUpdate = isUpdate;
        _envelope = envelope ?? A2uiSurfaceEnvelopeOptions.Default;
        _placeholderFactory = placeholderFactory;
    }

    /// <summary>Gets the target A2UI surface identifier.</summary>
    public string SurfaceId { get; }

    /// <summary>Gets the catalog identifier associated with this session.</summary>
    public string CatalogId => _catalog.CatalogId;

    /// <summary>Gets a value indicating whether this session updates an existing surface in place.</summary>
    public bool IsUpdate { get; }

    /// <summary>Gets a value indicating whether <c>createSurface</c> has already been emitted in this session.</summary>
    public bool SurfaceCreated { get; private set; }

    /// <summary>Gets a value indicating whether at least one component batch has been emitted in this session.</summary>
    public bool Painted { get; private set; }

    /// <summary>
    /// Builds incremental AG-UI updates (creating the surface on first paint, optionally synthesizing
    /// placeholders for pending children, and upserting only changed nodes).
    /// </summary>
    public A2uiSurfaceStepResult BuildProgressiveUpdates(IReadOnlyList<JsonObject> parsedMessages)
    {
        ArgumentNullException.ThrowIfNull(parsedMessages);

        var (components, _) = A2uiSurfaceStateExtractor.ExtractSurfaceState(parsedMessages);
        if (components.Count == 0)
        {
            return new A2uiSurfaceStepResult([], FirstPaint: false, ComponentCount: 0);
        }

        var updates = new List<AgentResponseUpdate>();
        if (!SurfaceCreated)
        {
            SurfaceCreated = true;
            updates.Add(A2uiSurfaceEmitter.CreateSurface(SurfaceId, CatalogId, envelope: _envelope));
        }

        IReadOnlyList<JsonObject> frame = _placeholderFactory is not null
            ? A2uiPendingChildFrameBuilder.BuildFrame(_catalog, components, _placeholderFactory)
            : components;

        var firstPaint = false;
        var changed = FilterChangedNodes(frame);
        if (changed.Count > 0)
        {
            updates.Add(A2uiSurfaceEmitter.UpsertComponents(SurfaceId, changed, _envelope));
            if (!Painted)
            {
                Painted = true;
                firstPaint = true;
            }
        }

        return new A2uiSurfaceStepResult(updates, firstPaint, frame.Count);
    }

    /// <summary>
    /// Builds the final AG-UI updates to finalize the surface: creating or reopening the surface,
    /// applying data model updates, upserting remaining/final components, and closing the surface
    /// with <c>status: "ready"</c>.
    /// </summary>
    public A2uiSurfaceStepResult BuildFinalUpdates(
        IReadOnlyList<JsonObject> finalComponents,
        JsonObject finalData)
    {
        ArgumentNullException.ThrowIfNull(finalComponents);
        ArgumentNullException.ThrowIfNull(finalData);

        var updates = new List<AgentResponseUpdate>();
        if (!SurfaceCreated && !IsUpdate)
        {
            updates.Add(A2uiSurfaceEmitter.CreateSurface(SurfaceId, CatalogId, envelope: _envelope));
            SurfaceCreated = true;
        }
        else if (IsUpdate)
        {
            updates.Add(A2uiSurfaceEmitter.ReopenSurface(SurfaceId, _envelope));
        }

        if (finalData.Count > 0)
        {
            updates.Add(A2uiSurfaceEmitter.UpdateDataModel(SurfaceId, finalData, envelope: _envelope));
        }

        var firstPaint = false;
        if (finalComponents.Count > 0)
        {
            if (IsUpdate)
            {
                updates.Add(A2uiSurfaceEmitter.UpsertComponents(SurfaceId, finalComponents, _envelope));
            }
            else
            {
                var changed = FilterChangedNodes(finalComponents);
                if (changed.Count > 0)
                {
                    updates.Add(A2uiSurfaceEmitter.UpsertComponents(SurfaceId, changed, _envelope));
                }
            }

            if (!Painted)
            {
                Painted = true;
                firstPaint = true;
            }
        }

        updates.Add(A2uiSurfaceEmitter.CloseSurface(SurfaceId, _envelope));
        return new A2uiSurfaceStepResult(updates, firstPaint, finalComponents.Count);
    }

    /// <summary>
    /// Returns only those nodes whose serialized JSON differs from what was previously sent for the same ID.
    /// </summary>
    public List<JsonObject> FilterChangedNodes(IReadOnlyList<JsonObject> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        var changed = new List<JsonObject>();
        foreach (var node in nodes)
        {
            var id = node["id"]?.GetValue<string>();
            if (string.IsNullOrEmpty(id))
            {
                continue;
            }

            var serialized = node.ToJsonString();
            if (!_sentSnapshots.TryGetValue(id, out var previous) ||
                !string.Equals(previous, serialized, StringComparison.Ordinal))
            {
                _sentSnapshots[id] = serialized;
                changed.Add(node);
            }
        }

        return changed;
    }
}
