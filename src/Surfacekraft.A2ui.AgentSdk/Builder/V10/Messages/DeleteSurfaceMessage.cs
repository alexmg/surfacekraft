using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>deleteSurface</c> wire message envelope.</summary>
public sealed class DeleteSurfaceMessage : BuilderBaseModel
{
    internal DeleteSurfaceMessage()
    {
        DeleteSurface = null!;
    }

    /// <summary>Initializes a new <see cref="DeleteSurfaceMessage"/> envelope.</summary>
    /// <param name="deleteSurface">The <c>deleteSurface</c> payload.</param>
    /// <param name="version">The A2UI protocol version string (defaults to <c>"1.0"</c>).</param>
    public DeleteSurfaceMessage(DeleteSurface deleteSurface, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(deleteSurface);
        Version = version;
        DeleteSurface = deleteSurface;
    }

    /// <summary>A2UI protocol version string (defaults to <c>"1.0"</c>).</summary>
    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    /// <summary>The <c>deleteSurface</c> payload.</summary>
    [BuilderProperty("deleteSurface", ValidationAliases = ["delete_surface"], Required = true, Order = 1)]
    public DeleteSurface DeleteSurface { get; set; }

    /// <summary>Deserializes and validates a <see cref="DeleteSurfaceMessage"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DeleteSurfaceMessage"/> instance.</returns>
    public static DeleteSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DeleteSurfaceMessage>(json, options);
}
