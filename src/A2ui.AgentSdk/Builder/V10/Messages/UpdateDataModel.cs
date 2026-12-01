using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>updateDataModel</c> payload.</summary>
public sealed class UpdateDataModel : BuilderBaseModel
{
    internal UpdateDataModel()
    {
        SurfaceId = string.Empty;
    }

    public UpdateDataModel(string surfaceId, string? path = null, JsonNode? value = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        SurfaceId = surfaceId;
        Path = path;
        Value = value?.DeepClone();
    }

    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    [BuilderProperty("path", Order = 1)]
    public string? Path { get; set; }

    [BuilderProperty("value", Order = 2)]
    public JsonNode? Value { get; set; }

    internal override JsonObject SerializeToJson(FlattenContext? context)
    {
        var obj = new JsonObject
        {
            ["surfaceId"] = SurfaceId,
        };
        if (Path is not null)
        {
            obj["path"] = Path;
        }
        // In v1.0, value is required (explicit null signals key deletion).
        obj["value"] = Value?.DeepClone();
        return obj;
    }

    public static UpdateDataModel FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModel>(json, options);
}
