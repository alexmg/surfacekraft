using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>deleteSurface</c> wire message envelope.</summary>
public sealed class DeleteSurfaceMessage : BuilderBaseModel
{
    internal DeleteSurfaceMessage()
    {
        DeleteSurface = null!;
    }

    /// <summary>Initializes a new <see cref="DeleteSurfaceMessage"/> envelope.</summary>
    /// <param name="deleteSurface">The <c>deleteSurface</c> payload.</param>
    /// <param name="version">The A2UI protocol version string; defaults to <c>"v0.9"</c>.</param>
    public DeleteSurfaceMessage(DeleteSurface deleteSurface, string version = "v0.9")
    {
        ArgumentNullException.ThrowIfNull(deleteSurface);
        Version = version;
        DeleteSurface = deleteSurface;
    }

    /// <summary>The A2UI protocol version identifier.</summary>
    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "v0.9";

    /// <summary>The <c>deleteSurface</c> payload.</summary>
    [BuilderProperty("deleteSurface", ValidationAliases = ["delete_surface"], Required = true, Order = 1)]
    public DeleteSurface DeleteSurface { get; set; }

    /// <summary>Deserializes and validates a <see cref="DeleteSurfaceMessage"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DeleteSurfaceMessage"/> instance.</returns>
    public static DeleteSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DeleteSurfaceMessage>(json, options);
}
