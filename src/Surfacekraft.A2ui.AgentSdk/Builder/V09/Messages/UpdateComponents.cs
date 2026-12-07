using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>updateComponents</c> payload.</summary>
public sealed class UpdateComponents : BuilderBaseModel
{
    internal UpdateComponents()
    {
        SurfaceId = string.Empty;
        Components = [];
    }

    /// <summary>Initializes a new <see cref="UpdateComponents"/> payload.</summary>
    /// <param name="surfaceId">The unique identifier for the UI surface to be updated.</param>
    /// <param name="components">The flattened list of wire-format component JSON objects for the surface.</param>
    public UpdateComponents(string surfaceId, IReadOnlyList<JsonObject> components)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        ArgumentNullException.ThrowIfNull(components);
        SurfaceId = surfaceId;
        Components = components.Select(c => (JsonObject)c.DeepClone()).ToList();
    }

    /// <summary>The unique identifier for the UI surface to be updated.</summary>
    [BuilderProperty("surfaceId", ValidationAliases = ["surface_id"], Required = true, Order = 0)]
    public string SurfaceId { get; set; }

    /// <summary>The list of wire-format UI component objects for the surface.</summary>
    [BuilderProperty("components", Required = true, Order = 1)]
    public IReadOnlyList<JsonObject> Components { get; set; }

    /// <summary>Deserializes and validates an <see cref="UpdateComponents"/> payload from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="UpdateComponents"/> instance.</returns>
    public static UpdateComponents FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateComponents>(json, options);
}
