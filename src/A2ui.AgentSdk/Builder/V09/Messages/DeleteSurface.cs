using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>deleteSurface</c> payload.</summary>
public sealed class DeleteSurface : BuilderBaseModel
{
    internal DeleteSurface()
    {
        SurfaceId = string.Empty;
    }

    public DeleteSurface(string surfaceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        SurfaceId = surfaceId;
    }

    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    public static DeleteSurface FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DeleteSurface>(json, options);
}
