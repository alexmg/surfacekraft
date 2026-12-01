using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>createSurface</c> payload.</summary>
public sealed class CreateSurface : BuilderBaseModel
{
    internal CreateSurface()
    {
        SurfaceId = string.Empty;
    }

    public CreateSurface(
        string surfaceId,
        string? catalogId = null,
        bool? sendDataModel = null,
        IReadOnlyList<JsonObject>? components = null,
        JsonObject? dataModel = null,
        CreateSurfaceMetadata? metadata = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        SurfaceId = surfaceId;
        CatalogId = catalogId;
        SendDataModel = sendDataModel;
        Components = components?.Select(c => (JsonObject)c.DeepClone()).ToList();
        DataModel = dataModel is not null ? (JsonObject)dataModel.DeepClone() : null;
        Metadata = metadata;
    }

    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    [BuilderProperty("catalogId", ValidationAliases = ["catalog_id"], Order = 1)]
    public string? CatalogId { get; set; }

    [BuilderProperty("sendDataModel", ValidationAliases = ["send_data_model"], Order = 2)]
    public bool? SendDataModel { get; set; }

    [BuilderProperty("components", Order = 3)]
    public IReadOnlyList<JsonObject>? Components { get; set; }

    [BuilderProperty("dataModel", ValidationAliases = ["data_model"], Order = 4)]
    public JsonObject? DataModel { get; set; }

    [BuilderProperty("metadata", Order = 5)]
    public CreateSurfaceMetadata? Metadata { get; set; }

    public CreateSurface CloneWithMetadata(CreateSurfaceMetadata? metadata) =>
        new(
            SurfaceId,
            CatalogId,
            SendDataModel,
            Components,
            DataModel,
            metadata is not null ? new CreateSurfaceMetadata(metadata.Extensions) : null);

    public static CreateSurface FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurface>(json, options);
}
