using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>createSurface</c> wire message envelope.</summary>
public sealed class CreateSurfaceMessage : BuilderBaseModel
{
    internal CreateSurfaceMessage()
    {
        CreateSurface = null!;
    }

    /// <summary>Initializes a new <see cref="CreateSurfaceMessage"/> envelope.</summary>
    /// <param name="createSurface">The <c>createSurface</c> payload.</param>
    /// <param name="version">The A2UI protocol version string (defaults to <c>"1.0"</c>).</param>
    public CreateSurfaceMessage(CreateSurface createSurface, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(createSurface);
        Version = version;
        CreateSurface = createSurface;
    }

    /// <summary>A2UI protocol version string (defaults to <c>"1.0"</c>).</summary>
    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    /// <summary>The <c>createSurface</c> payload.</summary>
    [BuilderProperty("createSurface", ValidationAliases = ["create_surface"], Required = true, Order = 1)]
    public CreateSurface CreateSurface { get; set; }

    /// <summary>Deserializes and validates a <see cref="CreateSurfaceMessage"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="CreateSurfaceMessage"/> instance.</returns>
    public static CreateSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurfaceMessage>(json, options);
}
