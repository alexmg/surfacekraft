using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>createSurface</c> payload.</summary>
public sealed class CreateSurface : BuilderBaseModel
{
    internal CreateSurface()
    {
        SurfaceId = string.Empty;
        CatalogId = string.Empty;
    }

    /// <summary>Initializes a new <see cref="CreateSurface"/> payload.</summary>
    /// <param name="surfaceId">The unique identifier for the UI surface to be rendered.</param>
    /// <param name="catalogId">The unique identifier of the component catalog used by the surface.</param>
    /// <param name="theme">Optional theme parameters for the surface (for example, <c>primaryColor</c>).</param>
    /// <param name="sendDataModel">If <see langword="true"/>, the client sends the full surface data model in the metadata of every A2A message sent to the server.</param>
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

    /// <summary>The unique identifier for the UI surface to be rendered.</summary>
    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    /// <summary>The unique identifier of the component catalog used by the surface.</summary>
    [BuilderProperty("catalogId", ValidationAliases = ["catalog_id"], Required = true, Order = 1)]
    public string CatalogId { get; set; }

    /// <summary>Optional theme parameters for the surface validating against the catalog's theme schema.</summary>
    [BuilderProperty("theme", Order = 2)]
    public JsonObject? Theme { get; set; }

    /// <summary>Whether the client should send the full surface data model in the metadata of outgoing A2A messages.</summary>
    [BuilderProperty("sendDataModel", ValidationAliases = ["send_data_model"], Order = 3)]
    public bool? SendDataModel { get; set; }

    /// <summary>Deserializes and validates a <see cref="CreateSurface"/> payload from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="CreateSurface"/> instance.</returns>
    public static CreateSurface FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurface>(json, options);
}
