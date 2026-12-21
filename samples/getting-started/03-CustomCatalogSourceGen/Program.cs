using System.Text.Json;
using System.Text.Json.Nodes;
using CustomCatalogSourceGen.Generated;
using Surfacekraft.A2ui.AgentSdk.Schema;

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };

// 1. Build a strongly-typed surface tree using the SourceGenerator-emitted StatusCatalog.
var root = StatusCatalog.StatusBanner(
    title: StatusCatalog.Path("/summary/title"),
    status: StatusBannerStatus.Degraded,
    rows:
    [
        StatusCatalog.ServiceRow("API Gateway", ServiceRowStatus.Operational, latency: "42 ms"),
        StatusCatalog.ServiceRow("Search Index", ServiceRowStatus.Degraded, latency: "410 ms"),
        StatusCatalog.ServiceRow("Billing Worker", ServiceRowStatus.Operational, latency: "19 ms"),
    ])
    .WithId("root");

var dataModel = new JsonObject
{
    ["summary"] = new JsonObject
    {
        ["title"] = "Production Status — Minor Degradation",
    },
};

// 2. Emit ready-to-send v1.0 A2UI wire messages.
IReadOnlyList<JsonObject> messages = StatusCatalog.BuildSurfaceMessages(
    surfaceId: "service-status",
    root: root,
    dataModel: dataModel);

// 3. Validate the generated messages against the same catalog JSON schema at runtime.
var catalogPath = Path.Combine(AppContext.BaseDirectory, "Catalogs", "status-catalog.json");
var catalog = CatalogConfig.FromPath(catalogPath, protocolVersion: "1.0").Catalog;
var payload = new JsonArray(messages.Select(m => (JsonNode?)m.DeepClone()).ToArray());
catalog.Validator.Validate(payload);

Console.WriteLine($"Generated and validated {messages.Count} message(s) for '{catalog.CatalogId}':");
Console.WriteLine(payload.ToJsonString(jsonOptions));
