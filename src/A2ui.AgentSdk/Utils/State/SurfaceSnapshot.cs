using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.Utils;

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
