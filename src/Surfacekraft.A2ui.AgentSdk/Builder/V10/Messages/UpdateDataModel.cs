using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>updateDataModel</c> payload.</summary>
public sealed class UpdateDataModel : BuilderBaseModel
{
    internal UpdateDataModel()
    {
        SurfaceId = string.Empty;
    }

    /// <summary>Initializes a new <see cref="UpdateDataModel"/> payload.</summary>
    /// <param name="surfaceId">Unique identifier of the existing surface whose data model is updated.</param>
    /// <param name="path">Optional JSON Pointer path within the data model (for example, <c>"/user/name"</c>); omitted or <c>"/"</c> targets the root.</param>
    /// <param name="value">The value to set at <paramref name="path"/>, or <see langword="null"/> to delete the key/value.</param>
    public UpdateDataModel(string surfaceId, string? path = null, JsonNode? value = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        SurfaceId = surfaceId;
        Path = path;
        Value = value?.DeepClone();
    }

    /// <summary>Unique identifier of the UI surface whose data model is updated.</summary>
    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    /// <summary>Optional JSON Pointer path within the data model; when omitted or <c>"/"</c>, refers to the entire data model.</summary>
    [BuilderProperty("path", Order = 1)]
    public string? Path { get; set; }

    /// <summary>Data value to write at <see cref="Path"/>, or <see langword="null"/> to delete the target key/value.</summary>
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

    /// <summary>Deserializes and validates an <see cref="UpdateDataModel"/> payload from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="UpdateDataModel"/> instance.</returns>
    public static UpdateDataModel FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModel>(json, options);
}
