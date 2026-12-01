using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>updateComponents</c> payload.</summary>
public sealed class UpdateComponents : BuilderBaseModel
{
    internal UpdateComponents()
    {
        SurfaceId = string.Empty;
        Components = [];
    }

    public UpdateComponents(string surfaceId, IReadOnlyList<JsonObject> components)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        ArgumentNullException.ThrowIfNull(components);
        SurfaceId = surfaceId;
        Components = components.Select(c => (JsonObject)c.DeepClone()).ToList();
    }

    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    [BuilderProperty("components", Required = true, Order = 1)]
    public IReadOnlyList<JsonObject> Components { get; set; }

    public static UpdateComponents FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateComponents>(json, options);
}
