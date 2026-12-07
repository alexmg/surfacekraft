using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>deleteSurface</c> payload.</summary>
public sealed class DeleteSurface : BuilderBaseModel
{
    internal DeleteSurface()
    {
        SurfaceId = string.Empty;
    }

    /// <summary>Initializes a new <see cref="DeleteSurface"/> payload.</summary>
    /// <param name="surfaceId">The unique identifier for the UI surface to be deleted.</param>
    public DeleteSurface(string surfaceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        SurfaceId = surfaceId;
    }

    /// <summary>The unique identifier for the UI surface to be deleted.</summary>
    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    /// <summary>Deserializes and validates a <see cref="DeleteSurface"/> payload from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DeleteSurface"/> instance.</returns>
    public static DeleteSurface FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DeleteSurface>(json, options);
}
