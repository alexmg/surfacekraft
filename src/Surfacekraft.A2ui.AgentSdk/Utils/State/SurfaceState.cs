using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// Represents an active A2UI surface state including its catalogs, components, data model, theme, and metadata.
/// </summary>
public sealed class SurfaceState
{
    private readonly List<string> _componentOrder = [];
    private readonly Dictionary<string, ComponentModel> _components = new(StringComparer.Ordinal);
    private JsonObject? _metadata;
    private JsonObject _theme;

    /// <summary>Initializes a new <see cref="SurfaceState"/> with the specified catalogs and surface settings.</summary>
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

    /// <summary>Gets the unique surface identifier.</summary>
    public string Id { get; }
    /// <summary>Gets the default catalog associated with this surface, if any.</summary>
    public A2uiCatalog? DefaultCatalog { get; }
    /// <summary>Gets all catalogs available to components on this surface, keyed by catalog ID.</summary>
    public IReadOnlyDictionary<string, A2uiCatalog> AvailableCatalogs { get; }
    /// <summary>Gets the protocol version of this surface.</summary>
    public A2uiVersion ProtocolVersion { get; }
    /// <summary>Gets or sets the root component ID for this surface.</summary>
    public string RootId { get; set; }
    /// <summary>Gets or sets a value indicating whether the renderer should echo the surface data model on actions.</summary>
    public bool SendDataModel { get; set; }
    /// <summary>Gets the surface's JSON Pointer data model.</summary>
    public DataModel DataModel { get; }

    /// <summary>Gets or sets a deep-cloned copy of the surface theme JSON object.</summary>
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

    /// <summary>Gets or sets a deep-cloned copy of the surface metadata JSON object, or <c>null</c> if absent.</summary>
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

    /// <summary>Gets the dictionary of active components on this surface, keyed by component ID.</summary>
    public IReadOnlyDictionary<string, ComponentModel> Components => _components;

    /// <summary>Enumerates active components in insertion order.</summary>
    public IEnumerable<KeyValuePair<string, ComponentModel>> OrderedComponents =>
        _componentOrder
            .Where(_components.ContainsKey)
            .Select(k => new KeyValuePair<string, ComponentModel>(k, _components[k]));

    /// <summary>Gets the component with identifier <paramref name="id"/>, or <c>null</c> if not present.</summary>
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
