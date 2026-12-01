using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>createSurface</c> payload.</summary>
public sealed class CreateSurface : BuilderBaseModel
{
    internal CreateSurface()
    {
        SurfaceId = string.Empty;
        CatalogId = string.Empty;
    }

    public CreateSurface(
        string surfaceId,
        string catalogId,
        JsonObject? theme = null,
        bool? sendDataModel = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);
        SurfaceId = surfaceId;
        CatalogId = catalogId;
        Theme = theme is not null ? (JsonObject)theme.DeepClone() : null;
        SendDataModel = sendDataModel;
    }

    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    [BuilderProperty("catalogId", ValidationAliases = ["catalog_id"], Required = true, Order = 1)]
    public string CatalogId { get; set; }

    [BuilderProperty("theme", Order = 2)]
    public JsonObject? Theme { get; set; }

    [BuilderProperty("sendDataModel", ValidationAliases = ["send_data_model"], Order = 3)]
    public bool? SendDataModel { get; set; }

    public static CreateSurface FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurface>(json, options);
}
