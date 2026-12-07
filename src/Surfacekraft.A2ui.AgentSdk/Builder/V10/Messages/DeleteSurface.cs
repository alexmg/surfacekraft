using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>deleteSurface</c> payload.</summary>
public sealed class DeleteSurface : BuilderBaseModel
{
    internal DeleteSurface()
    {
        SurfaceId = string.Empty;
    }

    /// <summary>Initializes a new <see cref="DeleteSurface"/> payload.</summary>
    /// <param name="surfaceId">Unique identifier of the UI surface to delete.</param>
    public DeleteSurface(string surfaceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        SurfaceId = surfaceId;
    }

    /// <summary>Unique identifier of the UI surface to delete.</summary>
    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    /// <summary>Deserializes and validates a <see cref="DeleteSurface"/> payload from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DeleteSurface"/> instance.</returns>
    public static DeleteSurface FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DeleteSurface>(json, options);
}
