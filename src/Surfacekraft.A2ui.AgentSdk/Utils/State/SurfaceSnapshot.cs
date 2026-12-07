using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>Immutable point-in-time snapshot of a single <see cref="SurfaceState"/>.</summary>
/// <param name="Id">Surface identifier.</param>
/// <param name="DefaultCatalog">Default catalog bound to the surface, if any.</param>
/// <param name="AvailableCatalogs">All catalogs available to components on the surface.</param>
/// <param name="ProtocolVersion">Protocol version targeted by the surface.</param>
/// <param name="RootId">Root component identifier.</param>
/// <param name="SendDataModel">Whether the renderer should include surface data models in client-to-agent actions.</param>
/// <param name="Theme">Cloned surface theme object.</param>
/// <param name="Metadata">Cloned optional surface metadata.</param>
/// <param name="Data">Cloned surface data model JSON object.</param>
/// <param name="Components">Ordered list of captured component records.</param>
public sealed record SurfaceSnapshot(
    string Id,
    A2uiCatalog? DefaultCatalog,
    IReadOnlyDictionary<string, A2uiCatalog> AvailableCatalogs,
    A2uiVersion ProtocolVersion,
    string RootId,
    bool SendDataModel,
    JsonObject Theme,
    JsonObject? Metadata,
    JsonObject Data,
    IReadOnlyList<(string Id, string Type, A2uiCatalog Catalog, JsonObject Props, JsonObject? Meta)> Components);
