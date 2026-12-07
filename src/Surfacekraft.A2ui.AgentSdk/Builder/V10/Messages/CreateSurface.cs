using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>createSurface</c> payload.</summary>
public sealed class CreateSurface : BuilderBaseModel
{
    internal CreateSurface()
    {
        SurfaceId = string.Empty;
    }

    /// <summary>Initializes a new <see cref="CreateSurface"/> payload.</summary>
    /// <param name="surfaceId">Unique identifier for the UI surface (globally unique for the renderer's lifetime).</param>
    /// <param name="catalogId">Optional default catalog ID for components and functions on this surface.</param>
    /// <param name="sendDataModel">Optional flag indicating whether the renderer includes the full data model in A2A metadata.</param>
    /// <param name="components">Optional initial list of flattened wire-format component objects.</param>
    /// <param name="dataModel">Optional initial root data model object for the surface.</param>
    /// <param name="metadata">Optional surface-level metadata containing UAX #31 extensions.</param>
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

    /// <summary>Unique identifier for the UI surface to be rendered.</summary>
    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    /// <summary>Optional default catalog identifier for components and function calls on this surface.</summary>
    [BuilderProperty("catalogId", ValidationAliases = ["catalog_id"], Order = 1)]
    public string? CatalogId { get; set; }

    /// <summary>When <see langword="true"/>, instructs the renderer to include the surface's full data model in outbound A2A message metadata.</summary>
    [BuilderProperty("sendDataModel", ValidationAliases = ["send_data_model"], Order = 2)]
    public bool? SendDataModel { get; set; }

    /// <summary>Optional initial list of flattened wire-format component objects for the surface.</summary>
    [BuilderProperty("components", Order = 3)]
    public IReadOnlyList<JsonObject>? Components { get; set; }

    /// <summary>Optional initial root data model object for the surface.</summary>
    [BuilderProperty("dataModel", ValidationAliases = ["data_model"], Order = 4)]
    public JsonObject? DataModel { get; set; }

    /// <summary>Optional surface-level metadata envelope.</summary>
    [BuilderProperty("metadata", Order = 5)]
    public CreateSurfaceMetadata? Metadata { get; set; }

    /// <summary>Returns a copy of this payload with its <see cref="Metadata"/> replaced by a cloned copy of <paramref name="metadata"/>.</summary>
    /// <param name="metadata">The replacement metadata, or <see langword="null"/> to clear metadata.</param>
    /// <returns>A new <see cref="CreateSurface"/> instance with cloned components, data model, and metadata.</returns>
    public CreateSurface CloneWithMetadata(CreateSurfaceMetadata? metadata) =>
        new(
            SurfaceId,
            CatalogId,
            SendDataModel,
            Components,
            DataModel,
            metadata is not null ? new CreateSurfaceMetadata(metadata.Extensions) : null);

    /// <summary>Deserializes and validates a <see cref="CreateSurface"/> payload from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="CreateSurface"/> instance.</returns>
    public static CreateSurface FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurface>(json, options);
}
