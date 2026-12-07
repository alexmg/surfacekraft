using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>updateDataModel</c> payload.</summary>
public sealed class UpdateDataModel : BuilderBaseModel
{
    internal UpdateDataModel()
    {
        SurfaceId = string.Empty;
    }

    /// <summary>Initializes a new <see cref="UpdateDataModel"/> payload.</summary>
    /// <param name="surfaceId">The unique identifier for the UI surface this data model update applies to.</param>
    /// <param name="path">Optional JSON Pointer path within the data model (for example, <c>"/user/name"</c>); if omitted or <c>"/"</c>, targets the entire data model.</param>
    /// <param name="value">Optional JSON value to set at <paramref name="path"/>; if omitted, removes the key at <paramref name="path"/>.</param>
    public UpdateDataModel(string surfaceId, string? path = null, JsonNode? value = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        SurfaceId = surfaceId;
        Path = path;
        Value = value?.DeepClone();
    }

    /// <summary>The unique identifier for the UI surface this data model update applies to.</summary>
    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    /// <summary>Optional JSON Pointer path within the data model; if omitted or <c>"/"</c>, targets the root data model.</summary>
    [BuilderProperty("path", Order = 1)]
    public string? Path { get; set; }

    /// <summary>The JSON value to set at <see cref="Path"/>, or <see langword="null"/> to remove the key.</summary>
    [BuilderProperty("value", Order = 2)]
    public JsonNode? Value { get; set; }

    /// <summary>Deserializes and validates an <see cref="UpdateDataModel"/> payload from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="UpdateDataModel"/> instance.</returns>
    public static UpdateDataModel FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModel>(json, options);
}
