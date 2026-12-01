using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>updateDataModel</c> payload.</summary>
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

    public static UpdateDataModel FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModel>(json, options);
}
